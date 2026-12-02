namespace ApisConsulta.Application.Consultas.Inventory.Response;

/// <summary>
/// Stock of one warehouse, per product, as Bamboo has it (its copy synced from Kingdee).
/// Built for Flowmo's partial inventory (blind counts compare against <c>erpStock</c>).
/// </summary>
public class InventoryStockResponse
{
    /// <summary>Server time when the data was read.</summary>
    public DateTime GeneratedAt { get; set; }

    public string WarehouseCode { get; set; } = string.Empty;
    public string WarehouseName { get; set; } = string.Empty;

    /// <summary>One row per product of the warehouse's branch that matches the filters.</summary>
    public List<InventoryStockItem> Items { get; set; } = [];
}

public class InventoryStockItem
{
    /// <summary>Product code (the same as the Kingdee material code, e.g. <c>001439</c>).</summary>
    public string Sku { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    /// <summary>Unit of measure (<c>starnet_products.unit</c>, e.g. <c>PZA</c>). May be empty.</summary>
    public string Unit { get; set; } = string.Empty;

    /// <summary>Category code (<c>starnet_products.category_id</c>, e.g. <c>06002002</c>).</summary>
    public string CategoryCode { get; set; } = string.Empty;

    /// <summary>Category name from <c>starnet_products_categories</c>. Empty when the code has no name.</summary>
    public string CategoryName { get; set; } = string.Empty;

    /// <summary>
    /// What Kingdee has in the warehouse (<c>actual_inventory_qty</c>). This is what is
    /// physically there: reserved goods stay on the shelf until they leave, so a
    /// physical count must be compared against this figure, not against <c>deliverableQty</c>.
    /// </summary>
    public decimal ErpStock { get; set; }

    /// <summary>What Bamboo can deliver from this warehouse (<c>deliverable_qty</c>).</summary>
    public decimal DeliverableQty { get; set; }

    /// <summary>Held by paid orders still being picked (same rule as <c>/api/inventory/reserved</c>).</summary>
    public int ReservedQty { get; set; }
}

/// <summary>A product category with how many products of the warehouse use it.</summary>
public class InventoryCategoryItem
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    /// <summary>Products of the warehouse's branch in this category.</summary>
    public int Products { get; set; }

    /// <summary>Of those, how many have stock in this warehouse (<c>erpStock &gt; 0</c>).</summary>
    public int ProductsWithStock { get; set; }
}

public class InventoryWarehouseItem
{
    /// <summary>Warehouse code (the same as the Kingdee warehouse code, e.g. <c>80105</c>).</summary>
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    /// <summary><c>starnet_warehouses.category</c> (e.g. <c>CEDIS</c>). May be empty.</summary>
    public string Category { get; set; } = string.Empty;

    /// <summary>Whether the warehouse sells (<c>sales_enabled = 1</c>).</summary>
    public bool SalesEnabled { get; set; }
}

/// <summary>Raw row of the stock query.</summary>
public class InventoryStockRow
{
    public string Sku { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public string CategoryCode { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public decimal ErpStock { get; set; }
    public decimal DeliverableQty { get; set; }
}

/// <summary>Raw row of the warehouse lookup.</summary>
public class InventoryWarehouseRow
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public bool SalesEnabled { get; set; }
}
