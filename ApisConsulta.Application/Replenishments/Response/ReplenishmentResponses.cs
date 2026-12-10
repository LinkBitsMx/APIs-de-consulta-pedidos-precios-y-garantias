namespace ApisConsulta.Application.Replenishments.Response;

public class PagedReplenishmentsResponse
{
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalRecords { get; set; }
    public int TotalPages { get; set; }
    public List<ReplenishmentSummaryResponse> Replenishments { get; set; } = [];
}

/// <summary>
/// A replenishment request: goods asked by a store (destination) to a CEDIS (source).
/// English-facing endpoint (reviewed by the China team).
/// </summary>
public class ReplenishmentSummaryResponse
{
    public int ReplenishmentId { get; set; }
    public string? Folio { get; set; }

    /// <summary>
    /// Folio of the original request. When part of a request is split into a new one
    /// (what was left pending), the new one keeps the folio of the first.
    /// </summary>
    public string? RootFolio { get; set; }

    /// <summary>Folio of the request this one was split from. Null for an original request.</summary>
    public string? ParentFolio { get; set; }

    /// <summary>
    /// <c>order_no</c> of the replenishment-system order (POST /api/replenishment-orders) this
    /// request supplies. Null when the request was not created from that system.
    /// </summary>
    public string? ExternalOrderNo { get; set; }

    /// <summary>
    /// Bamboo order of that system's order for this CEDIS (<c>REAB-…</c>, the
    /// <c>bamboo_orders[].bamboo_order_no</c> of POST /api/replenishment-orders). Null when the
    /// request was not created from that system.
    /// </summary>
    public string? BambooOrderNo { get; set; }

    public DateTime? CreatedAt { get; set; }

    /// <summary>Status id in BambooERP (<c>startnet_sales_orders_status</c>).</summary>
    public int StatusId { get; set; }

    /// <summary>Status name exactly as stored in BambooERP (in Spanish).</summary>
    public string? StatusRaw { get; set; }

    /// <summary>
    /// <c>DRAFT</c>, <c>PENDING</c>, <c>IN_PICKING</c>, <c>PICKED</c>, <c>SHIPPED</c>,
    /// <c>RECEIVED</c> or <c>CANCELLED</c>.
    /// </summary>
    public string? Status { get; set; }

    /// <summary>Branch that receives the goods.</summary>
    public string? BranchCode { get; set; }
    public string? Branch { get; set; }

    /// <summary>Warehouse that receives the goods (the store).</summary>
    public ReplenishmentWarehouseResponse? Warehouse { get; set; }

    /// <summary>Warehouse that ships the goods (the CEDIS).</summary>
    public ReplenishmentWarehouseResponse? SourceWarehouse { get; set; }

    /// <summary>User who made the request.</summary>
    public string? RequestedBy { get; set; }

    public string? Remark { get; set; }
    public DateTime? ValidatedAt { get; set; }

    /// <summary>Scheduled delivery date, when the CEDIS set one.</summary>
    public DateTime? DeliveryDate { get; set; }

    /// <summary>
    /// Kingdee outbound document (FBDC…) created when picking is closed. From then on
    /// Kingdee already counts those units as moved, even if they have not arrived.
    /// </summary>
    public string? KingdeeDeliveryFolio { get; set; }

    /// <summary>
    /// When picking was closed: the date of the Kingdee outbound document. Null while
    /// the request has not been picked.
    /// </summary>
    public DateTime? PickedAt { get; set; }

    public ReplenishmentQuantitiesResponse Quantities { get; set; } = new();
}

public class ReplenishmentDetailResponse : ReplenishmentSummaryResponse
{
    /// <summary>One line per product requested, including the ones that were not picked.</summary>
    public List<ReplenishmentItemResponse> Items { get; set; } = [];

    /// <summary>
    /// Truck loads (deliveries). A request can travel in several of them; each one is
    /// received on its own.
    /// </summary>
    public List<ReplenishmentShipmentResponse> Shipments { get; set; } = [];
}

public class ReplenishmentWarehouseResponse
{
    public int WarehouseId { get; set; }
    public string? Code { get; set; }
    public string? Name { get; set; }
}

/// <summary>
/// The same four quantities the ERP shows for a request, plus the two that come from them.
/// </summary>
public class ReplenishmentQuantitiesResponse
{
    /// <summary>Number of product lines requested.</summary>
    public int TotalLines { get; set; }

    /// <summary>Units requested by the store.</summary>
    public decimal Requested { get; set; }

    /// <summary>Units picked by the CEDIS: the Kingdee outbound document.</summary>
    public decimal Picked { get; set; }

    /// <summary>Units loaded on a truck (every delivery).</summary>
    public decimal Shipped { get; set; }

    /// <summary>Units of the deliveries the store already received.</summary>
    public decimal Received { get; set; }

    /// <summary><c>shipped − received</c>: on the road, not received yet.</summary>
    public decimal InTransit { get; set; }

    /// <summary>
    /// <c>picked − received</c>: Kingdee already moved them out of the CEDIS but the
    /// store has not received them (still at the CEDIS or on the road).
    /// </summary>
    public decimal PendingReceipt { get; set; }
}

public class ReplenishmentItemResponse
{
    public string? ProductCode { get; set; }
    public string? Product { get; set; }

    /// <summary>Product model (<c>spec</c>), e.g. <c>LV22W35B</c>. Null when the product has none.</summary>
    public string? Model { get; set; }

    public decimal Requested { get; set; }
    public decimal Picked { get; set; }
    public decimal Shipped { get; set; }
    public decimal Received { get; set; }
    public decimal InTransit { get; set; }
    public decimal PendingReceipt { get; set; }
    public string? Remark { get; set; }
}

public class ReplenishmentShipmentResponse
{
    public int ShipmentId { get; set; }
    public DateTime? CreatedAt { get; set; }

    /// <summary><c>true</c> once the store confirmed it received this delivery.</summary>
    public bool Received { get; set; }

    public DateTime? ReceivedAt { get; set; }

    /// <summary>Kingdee inbound transfer (FBDR…) created when the store receives it.</summary>
    public string? KingdeeReceiptFolio { get; set; }

    public string? Remark { get; set; }
    public decimal Units { get; set; }
    public List<ReplenishmentShipmentItemResponse> Items { get; set; } = [];
}

public class ReplenishmentShipmentItemResponse
{
    public string? ProductCode { get; set; }
    public decimal Quantity { get; set; }
}
