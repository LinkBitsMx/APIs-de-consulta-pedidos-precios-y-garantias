namespace ApisConsulta.Application.PreOrdenes.Response;

/// <summary>
/// Where each pre-order of the Online Store is after it reaches Bamboo: the pre-order itself
/// (pending, converted, cancelled) and, once converted, each quotation it became and the
/// fulfillment stage of every warehouse that supplies it (picking, validation, packing,
/// label, collected...). Used by <c>GET /api/preorders/status</c>.
/// </summary>
public class PreOrderStatusResponse
{
    /// <summary>Moment the data was read (Mexico City time, with offset).</summary>
    public DateTimeOffset AsOf { get; set; }

    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalRecords { get; set; }
    public int TotalPages { get; set; }

    public List<PreOrderStatusItem> PreOrders { get; set; } = [];
}

public class PreOrderStatusItem
{
    public int Id { get; set; }

    /// <summary>Bamboo folio of the pre-order (e.g. <c>CMX2A102182-00956</c>).</summary>
    public string Folio { get; set; } = string.Empty;

    /// <summary>Order number in the Online Store.</summary>
    public string? OrderNo { get; set; }
    public DateTime? OrderDate { get; set; }
    public string CustomerCode { get; set; } = string.Empty;
    public string? BranchCode { get; set; }

    /// <summary>PICKUP, PARCEL or FREIGHT; null on older pre-orders.</summary>
    public string? DeliveryMethod { get; set; }

    /// <summary>Status of the pre-order: PENDING, TAKEN, CONVERTED or CANCELLED.</summary>
    public string Status { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }

    /// <summary>
    /// Least advanced stage among its warehouses (see <c>warehouses[].stage</c>); the order is
    /// complete when it says COLLECTED or RECEIVED. <c>null</c> while the pre-order is not
    /// converted; CANCELLED when the pre-order or all its quotations were cancelled.
    /// </summary>
    public string? FulfillmentStage { get; set; }

    /// <summary>
    /// Latest date Bamboo recorded for the pre-order, its quotations, their warehouses or the
    /// quotation log (collection and shipping are only dated there).
    /// </summary>
    public DateTime LastActivityAt { get; set; }

    /// <summary>Quotations the pre-order became when the seller converted it (one per city when it is split).</summary>
    public List<PreOrderQuotationStatus> Quotations { get; set; } = [];
}

public class PreOrderQuotationStatus
{
    /// <summary>Quotation folio in Bamboo (e.g. <c>2612-00805</c>).</summary>
    public string QuotationFolio { get; set; } = string.Empty;

    /// <summary>City the quotation was split for (CDMX, GDL...); null when it was not split.</summary>
    public string? City { get; set; }

    /// <summary>
    /// PENDING_PAYMENT_VALIDATION (Finance has not validated the payment yet; no warehouse is
    /// picking), PAYMENT_VALIDATED (sent to the warehouses) or CANCELLED. Any other Bamboo status
    /// comes as OTHER (see <c>statusRaw</c>).
    /// </summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>Bamboo status name as shown in the ERP (Spanish).</summary>
    public string StatusRaw { get; set; } = string.Empty;

    /// <summary>Latest date Bamboo recorded for this quotation or its warehouses.</summary>
    public DateTime? LastActivityAt { get; set; }

    public List<PreOrderWarehouseStatus> Warehouses { get; set; } = [];
}

public class PreOrderWarehouseStatus
{
    /// <summary>Warehouse code (the same as Kingdee, e.g. <c>80105</c>).</summary>
    public string WarehouseCode { get; set; } = string.Empty;
    public string WarehouseName { get; set; } = string.Empty;

    /// <summary>
    /// Fulfillment stage of this warehouse: WAITING_PAYMENT_VALIDATION, WAITING_PICKING,
    /// OUT_OF_STOCK, IN_PICKING, PICKED, IN_SECURITY_CHECK, SECURITY_CHECKED, IN_PACKING, PACKED,
    /// IN_SHIPPING_LABEL, SHIPPING_LABEL_READY, READY_FOR_COLLECTION, NOT_SENT, SENT, COLLECTED,
    /// RECEIVED, CANCELLED or OTHER (see <c>statusRaw</c>).
    /// </summary>
    public string Stage { get; set; } = string.Empty;

    /// <summary>Bamboo status id and name of this warehouse (Spanish), as shown in the ERP; null before the warehouse gets the order.</summary>
    public int? StatusId { get; set; }
    public string StatusRaw { get; set; } = string.Empty;

    /// <summary>When the warehouse got the order (after the payment was validated).</summary>
    public DateTime? AssignedAt { get; set; }
    public DateTime? PickingStartedAt { get; set; }
    public DateTime? PickedAt { get; set; }
    /// <summary>End of the security check after picking.</summary>
    public DateTime? SecurityCheckedAt { get; set; }
    public DateTime? PackingStartedAt { get; set; }
    public DateTime? PackedAt { get; set; }

    public int? Boxes { get; set; }

    /// <summary>SKUs and pieces this warehouse supplies for the quotation.</summary>
    public List<PreOrderWarehouseItem> Items { get; set; } = [];
}

public class PreOrderWarehouseItem
{
    public string Sku { get; set; } = string.Empty;
    public int Quantity { get; set; }
}

// ---- Raw rows of the queries ----

public class PreOrderStatusHeaderRow
{
    public int Id { get; set; }
    public string Folio { get; set; } = string.Empty;
    public string? OrderNo { get; set; }
    public DateTime? OrderDate { get; set; }
    public string CustomerCode { get; set; } = string.Empty;
    public string? BranchCode { get; set; }
    public string? DeliveryMethod { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    public int TotalRecords { get; set; }
}

public class PreOrderStatusWarehouseRow
{
    public int PreOrderId { get; set; }
    public int QuoteId { get; set; }
    public string QuotationFolio { get; set; } = string.Empty;
    public string? City { get; set; }
    public int? QuoteStatusId { get; set; }
    public string? QuoteStatusName { get; set; }
    public DateTime? QuoteUpdatedAt { get; set; }
    public int? WarehouseId { get; set; }
    public string? WarehouseCode { get; set; }
    public string? WarehouseName { get; set; }
    public int? StatusId { get; set; }
    public string? StatusName { get; set; }
    public DateTime? AssignedAt { get; set; }
    public DateTime? PickingStartedAt { get; set; }
    public DateTime? PickedAt { get; set; }
    public DateTime? SecurityCheckedAt { get; set; }
    public DateTime? PackingStartedAt { get; set; }
    public DateTime? PackedAt { get; set; }
    public DateTime? PackingCheckedAt { get; set; }
    public int? Boxes { get; set; }
}

public class PreOrderStatusActivityRow
{
    public int QuoteId { get; set; }
    public DateTime? LastEventAt { get; set; }
}

public class PreOrderStatusItemRow
{
    public int QuoteId { get; set; }
    public int WarehouseId { get; set; }
    public string? WarehouseCode { get; set; }
    public string? WarehouseName { get; set; }
    public string Sku { get; set; } = string.Empty;
    public int Quantity { get; set; }
}
