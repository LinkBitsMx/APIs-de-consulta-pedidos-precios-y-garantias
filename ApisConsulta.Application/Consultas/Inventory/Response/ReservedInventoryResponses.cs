namespace ApisConsulta.Application.Consultas.Inventory.Response;

/// <summary>
/// Stock that Bamboo holds for orders that are already paid and still being picked.
/// Kingdee does not subtract it until the goods leave the warehouse, so
/// <c>Kingdee stock − reservedQty</c> is what Bamboo can still sell.
/// </summary>
public class ReservedInventoryResponse
{
    /// <summary>Server time when the data was read.</summary>
    public DateTime GeneratedAt { get; set; }

    /// <summary>One row per SKU + warehouse with something reserved. A pair that is not listed has 0 reserved.</summary>
    public List<ReservedInventoryItem> Items { get; set; } = [];
}

public class ReservedInventoryItem
{
    /// <summary>Product code (the same as the Kingdee material code, e.g. <c>001439</c>).</summary>
    public string Sku { get; set; } = string.Empty;

    /// <summary>Warehouse code (the same as the Kingdee warehouse code, e.g. <c>80105</c>).</summary>
    public string WarehouseCode { get; set; } = string.Empty;

    public string WarehouseName { get; set; } = string.Empty;

    /// <summary>Stock Bamboo has for this SKU and warehouse (its copy synced from Kingdee).</summary>
    public int ErpStock { get; set; }

    /// <summary>
    /// Quantity Bamboo subtracts for paid orders still being picked. It is the same
    /// figure Bamboo uses; it can be more than the sum of <c>orders</c> when an order
    /// was sent to picking twice (Bamboo counts it twice).
    /// </summary>
    public int ReservedQty { get; set; }

    /// <summary>What Bamboo can still sell: <c>erpStock − reservedQty</c>, never below 0.</summary>
    public int AvailableQty { get; set; }

    /// <summary>Orders that hold the stock. Only when <c>includeOrders=true</c>.</summary>
    public List<ReservedInventoryOrder>? Orders { get; set; }
}

public class ReservedInventoryOrder
{
    /// <summary>Bamboo order id.</summary>
    public int QuoteId { get; set; }

    /// <summary>Bamboo order folio (e.g. <c>2611-00164</c>). May be empty.</summary>
    public string? Folio { get; set; }

    public int Quantity { get; set; }

    /// <summary>
    /// Picking stage: <c>PAID_WAITING_PICKING</c>, <c>NOT_STARTED</c> or <c>IN_PROGRESS</c>.
    /// </summary>
    public string PickingStatus { get; set; } = string.Empty;

    /// <summary>When the order was created in Bamboo.</summary>
    public DateTime? CreatedAt { get; set; }
}

/// <summary>Raw row of the reservation query (one per SKU + warehouse + order).</summary>
public class ReservedInventoryRow
{
    public string Sku { get; set; } = string.Empty;
    public string WarehouseCode { get; set; } = string.Empty;
    public string WarehouseName { get; set; } = string.Empty;
    public int ErpStock { get; set; }
    public int QuoteId { get; set; }
    public string? Folio { get; set; }
    public int Quantity { get; set; }
    public int CountedQty { get; set; }
    public int PickingStatusId { get; set; }
    public DateTime? CreatedAt { get; set; }
}
