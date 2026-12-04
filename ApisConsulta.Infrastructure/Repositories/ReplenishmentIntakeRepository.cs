using ApisConsulta.Application.Interfaces;
using ApisConsulta.Application.ReplenishmentIntake;
using ApisConsulta.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ApisConsulta.Infrastructure.Repositories;

/// <summary>
/// Orders received from the replenishment system (tables <c>replenishment_api_*</c>,
/// script C:\sqlupdates\2026-12-02-recepcion-pedidos-reabastecimiento). The API only stores
/// them; the ERP does the IT / Defina approval and creates the CEDIS supply order
/// (<c>replenishment_api_requests.replenishment_order_id</c>, script
/// C:\sqlupdates\2026-12-03-reabastecimiento-api-surtido). The GET reads both.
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
                // Reference data (V1.3): the limits are what the decimal columns hold. Decimals travel
                // as invariant text and SQL converts them: EF sends a decimal parameter as decimal(18,2)
                // and 0.000046 would arrive as 0.
                var displayQty = ReferenceNumber.Int(item.DisplayQty);
                var warehouseQty = ReferenceNumber.Int(item.WarehouseQty);
                var transitQty = ReferenceNumber.Int(item.TransitQty);
                var committedQty = ReferenceNumber.Int(item.CommittedQty);
                var sales30d = ReferenceNumber.Int(item.Sales30d);
                var monthlySales = ReferenceNumber.Text(ReferenceNumber.Dec(item.MonthlySales, 2, 999_999_999_999m));
                var totalTurnover = ReferenceNumber.Text(ReferenceNumber.Dec(item.TotalTurnoverDays, 1, 99_999_999_999m));
                var replenishedTurnover = ReferenceNumber.Text(ReferenceNumber.Dec(item.ReplenishedTurnoverDays, 1, 99_999_999_999m));
                var unitVolume = ReferenceNumber.Text(ReferenceNumber.Dec(item.UnitVolumeM3, 6, 99_999_999m));
                var cartonCount = ReferenceNumber.Text(ReferenceNumber.Dec(item.CartonCount, 2, 9_999_999_999m));
                var lineVolume = ReferenceNumber.Text(ReferenceNumber.Dec(item.LineVolumeM3, 3, 99_999_999_999m));
                var cedisAvailable = ReferenceNumber.Int(item.SourceWarehouseAvailableQty);

                await _context.Database.ExecuteSqlInterpolatedAsync($@"
                    INSERT INTO replenishment_api_order_lines
                        (order_id, request_id, line_no, sku_id, sku_model, source_warehouse_code,
                         source_warehouse_name, replenish_qty, carton_spec,
                         display_qty, warehouse_qty, transit_qty, committed_qty, sales_30d, monthly_sales,
                         total_turnover_days, replenished_turnover_days, unit_volume_m3, carton_count,
                         line_volume_m3, source_warehouse_available_qty)
                    VALUES ({orderId}, {requestId}, {item.LineNo!.Value}, {item.SkuId!.Trim()}, {item.SkuModel},
                            {group.Key}, {item.SourceWarehouseName}, {item.ReplenishQty!.Value}, {item.CartonSpec},
                            {displayQty}, {warehouseQty}, {transitQty}, {committedQty}, {sales30d},
                            CONVERT(decimal(14,2), {monthlySales}), CONVERT(decimal(12,1), {totalTurnover}),
                            CONVERT(decimal(12,1), {replenishedTurnover}), CONVERT(decimal(14,6), {unitVolume}),
                            CONVERT(decimal(12,2), {cartonCount}), CONVERT(decimal(14,3), {lineVolume}),
                            {cedisAvailable})");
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

        // The ERP writes the decision in replenishment_audit_log (step + comment in the JSON payload).
        var rejection = (await _context.Database
            .SqlQuery<RejectionRow>($@"
                SELECT TOP 1 JSON_VALUE(payload, '$.step') AS Step, JSON_VALUE(payload, '$.comment') AS Reason,
                       created_at AS RejectedAt
                FROM replenishment_audit_log
                WHERE entity_type = 'REPLENISHMENT_API_ORDER' AND entity_id = {header.Id}
                  AND event_type = 'API_ORDER_REJECTED' AND ISJSON(payload) = 1
                ORDER BY id DESC")
            .ToListAsync())
            .FirstOrDefault();

        // replenishment_order_id: NULL = not created yet, -1 = being created, 0 = nothing to supply,
        // > 0 = supply order (replenishment_orders). Statuses as in the callback (ReplenishmentApiCallbacks of the ERP).
        var requests = await _context.Database
            .SqlQuery<RequestRow>($@"
                SELECT r.source_warehouse_code AS SourceWarehouseCode, ISNULL(r.bamboo_order_no, '') AS BambooOrderNo,
                       r.status AS Status, r.lines AS Lines, ro.bill_code AS SupplyOrderNo,
                       CASE
                           WHEN r.status <> 'approved' THEN NULL
                           WHEN r.replenishment_order_id = 0 THEN 'cancelled'
                           WHEN ro.id IS NULL THEN 'approved'
                           WHEN ro.statusId IN (30, 2) THEN 'picking'
                           WHEN ro.statusId IN (6, 8, 10, 34) THEN 'picked'
                           WHEN ro.statusId = 35 THEN 'shipped'
                           WHEN ro.statusId = 36 THEN 'received'
                           WHEN ro.statusId = 23 THEN 'cancelled'
                           ELSE 'approved'
                       END AS SupplyStatus
                FROM replenishment_api_requests r
                LEFT JOIN replenishment_orders ro ON ro.id = r.replenishment_order_id AND r.replenishment_order_id > 0
                WHERE r.order_id = {header.Id}
                ORDER BY r.id")
            .ToListAsync();

        var lines = await _context.Database
            .SqlQuery<LineRow>($@"
                SELECT l.line_no AS [LineNo], l.sku_id AS SkuId, l.source_warehouse_code AS SourceWarehouseCode,
                       l.replenish_qty AS ReplenishQty, ISNULL(l.reviewed_qty, l.replenish_qty) AS ReviewedQty,
                       r.bamboo_order_no AS BambooOrderNo,
                       CASE
                           WHEN r.replenishment_order_id IS NULL OR r.replenishment_order_id < 0 THEN NULL
                           WHEN r.replenishment_order_id = 0 THEN 0
                           ELSE ISNULL((
                               SELECT CAST(SUM(d.order_quantity) AS int)
                               FROM replenishment_orders_detail d
                               WHERE d.order_id = r.replenishment_order_id
                                 AND LTRIM(RTRIM(d.product_code)) = LTRIM(RTRIM(l.sku_id))), 0)
                       END AS ApprovedQty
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
            RejectedStep = rejection?.Step,
            RejectedAt = rejection?.RejectedAt,
            RejectReason = rejection?.Reason,
            BambooOrders = requests.Select(r => new BambooOrderDetailData
            {
                SourceWarehouseCode = r.SourceWarehouseCode,
                BambooOrderNo = r.BambooOrderNo,
                Status = r.Status,
                Lines = r.Lines,
                SupplyOrderNo = r.SupplyOrderNo,
                SupplyStatus = r.SupplyStatus
            }).ToList(),
            Items = lines.Select(l => new OrderLineData
            {
                LineNo = l.LineNo,
                SkuId = l.SkuId,
                SourceWarehouseCode = l.SourceWarehouseCode,
                ReplenishQty = l.ReplenishQty,
                ReviewedQty = l.ReviewedQty,
                BambooOrderNo = l.BambooOrderNo,
                ApprovedQty = l.ApprovedQty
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
        public string? SupplyOrderNo { get; set; }
        public string? SupplyStatus { get; set; }
    }

    private sealed class LineRow
    {
        public int LineNo { get; set; }
        public string SkuId { get; set; } = string.Empty;
        public string SourceWarehouseCode { get; set; } = string.Empty;
        public int ReplenishQty { get; set; }
        public int ReviewedQty { get; set; }
        public string? BambooOrderNo { get; set; }
        public int? ApprovedQty { get; set; }
    }

    private sealed class RejectionRow
    {
        public string? Step { get; set; }
        public string? Reason { get; set; }
        public DateTime RejectedAt { get; set; }
    }
}
