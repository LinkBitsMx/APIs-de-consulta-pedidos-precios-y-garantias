using ApisConsulta.Application.Interfaces;
using ApisConsulta.Application.Replenishments.Queries;
using ApisConsulta.Application.Replenishments.Response;
using ApisConsulta.Infrastructure.Mapping;
using ApisConsulta.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApisConsulta.Infrastructure.Repositories;

/// <summary>
/// Replenishment requests against BambooERP, with the same quantities the ERP shows
/// (Replenishment::getEntryWorkbookDetail):
/// <list type="bullet">
/// <item>requested = <c>replenishment_orders_detail.order_quantity</c></item>
/// <item>picked = the Kingdee outbound document (<c>kingdee_store_deliveries_detail</c>
///   of <c>replenishment_orders.storeDeliveryId</c>)</item>
/// <item>shipped = what was loaded on a truck (<c>replenishment_shipment_detail</c>, every delivery)</item>
/// <item>received = the deliveries already received (<c>replenishment_shipments.is_finalized = 1</c>)</item>
/// </list>
/// <c>kingdee_store_TakeDeliveries_detail</c> is NOT used for received: on every receipt
/// the ERP copies the whole outbound document there. Product codes are compared trimmed,
/// never normalizing zeros (03959 and 003959 are different products).
/// </summary>
public class ReplenishmentRepository : IReplenishmentRepository
{
    private readonly ApplicationDbContext _context;
    public ReplenishmentRepository(ApplicationDbContext context) => _context = context;

    public async Task<PagedReplenishmentsResponse> GetReplenishmentsAsync(ReplenishmentsFilter filter)
    {
        var statusIds = ReplenishmentStatusMapper.IdsCsv(filter.StatusValues());
        var draftId = ReplenishmentStatusMapper.DraftStatusId;
        var startDate = filter.StartDate;
        var endDate = filter.EndDate;
        var folio = filter.Folio;
        var branchCode = filter.BranchCode;
        var warehouseCode = filter.WarehouseCode;
        var sourceWarehouseCode = filter.SourceWarehouseCode;
        var offset = (filter.Page - 1) * filter.PageSize;
        var pageSize = filter.PageSize;

        // Solicitudes de los pedidos del sistema de reabastecimiento: primero sus ids (la liga
        // por REAB y las hijas por root_bill_code); filtrarlas dentro de la consulta principal
        // tardaba segundos.
        string? linkedIds = null;
        if (filter.ExternalOrderNo != null)
        {
            var externalOrderNos = filter.ExternalOrderNo;
            var linked = await _context.Database
                .SqlQuery<int>($@"
                    WITH own AS (
                        SELECT lo.id, lo.root_bill_code
                        FROM replenishment_api_requests ar
                        INNER JOIN replenishment_api_orders ao ON ao.id = ar.order_id
                        INNER JOIN replenishment_orders lo ON lo.id = ar.replenishment_order_id
                        WHERE ar.replenishment_order_id > 0
                          AND CHARINDEX(',' + ao.order_no + ',', {externalOrderNos}) > 0
                    )
                    SELECT id AS [Value] FROM own
                    UNION
                    SELECT ro.id FROM replenishment_orders ro
                    WHERE ro.root_bill_code IN (SELECT root_bill_code FROM own WHERE root_bill_code IS NOT NULL)")
                .ToListAsync();

            if (linked.Count == 0)
                return new PagedReplenishmentsResponse { Page = filter.Page, PageSize = pageSize };

            linkedIds = "," + string.Join(",", linked) + ",";
        }

        var total = await _context.Database
            .SqlQuery<int>($@"
                SELECT COUNT(1) AS [Value]
                FROM replenishment_orders ro
                LEFT JOIN starnet_branches br ON br.id = ro.branch_id
                LEFT JOIN starnet_warehouses w ON w.id = ro.warehouse_id
                LEFT JOIN starnet_warehouses sw ON sw.id = ro.shipping_warehouse_id
                WHERE ({statusIds} IS NULL OR ISNULL(ro.statusId, 0) IN (
                        SELECT CAST(value AS int) FROM STRING_SPLIT({statusIds}, ',')))
                  AND ({statusIds} IS NOT NULL OR ISNULL(ro.statusId, 0) <> {draftId})
                  AND ({startDate} IS NULL OR ro.createdAt >= {startDate})
                  AND ({endDate} IS NULL OR ro.createdAt <= {endDate})
                  AND ({folio} IS NULL OR ro.bill_code LIKE '%' + {folio} + '%'
                       OR ro.root_bill_code LIKE '%' + {folio} + '%')
                  AND ({branchCode} IS NULL OR br.code = {branchCode})
                  AND ({warehouseCode} IS NULL OR LTRIM(RTRIM(w.code)) = {warehouseCode})
                  AND ({sourceWarehouseCode} IS NULL OR LTRIM(RTRIM(sw.code)) = {sourceWarehouseCode})
                  AND ({linkedIds} IS NULL OR CHARINDEX(',' + CAST(ro.id AS varchar(12)) + ',', {linkedIds}) > 0)")
            .FirstOrDefaultAsync();

        var response = new PagedReplenishmentsResponse
        {
            Page = filter.Page,
            PageSize = pageSize,
            TotalRecords = total,
            TotalPages = total == 0 ? 0 : (int)Math.Ceiling(total / (double)pageSize)
        };

        if (total == 0)
            return response;

        var ids = await _context.Database
            .SqlQuery<int>($@"
                SELECT ro.id AS [Value]
                FROM replenishment_orders ro
                LEFT JOIN starnet_branches br ON br.id = ro.branch_id
                LEFT JOIN starnet_warehouses w ON w.id = ro.warehouse_id
                LEFT JOIN starnet_warehouses sw ON sw.id = ro.shipping_warehouse_id
                WHERE ({statusIds} IS NULL OR ISNULL(ro.statusId, 0) IN (
                        SELECT CAST(value AS int) FROM STRING_SPLIT({statusIds}, ',')))
                  AND ({statusIds} IS NOT NULL OR ISNULL(ro.statusId, 0) <> {draftId})
                  AND ({startDate} IS NULL OR ro.createdAt >= {startDate})
                  AND ({endDate} IS NULL OR ro.createdAt <= {endDate})
                  AND ({folio} IS NULL OR ro.bill_code LIKE '%' + {folio} + '%'
                       OR ro.root_bill_code LIKE '%' + {folio} + '%')
                  AND ({branchCode} IS NULL OR br.code = {branchCode})
                  AND ({warehouseCode} IS NULL OR LTRIM(RTRIM(w.code)) = {warehouseCode})
                  AND ({sourceWarehouseCode} IS NULL OR LTRIM(RTRIM(sw.code)) = {sourceWarehouseCode})
                  AND ({linkedIds} IS NULL OR CHARINDEX(',' + CAST(ro.id AS varchar(12)) + ',', {linkedIds}) > 0)
                ORDER BY ro.id DESC
                OFFSET {offset} ROWS FETCH NEXT {pageSize} ROWS ONLY")
            .ToListAsync();

        var rows = await GetSummaryRowsAsync(ids);

        response.Replenishments = ids
            .Select(id => rows.FirstOrDefault(r => r.ReplenishmentId == id))
            .Where(r => r != null)
            .Select(r => ToSummary(r!, new ReplenishmentSummaryResponse()))
            .ToList();

        return response;
    }

    public async Task<ReplenishmentDetailResponse?> GetDetailByFolioAsync(string folio)
    {
        if (string.IsNullOrWhiteSpace(folio))
            return null;

        folio = folio.Trim();

        var id = await _context.Database
            .SqlQuery<int>($@"
                SELECT TOP 1 ro.id AS [Value]
                FROM replenishment_orders ro
                WHERE ro.bill_code = {folio}
                ORDER BY ro.id DESC")
            .FirstOrDefaultAsync();

        // Un folio REAB-… del sistema de reabastecimiento lleva a su solicitud de surtido, que
        // existe solo después de que IT aprueba y si el CEDIS tuvo algo que surtir.
        if (id == 0)
            id = await _context.Database
                .SqlQuery<int>($@"
                    SELECT TOP 1 ar.replenishment_order_id AS [Value]
                    FROM replenishment_api_requests ar
                    WHERE ar.bamboo_order_no = {folio} AND ar.replenishment_order_id > 0")
                .FirstOrDefaultAsync();

        if (id == 0)
            return null;

        var row = (await GetSummaryRowsAsync([id])).FirstOrDefault();
        if (row == null)
            return null;

        var detail = ToSummary(row, new ReplenishmentDetailResponse());

        var items = await _context.Database
            .SqlQuery<ItemRow>($@"
                SELECT
                    LTRIM(RTRIM(rod.product_code))                                      AS ProductCode,
                    ISNULL(NULLIF(LTRIM(RTRIM(rod.product_name)), ''), pr.name)          AS Product,
                    ISNULL(NULLIF(LTRIM(RTRIM(rod.spec)), ''), LTRIM(RTRIM(pr.spec)))    AS Model,
                    CAST(ISNULL(rod.order_quantity, 0) AS decimal(18, 2))                AS Requested,
                    CAST(ISNULL(sur.qty, 0) AS decimal(18, 2))                           AS Picked,
                    CAST(ISNULL(emb.shipped, 0) AS decimal(18, 2))                       AS Shipped,
                    CAST(ISNULL(emb.received, 0) AS decimal(18, 2))                      AS Received,
                    rod.remark                                                           AS Remark
                FROM replenishment_orders ro
                INNER JOIN replenishment_orders_detail rod ON rod.order_id = ro.id
                OUTER APPLY (
                    SELECT TOP 1 sp.name, sp.spec
                    FROM starnet_products sp
                    WHERE sp.code = rod.product_code AND sp.branch_id = ro.branch_id
                ) pr
                OUTER APPLY (
                    SELECT SUM(kdd.quantity) AS qty
                    FROM kingdee_store_deliveries_detail kdd
                    WHERE kdd.bill_id = ro.storeDeliveryId
                      AND LTRIM(RTRIM(kdd.product_code)) = LTRIM(RTRIM(rod.product_code))
                ) sur
                OUTER APPLY (
                    SELECT
                        SUM(rsd.quantity) AS shipped,
                        SUM(CASE WHEN rs.is_finalized = 1 THEN rsd.quantity ELSE 0 END) AS received
                    FROM replenishment_shipment_detail rsd
                    INNER JOIN replenishment_shipments rs ON rs.id = rsd.shipment_id
                    WHERE rs.order_id = ro.id
                      AND LTRIM(RTRIM(rsd.product_code)) = LTRIM(RTRIM(rod.product_code))
                ) emb
                WHERE ro.id = {id}
                ORDER BY rod.product_code")
            .ToListAsync();

        detail.Items = items
            .Select(i => new ReplenishmentItemResponse
            {
                ProductCode = i.ProductCode,
                Product = i.Product,
                Model = string.IsNullOrWhiteSpace(i.Model) ? null : i.Model,
                Requested = i.Requested,
                Picked = i.Picked,
                Shipped = i.Shipped,
                Received = i.Received,
                InTransit = NotNegative(i.Shipped - i.Received),
                PendingReceipt = NotNegative(i.Picked - i.Received),
                Remark = string.IsNullOrWhiteSpace(i.Remark) ? null : i.Remark
            })
            .ToList();

        var shipments = await _context.Database
            .SqlQuery<ShipmentRow>($@"
                SELECT
                    rs.id                                       AS ShipmentId,
                    rs.created_at                               AS CreatedAt,
                    CAST(ISNULL(rs.is_finalized, 0) AS bit)     AS Received,
                    rs.finalized_at                             AS ReceivedAt,
                    kstd.bill_code                              AS KingdeeReceiptFolio,
                    rs.remark                                   AS Remark
                FROM replenishment_shipments rs
                LEFT JOIN kingdee_store_TakeDeliveries kstd ON kstd.Id = rs.takeDeliveryId
                WHERE rs.order_id = {id}
                ORDER BY rs.id")
            .ToListAsync();

        var shipmentItems = await _context.Database
            .SqlQuery<ShipmentItemRow>($@"
                SELECT
                    rsd.shipment_id                                 AS ShipmentId,
                    LTRIM(RTRIM(rsd.product_code))                  AS ProductCode,
                    CAST(ISNULL(rsd.quantity, 0) AS decimal(18, 2)) AS Quantity
                FROM replenishment_shipment_detail rsd
                INNER JOIN replenishment_shipments rs ON rs.id = rsd.shipment_id
                WHERE rs.order_id = {id}
                ORDER BY rsd.shipment_id, rsd.product_code")
            .ToListAsync();

        detail.Shipments = shipments
            .Select(s =>
            {
                var own = shipmentItems
                    .Where(i => i.ShipmentId == s.ShipmentId)
                    .Select(i => new ReplenishmentShipmentItemResponse
                    {
                        ProductCode = i.ProductCode,
                        Quantity = i.Quantity
                    })
                    .ToList();

                return new ReplenishmentShipmentResponse
                {
                    ShipmentId = s.ShipmentId,
                    CreatedAt = s.CreatedAt,
                    Received = s.Received,
                    ReceivedAt = s.ReceivedAt,
                    KingdeeReceiptFolio = s.KingdeeReceiptFolio,
                    Remark = string.IsNullOrWhiteSpace(s.Remark) ? null : s.Remark,
                    Units = own.Sum(i => i.Quantity),
                    Items = own
                };
            })
            .ToList();

        return detail;
    }

    private async Task<List<SummaryRow>> GetSummaryRowsAsync(IEnumerable<int> replenishmentIds)
    {
        var ids = string.Join(",", replenishmentIds.Distinct());
        if (ids.Length == 0)
            return [];

        return await _context.Database
            .SqlQuery<SummaryRow>($@"
                SELECT
                    ro.id                                   AS ReplenishmentId,
                    ro.bill_code                            AS Folio,
                    ro.root_bill_code                       AS RootFolio,
                    par.bill_code                           AS ParentFolio,
                    api.order_no                            AS ExternalOrderNo,
                    api.bamboo_order_no                     AS BambooOrderNo,
                    ro.createdAt                            AS CreatedAt,
                    ISNULL(ro.statusId, 0)                  AS StatusId,
                    ISNULL(s.name, '')                      AS StatusRaw,
                    br.code                                 AS BranchCode,
                    ISNULL(br.name, ro.branch_name)         AS Branch,
                    ro.warehouse_id                         AS WarehouseId,
                    LTRIM(RTRIM(w.code))                    AS WarehouseCode,
                    ISNULL(w.name, ro.warehouse_name)       AS Warehouse,
                    ro.shipping_warehouse_id                AS SourceWarehouseId,
                    LTRIM(RTRIM(sw.code))                   AS SourceWarehouseCode,
                    ISNULL(sw.name, ro.shipping_warehouse_name) AS SourceWarehouse,
                    LTRIM(RTRIM(ISNULL(u.vchNombre, '') + ' ' + ISNULL(u.vchApellidos, ''))) AS RequestedBy,
                    ro.remark                               AS Remark,
                    ro.validated_At                         AS ValidatedAt,
                    ro.delivery_datetime                    AS DeliveryDate,
                    ksd.bill_code                           AS KingdeeDeliveryFolio,
                    ksd.bill_date                           AS PickedAt,
                    ISNULL(det.lines, 0)                    AS TotalLines,
                    CAST(ISNULL(det.qty, 0) AS decimal(18, 2))       AS Requested,
                    CAST(ISNULL(pk.qty, 0) AS decimal(18, 2))        AS Picked,
                    CAST(ISNULL(sh.shipped, 0) AS decimal(18, 2))    AS Shipped,
                    CAST(ISNULL(sh.received, 0) AS decimal(18, 2))   AS Received
                FROM replenishment_orders ro
                JOIN STRING_SPLIT({ids}, ',') sp ON sp.value = ro.id
                LEFT JOIN startnet_sales_orders_status s ON s.id = ro.statusId
                LEFT JOIN starnet_branches br ON br.id = ro.branch_id
                LEFT JOIN starnet_warehouses w ON w.id = ro.warehouse_id
                LEFT JOIN starnet_warehouses sw ON sw.id = ro.shipping_warehouse_id
                LEFT JOIN catUsers u ON u.idUsuario = ro.userId
                LEFT JOIN replenishment_orders par ON par.id = ro.parent_order_id
                LEFT JOIN kingdee_store_deliveries ksd ON ksd.id = ro.storeDeliveryId
                -- Pedido del sistema de reabastecimiento: la solicitud ligada a su REAB, o una
                -- hija suya (comparten root_bill_code).
                OUTER APPLY (
                    SELECT TOP 1 ao.order_no, ar.bamboo_order_no
                    FROM replenishment_api_requests ar
                    INNER JOIN replenishment_api_orders ao ON ao.id = ar.order_id
                    INNER JOIN replenishment_orders lo ON lo.id = ar.replenishment_order_id
                    WHERE ar.replenishment_order_id > 0
                      AND (lo.id = ro.id OR lo.bill_code = ro.root_bill_code)
                    ORDER BY CASE WHEN lo.id = ro.id THEN 0 ELSE 1 END
                ) api
                OUTER APPLY (
                    SELECT COUNT(1) AS lines, SUM(ISNULL(d.order_quantity, 0)) AS qty
                    FROM replenishment_orders_detail d
                    WHERE d.order_id = ro.id
                ) det
                OUTER APPLY (
                    SELECT SUM(kdd.quantity) AS qty
                    FROM kingdee_store_deliveries_detail kdd
                    WHERE kdd.bill_id = ro.storeDeliveryId
                ) pk
                OUTER APPLY (
                    SELECT
                        SUM(rsd.quantity) AS shipped,
                        SUM(CASE WHEN rs.is_finalized = 1 THEN rsd.quantity ELSE 0 END) AS received
                    FROM replenishment_shipment_detail rsd
                    INNER JOIN replenishment_shipments rs ON rs.id = rsd.shipment_id
                    WHERE rs.order_id = ro.id
                ) sh")
            .ToListAsync();
    }

    private static T ToSummary<T>(SummaryRow r, T target) where T : ReplenishmentSummaryResponse
    {
        target.ReplenishmentId = r.ReplenishmentId;
        target.Folio = r.Folio;
        target.RootFolio = r.RootFolio;
        target.ParentFolio = r.ParentFolio;
        target.ExternalOrderNo = r.ExternalOrderNo;
        target.BambooOrderNo = r.BambooOrderNo;
        target.CreatedAt = r.CreatedAt;
        target.StatusId = r.StatusId;
        target.StatusRaw = r.StatusRaw;
        target.Status = ReplenishmentStatusMapper.Map(r.StatusId);
        target.BranchCode = r.BranchCode;
        target.Branch = r.Branch;
        target.Warehouse = r.WarehouseId.HasValue
            ? new ReplenishmentWarehouseResponse
            {
                WarehouseId = r.WarehouseId.Value,
                Code = r.WarehouseCode,
                Name = r.Warehouse
            }
            : null;
        target.SourceWarehouse = r.SourceWarehouseId.HasValue
            ? new ReplenishmentWarehouseResponse
            {
                WarehouseId = r.SourceWarehouseId.Value,
                Code = r.SourceWarehouseCode,
                Name = r.SourceWarehouse
            }
            : null;
        target.RequestedBy = string.IsNullOrWhiteSpace(r.RequestedBy) ? null : r.RequestedBy;
        target.Remark = string.IsNullOrWhiteSpace(r.Remark) ? null : r.Remark;
        target.ValidatedAt = r.ValidatedAt;
        target.DeliveryDate = r.DeliveryDate;
        target.KingdeeDeliveryFolio = r.KingdeeDeliveryFolio;
        target.PickedAt = r.PickedAt;
        target.Quantities = new ReplenishmentQuantitiesResponse
        {
            TotalLines = r.TotalLines,
            Requested = r.Requested,
            Picked = r.Picked,
            Shipped = r.Shipped,
            Received = r.Received,
            InTransit = NotNegative(r.Shipped - r.Received),
            PendingReceipt = NotNegative(r.Picked - r.Received)
        };
        return target;
    }

    private static decimal NotNegative(decimal value) => value < 0 ? 0 : value;

    private sealed class SummaryRow
    {
        public int ReplenishmentId { get; set; }
        public string? Folio { get; set; }
        public string? RootFolio { get; set; }
        public string? ParentFolio { get; set; }
        public string? ExternalOrderNo { get; set; }
        public string? BambooOrderNo { get; set; }
        public DateTime? CreatedAt { get; set; }
        public int StatusId { get; set; }
        public string? StatusRaw { get; set; }
        public string? BranchCode { get; set; }
        public string? Branch { get; set; }
        public int? WarehouseId { get; set; }
        public string? WarehouseCode { get; set; }
        public string? Warehouse { get; set; }
        public int? SourceWarehouseId { get; set; }
        public string? SourceWarehouseCode { get; set; }
        public string? SourceWarehouse { get; set; }
        public string? RequestedBy { get; set; }
        public string? Remark { get; set; }
        public DateTime? ValidatedAt { get; set; }
        public DateTime? DeliveryDate { get; set; }
        public string? KingdeeDeliveryFolio { get; set; }
        public DateTime? PickedAt { get; set; }
        public int TotalLines { get; set; }
        public decimal Requested { get; set; }
        public decimal Picked { get; set; }
        public decimal Shipped { get; set; }
        public decimal Received { get; set; }
    }

    private sealed class ItemRow
    {
        public string? ProductCode { get; set; }
        public string? Product { get; set; }
        public string? Model { get; set; }
        public decimal Requested { get; set; }
        public decimal Picked { get; set; }
        public decimal Shipped { get; set; }
        public decimal Received { get; set; }
        public string? Remark { get; set; }
    }

    private sealed class ShipmentRow
    {
        public int ShipmentId { get; set; }
        public DateTime? CreatedAt { get; set; }
        public bool Received { get; set; }
        public DateTime? ReceivedAt { get; set; }
        public string? KingdeeReceiptFolio { get; set; }
        public string? Remark { get; set; }
    }

    private sealed class ShipmentItemRow
    {
        public int ShipmentId { get; set; }
        public string? ProductCode { get; set; }
        public decimal Quantity { get; set; }
    }
}
