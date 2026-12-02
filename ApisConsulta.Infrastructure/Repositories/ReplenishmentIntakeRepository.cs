using ApisConsulta.Application.Interfaces;
using ApisConsulta.Application.ReplenishmentIntake;
using ApisConsulta.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ApisConsulta.Infrastructure.Repositories;

/// <summary>
/// Orders received from the replenishment system (tables <c>replenishment_api_*</c>,
/// script C:\sqlupdates\2026-12-02-recepcion-pedidos-reabastecimiento). This stage only
/// stores them: it does not create <c>replenishment_orders</c> yet.
/// </summary>
public class ReplenishmentIntakeRepository : IReplenishmentIntakeRepository
{
    private readonly ApplicationDbContext _context;
    public ReplenishmentIntakeRepository(ApplicationDbContext context) => _context = context;

    public async Task<ExistingOrder?> FindOrderAsync(string orderNo)
    {
        return (await _context.Database
            .SqlQuery<ExistingOrder>($@"
                SELECT id AS Id, order_no AS OrderNo, content_hash AS ContentHash,
                       status AS Status, response_json AS ResponseJson
                FROM replenishment_api_orders
                WHERE order_no = {orderNo}")
            .ToListAsync())
            .FirstOrDefault();
    }

    public async Task<IntakeStore?> GetStoreAsync(string storeCode)
    {
        return (await _context.Database
            .SqlQuery<IntakeStore>($@"
                SELECT store_code AS StoreCode, enabled AS Enabled
                FROM replenishment_api_stores
                WHERE store_code = {storeCode}")
            .ToListAsync())
            .FirstOrDefault();
    }

    public async Task<HashSet<string>> GetAllowedCedisAsync(string storeCode)
    {
        var rows = await _context.Database
            .SqlQuery<string>($@"
                SELECT cedis_code AS [Value]
                FROM replenishment_api_store_cedis
                WHERE store_code = {storeCode}")
            .ToListAsync();
        return rows.Select(r => r.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public async Task<HashSet<string>> GetExistingSkusAsync(IReadOnlyCollection<string> skus)
    {
        if (skus.Count == 0)
            return [];

        // Exact text comparison: 03959 and 003959 are different products.
        var csv = string.Join(",", skus);
        var rows = await _context.Database
            .SqlQuery<string>($@"
                SELECT DISTINCT s.v AS [Value]
                FROM (SELECT CAST(value AS varchar(30)) AS v FROM STRING_SPLIT({csv}, ',')) s
                WHERE EXISTS (SELECT 1 FROM starnet_products sp WHERE sp.code = s.v)")
            .ToListAsync();
        return rows.ToHashSet(StringComparer.Ordinal);
    }

    public async Task<(int OrderId, List<CreatedRequest> Requests)> CreateOrderAsync(
        PushRequest request, DateTimeOffset? externalCreatedAt, string contentHash, string requestJson)
    {
        var order = request.Order!;
        var orderNo = order.OrderNo!.Trim();
        var originalOrderNo = string.IsNullOrWhiteSpace(order.OriginalOrderNo) ? null : order.OriginalOrderNo.Trim();
        var storeCode = order.StoreCode!.Trim();
        var status = IntakeStatuses.PendingItReview;

        await using var transaction = await _context.Database.BeginTransactionAsync();

        int orderId;
        try
        {
            orderId = (await _context.Database
                .SqlQuery<int>($@"
                    SET NOCOUNT ON;
                    DECLARE @ids TABLE (Value int);
                    INSERT INTO replenishment_api_orders
                        (order_no, original_order_no, source_system, store_code, store_name, replenish_days,
                         operator_name, external_created_at, remark, status, content_hash, request_json)
                    OUTPUT INSERTED.id INTO @ids(Value)
                    VALUES ({orderNo}, {originalOrderNo}, {order.SourceSystem}, {storeCode}, {order.StoreName},
                            {order.ReplenishDays}, {order.OperatorName}, {externalCreatedAt}, {order.Remark},
                            {status}, {contentHash}, {requestJson});
                    SELECT Value FROM @ids;")
                .ToListAsync())
                .First();
        }
        catch (SqlException ex) when (ex.Number is 2627 or 2601)
        {
            throw new DuplicateOrderNoException(ex);
        }

        // One Bamboo request per CEDIS, in the order the CEDIS first appear.
        var created = new List<CreatedRequest>();
        var byCedis = request.Items!
            .OrderBy(i => i.LineNo)
            .GroupBy(i => i.SourceWarehouseCode!.Trim(), StringComparer.OrdinalIgnoreCase);

        foreach (var group in byCedis)
        {
            var lines = group.Count();
            var requestId = (await _context.Database
                .SqlQuery<int>($@"
                    SET NOCOUNT ON;
                    DECLARE @ids TABLE (Value int);
                    INSERT INTO replenishment_api_requests (order_id, source_warehouse_code, lines, status)
                    OUTPUT INSERTED.id INTO @ids(Value)
                    VALUES ({orderId}, {group.Key}, {lines}, {status});
                    SELECT Value FROM @ids;")
                .ToListAsync())
                .First();

            var bambooOrderNo = $"REAB-{requestId:D6}";
            await _context.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE replenishment_api_requests SET bamboo_order_no = {bambooOrderNo} WHERE id = {requestId}");

            foreach (var item in group)
            {
                await _context.Database.ExecuteSqlInterpolatedAsync($@"
                    INSERT INTO replenishment_api_order_lines
                        (order_id, request_id, line_no, sku_id, sku_model, source_warehouse_code,
                         source_warehouse_name, replenish_qty, carton_spec)
                    VALUES ({orderId}, {requestId}, {item.LineNo!.Value}, {item.SkuId!.Trim()}, {item.SkuModel},
                            {group.Key}, {item.SourceWarehouseName}, {item.ReplenishQty!.Value}, {item.CartonSpec})");
            }

            created.Add(new CreatedRequest { SourceWarehouseCode = group.Key, BambooOrderNo = bambooOrderNo, Lines = lines });
        }

        await transaction.CommitAsync();
        return (orderId, created);
    }

    public async Task SaveResponseAsync(int orderId, string responseJson)
    {
        await _context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE replenishment_api_orders SET response_json = {responseJson} WHERE id = {orderId}");
    }

    public async Task<DateTime> CancelAsync(int orderId, string? reason)
    {
        var cancelled = IntakeStatuses.Cancelled;
        var cancellable = string.Join(",", IntakeStatuses.Cancellable);

        await using var transaction = await _context.Database.BeginTransactionAsync();

        await _context.Database.ExecuteSqlInterpolatedAsync($@"
            UPDATE replenishment_api_orders
            SET status = {cancelled}, cancelled_at = GETDATE(), cancel_reason = {reason}
            WHERE id = {orderId}
              AND status IN (SELECT CAST(value AS varchar(30)) FROM STRING_SPLIT({cancellable}, ','))");

        await _context.Database.ExecuteSqlInterpolatedAsync($@"
            UPDATE replenishment_api_requests SET status = {cancelled} WHERE order_id = {orderId}");

        await transaction.CommitAsync();

        return (await _context.Database
            .SqlQuery<DateTime>($@"
                SELECT ISNULL(cancelled_at, GETDATE()) AS [Value]
                FROM replenishment_api_orders WHERE id = {orderId}")
            .ToListAsync())
            .First();
    }

    public async Task<OrderDetailData?> GetOrderDetailAsync(string orderNo)
    {
        var header = (await _context.Database
            .SqlQuery<OrderRow>($@"
                SELECT id AS Id, order_no AS OrderNo, original_order_no AS OriginalOrderNo, store_code AS StoreCode,
                       status AS Status, received_at AS ReceivedAt, cancelled_at AS CancelledAt,
                       cancel_reason AS CancelReason
                FROM replenishment_api_orders
                WHERE order_no = {orderNo}")
            .ToListAsync())
            .FirstOrDefault();

        if (header == null)
            return null;

        var requests = await _context.Database
            .SqlQuery<RequestRow>($@"
                SELECT source_warehouse_code AS SourceWarehouseCode, ISNULL(bamboo_order_no, '') AS BambooOrderNo,
                       status AS Status, lines AS Lines
                FROM replenishment_api_requests
                WHERE order_id = {header.Id}
                ORDER BY id")
            .ToListAsync();

        var lines = await _context.Database
            .SqlQuery<LineRow>($@"
                SELECT l.line_no AS [LineNo], l.sku_id AS SkuId, l.source_warehouse_code AS SourceWarehouseCode,
                       l.replenish_qty AS ReplenishQty, r.bamboo_order_no AS BambooOrderNo
                FROM replenishment_api_order_lines l
                LEFT JOIN replenishment_api_requests r ON r.id = l.request_id
                WHERE l.order_id = {header.Id}
                ORDER BY l.line_no")
            .ToListAsync();

        return new OrderDetailData
        {
            OrderNo = header.OrderNo,
            OriginalOrderNo = header.OriginalOrderNo,
            StoreCode = header.StoreCode,
            Status = header.Status,
            ReceivedAt = header.ReceivedAt,
            CancelledAt = header.CancelledAt,
            CancelReason = header.CancelReason,
            BambooOrders = requests.Select(r => new BambooOrderData
            {
                SourceWarehouseCode = r.SourceWarehouseCode,
                BambooOrderNo = r.BambooOrderNo,
                Status = r.Status,
                Lines = r.Lines
            }).ToList(),
            Items = lines.Select(l => new OrderLineData
            {
                LineNo = l.LineNo,
                SkuId = l.SkuId,
                SourceWarehouseCode = l.SourceWarehouseCode,
                ReplenishQty = l.ReplenishQty,
                BambooOrderNo = l.BambooOrderNo
            }).ToList()
        };
    }

    public async Task LogAsync(string action, string? orderNo, int httpStatus, int code,
        string? requestJson, string? responseJson, string? remoteIp)
    {
        await _context.Database.ExecuteSqlInterpolatedAsync($@"
            INSERT INTO replenishment_api_log (action, order_no, http_status, code, request_json, response_json, remote_ip)
            VALUES ({action}, {orderNo}, {httpStatus}, {code}, {requestJson}, {responseJson}, {remoteIp})");
    }

    private sealed class OrderRow
    {
        public int Id { get; set; }
        public string OrderNo { get; set; } = string.Empty;
        public string? OriginalOrderNo { get; set; }
        public string StoreCode { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public DateTime ReceivedAt { get; set; }
        public DateTime? CancelledAt { get; set; }
        public string? CancelReason { get; set; }
    }

    private sealed class RequestRow
    {
        public string SourceWarehouseCode { get; set; } = string.Empty;
        public string BambooOrderNo { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public int Lines { get; set; }
    }

    private sealed class LineRow
    {
        public int LineNo { get; set; }
        public string SkuId { get; set; } = string.Empty;
        public string SourceWarehouseCode { get; set; } = string.Empty;
        public int ReplenishQty { get; set; }
        public string? BambooOrderNo { get; set; }
    }
}
