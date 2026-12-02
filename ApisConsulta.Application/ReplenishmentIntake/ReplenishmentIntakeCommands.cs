using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ApisConsulta.Application.Interfaces;
using MediatR;

namespace ApisConsulta.Application.ReplenishmentIntake;

// ═══ Push: receive an order of the replenishment system ══════════════════════════════

public class PushReplenishmentOrderCommand : IRequest<IntakeResult>
{
    public string RawBody { get; set; } = string.Empty;
    public string? RemoteIp { get; set; }
}

/// <summary>
/// Receives an order (contract V1.2 = their push V1.1 + Bamboo V0.2 §3). The whole order
/// is accepted or rejected; it is idempotent by <c>order_no</c>. This stage stores the
/// order and answers; IT review and Defina approval come in phase 2.
/// </summary>
public class PushReplenishmentOrderHandler : IRequestHandler<PushReplenishmentOrderCommand, IntakeResult>
{
    private static readonly Regex CodePattern = new("^[A-Za-z0-9._-]{1,30}$", RegexOptions.Compiled);
    private static readonly Regex OrderNoPattern = new("^[A-Za-z0-9._-]{1,50}$", RegexOptions.Compiled);

    private readonly IReplenishmentIntakeRepository _repository;

    public PushReplenishmentOrderHandler(IReplenishmentIntakeRepository repository) => _repository = repository;

    public async Task<IntakeResult> Handle(PushReplenishmentOrderCommand command, CancellationToken cancellationToken)
    {
        IntakeResult result;
        string? orderNo = null;

        try
        {
            (result, orderNo) = await ProcessAsync(command.RawBody);
        }
        catch (Exception)
        {
            result = IntakeResult.Fail(500, IntakeCodes.InternalError,
                "Internal error. Retry with the same order_no.");
        }

        await IntakeLog.SafeLogAsync(_repository, "push", orderNo, result, command.RawBody, command.RemoteIp);
        return result;
    }

    private async Task<(IntakeResult, string?)> ProcessAsync(string rawBody)
    {
        // 1. JSON
        PushRequest? request;
        try
        {
            request = JsonSerializer.Deserialize<PushRequest>(rawBody);
        }
        catch (JsonException ex)
        {
            return (IntakeResult.Fail(400, IntakeCodes.InvalidData, $"Body is not valid JSON or has a wrong type: {ex.Message}"), null);
        }

        if (request?.Order == null || request.Items == null || request.Items.Count == 0)
            return (IntakeResult.Fail(400, IntakeCodes.InvalidData, "Body must have 'order' and at least one 'items' line."), null);

        var order = request.Order;
        var orderNo = order.OrderNo?.Trim();

        // 2. Format of the header and lines (40004)
        var errors = new List<LineError>();
        DateTimeOffset? createdAt = null;

        if (string.IsNullOrEmpty(orderNo) || !OrderNoPattern.IsMatch(orderNo))
            errors.Add(HeaderError("order_no is required: letters, digits, '.', '_' or '-', up to 50 characters."));
        if (string.IsNullOrWhiteSpace(order.StoreCode) || !CodePattern.IsMatch(order.StoreCode.Trim()))
            errors.Add(HeaderError("store_code is required (Kingdee store code, e.g. 801010301)."));
        if (!string.IsNullOrWhiteSpace(order.OriginalOrderNo) && !OrderNoPattern.IsMatch(order.OriginalOrderNo.Trim()))
            errors.Add(HeaderError("original_order_no has an invalid format."));
        if (!string.IsNullOrWhiteSpace(order.CreatedAt))
        {
            if (DateTimeOffset.TryParse(order.CreatedAt, out var parsed)) createdAt = parsed;
            else errors.Add(HeaderError("created_at must be ISO 8601 with offset, e.g. 2026-12-02T01:19:38-06:00."));
        }
        if ((order.StoreName?.Length ?? 0) > 200 || (order.OperatorName?.Length ?? 0) > 100 || (order.Remark?.Length ?? 0) > 500)
            errors.Add(HeaderError("store_name (200), operator_name (100) or remark (500) is too long."));

        var seenLines = new HashSet<int>();
        var seenPairs = new HashSet<string>();
        foreach (var item in request.Items)
        {
            string? problem = null;
            var sku = item.SkuId?.Trim();
            var cedis = item.SourceWarehouseCode?.Trim();

            if (item.LineNo is null or <= 0) problem = "line_no is required and must be greater than 0.";
            else if (!seenLines.Add(item.LineNo.Value)) problem = "line_no is repeated.";
            else if (string.IsNullOrEmpty(sku) || !CodePattern.IsMatch(sku)) problem = "sku_id is required (Kingdee code as text, keep the leading zeros).";
            else if (string.IsNullOrEmpty(cedis) || !CodePattern.IsMatch(cedis)) problem = "source_warehouse_code is required (CEDIS code, e.g. 80103).";
            else if (item.ReplenishQty is null or <= 0) problem = "replenish_qty must be an integer greater than 0.";
            else if (item.CartonSpec is <= 0) problem = "carton_spec must be greater than 0 when sent.";
            else if (!seenPairs.Add($"{sku}|{cedis}")) problem = "The same sku_id and source_warehouse_code appear in two lines.";
            else if ((item.SkuModel?.Length ?? 0) > 100 || (item.SourceWarehouseName?.Length ?? 0) > 200) problem = "sku_model (100) or source_warehouse_name (200) is too long.";

            if (problem != null)
                errors.Add(new LineError { LineNo = item.LineNo, SkuId = sku, SourceWarehouseCode = cedis, Code = IntakeCodes.InvalidData, Message = problem });
        }

        if (errors.Count == 0)
        {
            var distinctSkus = request.Items.Select(i => i.SkuId!.Trim()).Distinct().Count();
            var totalQty = request.Items.Sum(i => i.ReplenishQty!.Value);
            if (order.SkuCount.HasValue && order.SkuCount.Value != distinctSkus)
                errors.Add(HeaderError($"sku_count is {order.SkuCount} but the lines have {distinctSkus} different sku_id."));
            if (order.TotalReplenishQty.HasValue && order.TotalReplenishQty.Value != totalQty)
                errors.Add(HeaderError($"total_replenish_qty is {order.TotalReplenishQty} but the lines add up to {totalQty}."));
        }

        if (errors.Count > 0)
            return (Rejected(IntakeCodes.InvalidData, orderNo, errors), orderNo);

        // 3. Idempotency
        var requestJson = JsonSerializer.Serialize(request);
        var contentHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(requestJson)));

        var repeated = await RepeatedAsync(orderNo!, contentHash);
        if (repeated != null)
            return (repeated, orderNo);

        // 4. Store and pilot
        var storeCode = order.StoreCode!.Trim();
        var store = await _repository.GetStoreAsync(storeCode);
        if (store == null)
            return (IntakeResult.Fail(400, IntakeCodes.StoreNotFound,
                $"store_code '{storeCode}' is not in Bamboo's store table.", new RejectedData { OrderNo = orderNo }), orderNo);
        if (!store.Enabled)
            return (IntakeResult.Fail(400, IntakeCodes.StoreNotEnabled,
                $"store_code '{storeCode}' is not enabled yet (outside the pilot).", new RejectedData { OrderNo = orderNo }), orderNo);

        // 5. SKU and CEDIS of every line
        var allowedCedis = await _repository.GetAllowedCedisAsync(storeCode);
        var existingSkus = await _repository.GetExistingSkusAsync(
            request.Items.Select(i => i.SkuId!.Trim()).Distinct().ToList());

        foreach (var item in request.Items.OrderBy(i => i.LineNo))
        {
            var sku = item.SkuId!.Trim();
            var cedis = item.SourceWarehouseCode!.Trim();

            if (!existingSkus.Contains(sku))
                errors.Add(new LineError { LineNo = item.LineNo, SkuId = sku, SourceWarehouseCode = cedis, Code = IntakeCodes.SkuNotFound,
                    Message = $"sku_id '{sku}' does not exist in Bamboo." });
            if (!allowedCedis.Contains(cedis))
                errors.Add(new LineError { LineNo = item.LineNo, SkuId = sku, SourceWarehouseCode = cedis, Code = IntakeCodes.CedisNotAllowed,
                    Message = $"CEDIS '{cedis}' is not allowed for store '{storeCode}'." });
        }

        if (errors.Count > 0)
            return (Rejected(errors[0].Code, orderNo, errors), orderNo);

        // 6. Save
        try
        {
            var (orderId, requests) = await _repository.CreateOrderAsync(request, createdAt, contentHash, requestJson);

            var accepted = new IntakeResponse
            {
                Code = IntakeCodes.Ok,
                Message = "success",
                Data = new PushAcceptedData
                {
                    OrderNo = orderNo!,
                    Status = IntakeStatuses.PendingItReview,
                    AcceptedLines = request.Items.Count,
                    Warnings = 0,
                    BambooOrders = requests.Select(r => new BambooOrderData
                    {
                        SourceWarehouseCode = r.SourceWarehouseCode,
                        BambooOrderNo = r.BambooOrderNo,
                        Status = IntakeStatuses.PendingItReview,
                        Lines = r.Lines
                    }).ToList()
                }
            };

            var responseJson = JsonSerializer.Serialize(accepted);
            await _repository.SaveResponseAsync(orderId, responseJson);

            return (new IntakeResult { HttpStatus = 200, Body = accepted, RawBody = responseJson }, orderNo);
        }
        catch (DuplicateOrderNoException)
        {
            // Two calls with the same order_no at the same time: the first one won.
            var again = await RepeatedAsync(orderNo!, contentHash);
            return (again ?? IntakeResult.Fail(500, IntakeCodes.InternalError, "Internal error. Retry with the same order_no."), orderNo);
        }
    }

    /// <summary>
    /// Same order_no already saved: same content returns the original response; different
    /// content is 40901. Null when the order_no is new.
    /// </summary>
    private async Task<IntakeResult?> RepeatedAsync(string orderNo, string contentHash)
    {
        var existing = await _repository.FindOrderAsync(orderNo);
        if (existing == null)
            return null;

        if (!string.Equals(existing.ContentHash, contentHash, StringComparison.OrdinalIgnoreCase))
            return IntakeResult.Fail(409, IntakeCodes.OrderNoConflict,
                $"order_no '{orderNo}' was already received with different content. Send a new order_no.",
                new RejectedData { OrderNo = orderNo });

        if (!string.IsNullOrEmpty(existing.ResponseJson))
            return new IntakeResult { HttpStatus = 200, RawBody = existing.ResponseJson };

        return null;
    }

    private static LineError HeaderError(string message)
        => new() { Code = IntakeCodes.InvalidData, Message = message };

    private static IntakeResult Rejected(int code, string? orderNo, List<LineError> errors)
        => IntakeResult.Fail(400, code,
            $"Order rejected: {errors.Count} error(s). Nothing was saved.",
            new RejectedData { OrderNo = orderNo, Errors = errors });
}

// ═══ Cancel ══════════════════════════════════════════════════════════════════════════

public class CancelReplenishmentOrderCommand : IRequest<IntakeResult>
{
    public string OrderNo { get; set; } = string.Empty;
    public string RawBody { get; set; } = string.Empty;
    public string? RemoteIp { get; set; }
}

/// <summary>Cancels an order while none of its Bamboo requests is approved (V0.2 §3.4).</summary>
public class CancelReplenishmentOrderHandler : IRequestHandler<CancelReplenishmentOrderCommand, IntakeResult>
{
    private readonly IReplenishmentIntakeRepository _repository;

    public CancelReplenishmentOrderHandler(IReplenishmentIntakeRepository repository) => _repository = repository;

    public async Task<IntakeResult> Handle(CancelReplenishmentOrderCommand command, CancellationToken cancellationToken)
    {
        IntakeResult result;
        var orderNo = command.OrderNo?.Trim() ?? string.Empty;

        try
        {
            result = await ProcessAsync(orderNo, command.RawBody);
        }
        catch (Exception)
        {
            result = IntakeResult.Fail(500, IntakeCodes.InternalError, "Internal error. Retry the cancellation.");
        }

        await IntakeLog.SafeLogAsync(_repository, "cancel", orderNo, result, command.RawBody, command.RemoteIp);
        return result;
    }

    private async Task<IntakeResult> ProcessAsync(string orderNo, string rawBody)
    {
        string? reason = null;
        if (!string.IsNullOrWhiteSpace(rawBody))
        {
            try
            {
                reason = JsonSerializer.Deserialize<CancelRequest>(rawBody)?.Reason?.Trim();
            }
            catch (JsonException)
            {
                return IntakeResult.Fail(400, IntakeCodes.InvalidData, "Body must be JSON: { \"reason\": \"...\" }.");
            }
        }
        if (reason?.Length > 500)
            return IntakeResult.Fail(400, IntakeCodes.InvalidData, "reason is too long (500).");

        var existing = await _repository.FindOrderAsync(orderNo);
        if (existing == null)
            return IntakeResult.Fail(404, IntakeCodes.OrderNotFound, $"order_no '{orderNo}' does not exist in Bamboo.");

        if (existing.Status == IntakeStatuses.Cancelled)
            return Cancelled(orderNo, (await _repository.GetOrderDetailAsync(orderNo))?.CancelledAt);

        if (!IntakeStatuses.Cancellable.Contains(existing.Status))
            return IntakeResult.Fail(409, IntakeCodes.CannotCancel,
                "At least one Bamboo request is already approved; it can no longer be cancelled by API. Ask Bamboo IT.");

        var cancelledAt = await _repository.CancelAsync(existing.Id, reason);
        return Cancelled(orderNo, cancelledAt);
    }

    private static IntakeResult Cancelled(string orderNo, DateTime? cancelledAt) => new()
    {
        HttpStatus = 200,
        Body = new IntakeResponse
        {
            Code = IntakeCodes.Ok,
            Message = "success",
            Data = new Dictionary<string, object?>
            {
                ["order_no"] = orderNo,
                ["status"] = IntakeStatuses.Cancelled,
                ["cancelled_at"] = cancelledAt
            }
        }
    };
}

// ═══ Query ═══════════════════════════════════════════════════════════════════════════

public class GetReplenishmentOrderQuery : IRequest<IntakeResult>
{
    public string OrderNo { get; set; } = string.Empty;
}

/// <summary>Status of an order and of its Bamboo requests (backup query, V0.2 §10.4).</summary>
public class GetReplenishmentOrderHandler : IRequestHandler<GetReplenishmentOrderQuery, IntakeResult>
{
    private readonly IReplenishmentIntakeRepository _repository;

    public GetReplenishmentOrderHandler(IReplenishmentIntakeRepository repository) => _repository = repository;

    public async Task<IntakeResult> Handle(GetReplenishmentOrderQuery query, CancellationToken cancellationToken)
    {
        var detail = await _repository.GetOrderDetailAsync(query.OrderNo?.Trim() ?? string.Empty);
        if (detail == null)
            return IntakeResult.Fail(404, IntakeCodes.OrderNotFound, $"order_no '{query.OrderNo}' does not exist in Bamboo.");

        return new IntakeResult
        {
            HttpStatus = 200,
            Body = new IntakeResponse { Code = IntakeCodes.Ok, Message = "success", Data = detail }
        };
    }
}

internal static class IntakeLog
{
    /// <summary>The log never breaks the answer to the caller.</summary>
    public static async Task SafeLogAsync(IReplenishmentIntakeRepository repository, string action, string? orderNo,
        IntakeResult result, string? requestJson, string? remoteIp)
    {
        try
        {
            var responseJson = result.RawBody ?? JsonSerializer.Serialize(result.Body);
            await repository.LogAsync(action, Truncate(orderNo, 50), result.HttpStatus,
                result.RawBody != null ? IntakeCodes.Ok : result.Body.Code, requestJson, responseJson, Truncate(remoteIp, 64));
        }
        catch
        {
            // sin bitacora no se detiene la respuesta
        }
    }

    private static string? Truncate(string? value, int max)
        => value == null || value.Length <= max ? value : value[..max];
}
