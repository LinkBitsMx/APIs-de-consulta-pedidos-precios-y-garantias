namespace ApisConsulta.Application.Consultas.Inventory.Response;

/// <summary>
/// Stock of the CEDIS that Bamboo already committed and Kingdee still counts, per warehouse
/// and SKU, without saying for whom. It is the same rule Bamboo uses to cap what a CEDIS can
/// supply (the "available" IT sees when reviewing a replenishment order).
/// </summary>
public class CommittedInventoryResponse
{
    /// <summary>Moment the data was read (Mexico City time, with offset).</summary>
    public DateTimeOffset AsOf { get; set; }

    public int TotalRecords { get; set; }

    /// <summary>One row per warehouse + SKU with something committed or pending. A pair that is not listed has nothing committed.</summary>
    public List<CommittedInventoryItem> Items { get; set; } = [];
}

public class CommittedInventoryItem
{
    /// <summary>Warehouse code (the same as Kingdee, e.g. <c>80105</c>).</summary>
    public string WarehouseCode { get; set; } = string.Empty;

    public string WarehouseName { get; set; } = string.Empty;

    /// <summary>Product code (the same as the Kingdee material code, e.g. <c>000449</c>).</summary>
    public string Sku { get; set; } = string.Empty;

    /// <summary>Stock Bamboo has for this SKU and warehouse (its copy synced from Kingdee).</summary>
    public int ErpStock { get; set; }

    /// <summary>Held by sales orders that are being picked, packed or waiting to leave.</summary>
    public int CommittedSalesQty { get; set; }

    /// <summary>
    /// Held by replenishment orders from this CEDIS that did not leave yet (from review of
    /// goods to picked), for any destination. Includes the ones created from approved API orders.
    /// </summary>
    public int CommittedReplenishmentQty { get; set; }

    /// <summary><c>committedSalesQty + committedReplenishmentQty</c>.</summary>
    public int CommittedQty { get; set; }

    /// <summary>What the CEDIS can still give: <c>erpStock − committedQty</c>, never below 0.</summary>
    public int AvailableQty { get; set; }

    /// <summary>
    /// Pieces of API orders still waiting for review. Not committed yet (they are not in
    /// <c>committedQty</c>): the stock is held when IT approves.
    /// </summary>
    public int PendingApiQty { get; set; }
}

/// <summary>Raw row of the committed query (one per warehouse + SKU).</summary>
public class CommittedInventoryRow
{
    public string WarehouseCode { get; set; } = string.Empty;
    public string WarehouseName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public int ErpStock { get; set; }
    public int SalesQty { get; set; }
    public int ReplenishmentQty { get; set; }
    public int PendingApiQty { get; set; }
}
