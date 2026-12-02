using ApisConsulta.Application.Consultas.Inventory.Response;
using ApisConsulta.Application.Interfaces;
using ApisConsulta.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApisConsulta.Infrastructure.Repositories;

/// <summary>
/// Inventario que Bamboo aparta para pedidos pagados que siguen en surtido.
///
/// Es exactamente lo que resta la vista vw_StockProducts del ERP (columna qtyPro):
/// renglones de cotización con estatus 27 (pago validado) cuya asignación de surtido
/// está en 27, 1 o 2, en ese mismo almacén. Kingdee no lo descuenta hasta que la
/// mercancía sale, por eso su existencia es mayor que el disponible de Bamboo.
/// Si cambia la regla de la vista, hay que cambiarla aquí también.
/// </summary>
public class InventoryRepository : IInventoryRepository
{
    private readonly ApplicationDbContext _context;
    public InventoryRepository(ApplicationDbContext context) => _context = context;

    public async Task<List<ReservedInventoryRow>> GetReservedRowsAsync(string? skus, string? warehouseCodes)
    {
        // Un renglón por SKU + almacén + pedido. La vista cruza cada renglón de la
        // cotización con CADA asignación de surtido vigente, así que un pedido con
        // N asignaciones se resta N veces: CountedQty = Quantity × N reproduce esa
        // cifra (la que usa Bamboo) y Quantity queda con la cantidad real.
        return await _context.Database
            .SqlQuery<ReservedInventoryRow>($@"
                SELECT
                    d.Sku                              AS Sku,
                    LTRIM(RTRIM(w.code))               AS WarehouseCode,
                    ISNULL(w.name, '')                 AS WarehouseName,
                    ISNULL(inv.Qty, 0)                 AS ErpStock,
                    q.id                               AS QuoteId,
                    q.billCode                         AS Folio,
                    d.Qty                              AS Quantity,
                    d.Qty * a.Cnt                      AS CountedQty,
                    CASE a.Stage WHEN 3 THEN 2 WHEN 2 THEN 1 ELSE 27 END AS PickingStatusId,
                    q.created_at                       AS CreatedAt
                FROM (
                    SELECT qd.quote_id, qd.warehouse_id, qd.CodeProduct,
                           LTRIM(RTRIM(qd.CodeProduct)) AS Sku,
                           SUM(ISNULL(qd.quantity, 0))  AS Qty
                    FROM quotation_detail qd
                    WHERE qd.quote_id IN (SELECT q2.id FROM quotation q2 WHERE q2.status_id = 27)
                    GROUP BY qd.quote_id, qd.warehouse_id, qd.CodeProduct
                ) d
                JOIN quotation q ON q.id = d.quote_id
                JOIN starnet_warehouses w ON w.id = d.warehouse_id
                CROSS APPLY (
                    SELECT COUNT(1) AS Cnt,
                           MAX(CASE s.status_id WHEN 2 THEN 3 WHEN 1 THEN 2 ELSE 1 END) AS Stage
                    FROM startnet_sales_orders_picking_assignment s
                    WHERE s.order_id = q.id
                      AND s.status_id IN (27, 1, 2)
                ) a
                OUTER APPLY (
                    SELECT TOP 1 i.actual_inventory_qty AS Qty
                    FROM starnet_products sp
                    JOIN starnet_inventories i ON i.product_id = sp.id AND i.warehouse_id = w.id
                    WHERE sp.code = d.CodeProduct
                      AND sp.branch_id = w.branch_id
                ) inv
                WHERE q.status_id = 27
                  AND a.Cnt > 0
                  AND d.Qty > 0
                  AND ({skus} IS NULL OR {skus} LIKE '%,' + d.Sku + ',%')
                  AND ({warehouseCodes} IS NULL OR {warehouseCodes} LIKE '%,' + LTRIM(RTRIM(w.code)) + ',%')")
            .ToListAsync();
    }

    /// <summary>
    /// Existencia de un almacén por producto, para el inventario parcial de Flowmo.
    ///
    /// Los productos son por sucursal (<c>starnet_products.branch_id</c>), así que se toman
    /// los de la sucursal del almacén; si un código está repetido en la sucursal se usa el
    /// renglón de menor id, como en la consulta de apartado (TOP 1). La existencia es la
    /// copia de Kingdee (<c>actual_inventory_qty</c>) y lo entregable (<c>deliverable_qty</c>);
    /// sin renglón en <c>starnet_inventories</c> la existencia es 0. El nombre de la
    /// categoría sale de <c>starnet_products_categories</c> por su código.
    /// </summary>
    public async Task<List<InventoryStockRow>> GetStockRowsAsync(string warehouseCode, string? categoryCodes, string? skus, bool onlyWithStock)
    {
        var withStock = onlyWithStock ? 1 : 0;
        return await _context.Database
            .SqlQuery<InventoryStockRow>($@"
                SELECT
                    p.Sku                                              AS Sku,
                    LTRIM(RTRIM(p.Name))                               AS Name,
                    p.Unit                                             AS Unit,
                    p.CategoryCode                                     AS CategoryCode,
                    LTRIM(RTRIM(ISNULL(cat.name, '')))                 AS CategoryName,
                    CAST(ISNULL(inv.Qty, 0) AS DECIMAL(18, 4))         AS ErpStock,
                    CAST(ISNULL(inv.Deliverable, 0) AS DECIMAL(18, 4)) AS DeliverableQty
                FROM (
                    SELECT TOP 1 id, branch_id
                    FROM starnet_warehouses
                    WHERE LTRIM(RTRIM(code)) = {warehouseCode}
                ) w
                JOIN (
                    SELECT sp.id, sp.branch_id,
                           LTRIM(RTRIM(sp.code))                     AS Sku,
                           ISNULL(sp.name, '')                       AS Name,
                           LTRIM(RTRIM(ISNULL(sp.unit, '')))          AS Unit,
                           LTRIM(RTRIM(ISNULL(sp.category_id, '')))  AS CategoryCode,
                           ROW_NUMBER() OVER (PARTITION BY sp.branch_id, LTRIM(RTRIM(sp.code)) ORDER BY sp.id) AS Rn
                    FROM starnet_products sp
                    WHERE sp.code IS NOT NULL AND LTRIM(RTRIM(sp.code)) <> ''
                ) p ON p.branch_id = w.branch_id
                OUTER APPLY (
                    SELECT TOP 1 i.actual_inventory_qty AS Qty, i.deliverable_qty AS Deliverable
                    FROM starnet_inventories i
                    WHERE i.product_id = p.id AND i.warehouse_id = w.id
                ) inv
                OUTER APPLY (
                    SELECT TOP 1 c.name
                    FROM starnet_products_categories c
                    WHERE LTRIM(RTRIM(c.code)) = p.CategoryCode
                ) cat
                WHERE p.Rn = 1
                  AND ({categoryCodes} IS NULL OR {categoryCodes} LIKE '%,' + p.CategoryCode + ',%')
                  AND ({skus} IS NULL OR {skus} LIKE '%,' + p.Sku + ',%')
                  AND ({withStock} = 0 OR ISNULL(inv.Qty, 0) <> 0)")
            .ToListAsync();
    }

    public async Task<List<InventoryWarehouseRow>> GetWarehousesAsync(string? code)
    {
        return await _context.Database
            .SqlQuery<InventoryWarehouseRow>($@"
                SELECT
                    LTRIM(RTRIM(w.code))                              AS Code,
                    LTRIM(RTRIM(ISNULL(w.name, '')))                  AS Name,
                    LTRIM(RTRIM(ISNULL(w.category, '')))              AS Category,
                    CAST(CASE WHEN w.sales_enabled = 1 THEN 1 ELSE 0 END AS BIT) AS SalesEnabled
                FROM starnet_warehouses w
                WHERE w.code IS NOT NULL
                  AND ({code} IS NULL OR LTRIM(RTRIM(w.code)) = {code})")
            .ToListAsync();
    }
}
