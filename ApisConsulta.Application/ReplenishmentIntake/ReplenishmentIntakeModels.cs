using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ApisConsulta.Application.ReplenishmentIntake;

/// <summary>
/// Error codes of the replenishment intake contract (V1.2). The same code travels in the
/// body; the HTTP status only groups them.
/// </summary>
public static class IntakeCodes
{
    public const int Ok = 0;
    public const int SkuNotFound = 40001;
    public const int StoreNotFound = 40002;
    public const int CedisNotAllowed = 40003;
    public const int InvalidData = 40004;
    public const int StoreNotEnabled = 40005;
    public const int InvalidKey = 40101;
    public const int OrderNotFound = 40401;
    public const int OrderNoConflict = 40901;
    public const int CannotCancel = 40902;
    public const int InternalError = 50000;
}

/// <summary>Statuses of a received order (V0.2 §3.2 c). This stage only uses the first and the last.</summary>
public static class IntakeStatuses
{
    public const string PendingItReview = "pending_it_review";
    public const string PendingApproval = "pending_approval";
    public const string Rejected = "rejected";
    public const string Cancelled = "cancelled";

    /// <summary>Statuses where the external system may still cancel (V0.2 §3.4).</summary>
    public static readonly string[] Cancellable = [PendingItReview, PendingApproval, Rejected];
}

// ── Request (push V1.1 of the replenishment system) ─────────────────────────────────

public class PushRequest
{
    [JsonPropertyName("order")] public PushOrder? Order { get; set; }
    [JsonPropertyName("items")] public List<PushItem>? Items { get; set; }
}

public class PushOrder
{
    [JsonPropertyName("order_no")] public string? OrderNo { get; set; }
    [JsonPropertyName("original_order_no")] public string? OriginalOrderNo { get; set; }
    [JsonPropertyName("source_system")] public string? SourceSystem { get; set; }
    [JsonPropertyName("store_code")] public string? StoreCode { get; set; }
    [JsonPropertyName("store_name")] public string? StoreName { get; set; }
    [JsonPropertyName("replenish_days")] public int? ReplenishDays { get; set; }
    [JsonPropertyName("sku_count")] public int? SkuCount { get; set; }
    [JsonPropertyName("total_replenish_qty")] public int? TotalReplenishQty { get; set; }
    [JsonPropertyName("operator_name")] public string? OperatorName { get; set; }
    [JsonPropertyName("created_at")] public string? CreatedAt { get; set; }
    [JsonPropertyName("remark")] public string? Remark { get; set; }
}

public class PushItem
{
    [JsonPropertyName("line_no")] public int? LineNo { get; set; }
    [JsonPropertyName("sku_id")] public string? SkuId { get; set; }
    [JsonPropertyName("sku_model")] public string? SkuModel { get; set; }
    [JsonPropertyName("source_warehouse_name")] public string? SourceWarehouseName { get; set; }
    [JsonPropertyName("source_warehouse_code")] public string? SourceWarehouseCode { get; set; }
    [JsonPropertyName("replenish_qty")] public int? ReplenishQty { get; set; }
    [JsonPropertyName("carton_spec")] public int? CartonSpec { get; set; }

    // V1.3: reference data of the store when the order was made. All optional: a value that is not a
    // number or is out of range is stored empty and never rejects the order (see ReferenceNumber).
    // WhenWritingNull keeps the content hash of an order without them exactly as in V1.2.
    [JsonPropertyName("display_qty"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public JsonElement? DisplayQty { get; set; }
    [JsonPropertyName("warehouse_qty"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public JsonElement? WarehouseQty { get; set; }
    [JsonPropertyName("transit_qty"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public JsonElement? TransitQty { get; set; }
    [JsonPropertyName("committed_qty"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public JsonElement? CommittedQty { get; set; }
    [JsonPropertyName("sales_30d"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public JsonElement? Sales30d { get; set; }
    [JsonPropertyName("monthly_sales"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public JsonElement? MonthlySales { get; set; }
    [JsonPropertyName("total_turnover_days"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public JsonElement? TotalTurnoverDays { get; set; }
    [JsonPropertyName("replenished_turnover_days"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public JsonElement? ReplenishedTurnoverDays { get; set; }
    [JsonPropertyName("unit_volume_m3"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public JsonElement? UnitVolumeM3 { get; set; }
    [JsonPropertyName("carton_count"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public JsonElement? CartonCount { get; set; }
    [JsonPropertyName("line_volume_m3"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public JsonElement? LineVolumeM3 { get; set; }
    [JsonPropertyName("source_warehouse_available_qty"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public JsonElement? SourceWarehouseAvailableQty { get; set; }
}

/// <summary>
/// Reads an optional reference number (V1.3) the way the columns of replenishment_api_order_lines
/// hold it: rounded half away from zero (like SQL ROUND) and NULL when it is missing, is not a
/// number or does not fit. Numbers may come as text or in exponent notation (4.6e-05).
/// </summary>
public static class ReferenceNumber
{
    public static int? Int(JsonElement? value)
    {
        var number = Read(value);
        if (number is null) return null;
        var rounded = Math.Round(number.Value, 0, MidpointRounding.AwayFromZero);
        return Math.Abs(rounded) < int.MaxValue ? (int)rounded : null;
    }

    /// <param name="limit">Exclusive bound that still fits the decimal column.</param>
    public static decimal? Dec(JsonElement? value, int scale, decimal limit)
    {
        var number = Read(value);
        if (number is null) return null;
        var rounded = Math.Round(number.Value, scale, MidpointRounding.AwayFromZero);
        return Math.Abs(rounded) < limit ? rounded : null;
    }

    /// <summary>Invariant text of a decimal, for SQL to convert without losing places.</summary>
    public static string? Text(decimal? value) => value?.ToString(CultureInfo.InvariantCulture);

    private static decimal? Read(JsonElement? value)
    {
        if (value is not { } element) return null;
        switch (element.ValueKind)
        {
            case JsonValueKind.Number:
                if (element.TryGetDecimal(out var exact)) return exact;
                if (element.TryGetDouble(out var approx) && double.IsFinite(approx) && Math.Abs(approx) < 1e28)
                    return (decimal)approx;
                return null;
            case JsonValueKind.String:
                return decimal.TryParse(element.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
                    ? parsed : null;
            default:
                return null;
        }
    }
}

public class CancelRequest
{
    [JsonPropertyName("reason")] public string? Reason { get; set; }
}

// ── Responses ──────────────────────────────────────────────────────────────────────

public class IntakeResponse
{
    [JsonPropertyName("code")] public int Code { get; set; }
    [JsonPropertyName("message")] public string Message { get; set; } = string.Empty;
    [JsonPropertyName("data")] public object? Data { get; set; }
}

/// <summary>What the controller returns: HTTP status plus the contract body.</summary>
public class IntakeResult
{
    public int HttpStatus { get; set; }
    public IntakeResponse Body { get; set; } = new();

    /// <summary>Already serialized body (an idempotent retry returns the original response as is).</summary>
    public string? RawBody { get; set; }

    public static IntakeResult Fail(int httpStatus, int code, string message, object? data = null)
        => new() { HttpStatus = httpStatus, Body = new IntakeResponse { Code = code, Message = message, Data = data } };
}

public class PushAcceptedData
{
    [JsonPropertyName("order_no")] public string OrderNo { get; set; } = string.Empty;
    [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;
    [JsonPropertyName("accepted_lines")] public int AcceptedLines { get; set; }
    [JsonPropertyName("warnings")] public int Warnings { get; set; }
    [JsonPropertyName("bamboo_orders")] public List<BambooOrderData> BambooOrders { get; set; } = [];
}

public class BambooOrderData
{
    [JsonPropertyName("source_warehouse_code")] public string SourceWarehouseCode { get; set; } = string.Empty;
    [JsonPropertyName("bamboo_order_no")] public string BambooOrderNo { get; set; } = string.Empty;
    [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;
    [JsonPropertyName("lines")] public int Lines { get; set; }
}

public class LineError
{
    [JsonPropertyName("line_no")] public int? LineNo { get; set; }
    [JsonPropertyName("sku_id")] public string? SkuId { get; set; }
    [JsonPropertyName("source_warehouse_code")] public string? SourceWarehouseCode { get; set; }
    [JsonPropertyName("code")] public int Code { get; set; }
    [JsonPropertyName("message")] public string Message { get; set; } = string.Empty;
}

public class RejectedData
{
    [JsonPropertyName("order_no")] public string? OrderNo { get; set; }
    [JsonPropertyName("errors")] public List<LineError> Errors { get; set; } = [];
}

public class OrderDetailData
{
    [JsonPropertyName("order_no")] public string OrderNo { get; set; } = string.Empty;
    [JsonPropertyName("original_order_no")] public string? OriginalOrderNo { get; set; }
    [JsonPropertyName("store_code")] public string StoreCode { get; set; } = string.Empty;
    [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;
    [JsonPropertyName("received_at")] public DateTime ReceivedAt { get; set; }
    [JsonPropertyName("cancelled_at")] public DateTime? CancelledAt { get; set; }
    [JsonPropertyName("cancel_reason")] public string? CancelReason { get; set; }
    /// <summary>Who rejected it in Bamboo: <c>it_review</c> (regional IT) or <c>approval</c> (Defina).</summary>
    [JsonPropertyName("rejected_step")] public string? RejectedStep { get; set; }
    [JsonPropertyName("rejected_at")] public DateTime? RejectedAt { get; set; }
    [JsonPropertyName("reject_reason")] public string? RejectReason { get; set; }
    [JsonPropertyName("bamboo_orders")] public List<BambooOrderDetailData> BambooOrders { get; set; } = [];
    [JsonPropertyName("items")] public List<OrderLineData> Items { get; set; } = [];
}

/// <summary>A Bamboo request in the GET, with the supply order created when Defina approves.</summary>
public class BambooOrderDetailData : BambooOrderData
{
    /// <summary>Folio of the CEDIS supply order (BH…); null while it does not exist or when nothing is supplied.</summary>
    [JsonPropertyOrder(1)][JsonPropertyName("supply_order_no")] public string? SupplyOrderNo { get; set; }
    /// <summary>
    /// Progress with the same values as the callback: approved, picking, picked, shipped, received,
    /// cancelled (the CEDIS had nothing to supply, or the supply order was cancelled). Null before approval.
    /// </summary>
    [JsonPropertyOrder(1)][JsonPropertyName("supply_status")] public string? SupplyStatus { get; set; }
}

public class OrderLineData
{
    [JsonPropertyName("line_no")] public int LineNo { get; set; }
    [JsonPropertyName("sku_id")] public string SkuId { get; set; } = string.Empty;
    [JsonPropertyName("source_warehouse_code")] public string SourceWarehouseCode { get; set; } = string.Empty;
    [JsonPropertyName("replenish_qty")] public int ReplenishQty { get; set; }
    /// <summary>Quantity after the IT / Defina review (raised, lowered or 0); equals replenish_qty when nobody changed it.</summary>
    [JsonPropertyName("reviewed_qty")] public int ReviewedQty { get; set; }
    [JsonPropertyName("bamboo_order_no")] public string? BambooOrderNo { get; set; }
    /// <summary>Pieces the CEDIS supplies (capped to its net available, rounded down to carton_spec); null before approval.</summary>
    [JsonPropertyName("approved_qty")] public int? ApprovedQty { get; set; }
}

// ── Repository models ──────────────────────────────────────────────────────────────

public class ExistingOrder
{
    public int Id { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    public string ContentHash { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? ResponseJson { get; set; }
}

public class IntakeStore
{
    public string StoreCode { get; set; } = string.Empty;
    public bool Enabled { get; set; }
}

public class CreatedRequest
{
    public string SourceWarehouseCode { get; set; } = string.Empty;
    public string BambooOrderNo { get; set; } = string.Empty;
    public int Lines { get; set; }
}
