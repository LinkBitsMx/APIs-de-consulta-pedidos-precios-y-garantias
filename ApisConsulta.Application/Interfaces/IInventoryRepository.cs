using ApisConsulta.Application.Consultas.Inventory.Response;

namespace ApisConsulta.Application.Interfaces;

public interface IInventoryRepository
{
    /// <summary>
    /// Inventario apartado por pedidos pagados que siguen en surtido: un renglón por
    /// SKU + almacén + pedido. <paramref name="skus"/> y <paramref name="warehouseCodes"/>
    /// vienen como <c>,a,b,</c> o <c>null</c> (sin filtro).
    /// </summary>
    Task<List<ReservedInventoryRow>> GetReservedRowsAsync(string? skus, string? warehouseCodes);

    /// <summary>
    /// Inventario comprometido por almacén + SKU con la regla del ERP (ClssNetInventory):
    /// ventas en surtido/empaque y reabastecimientos que no han salido, más lo pendiente de
    /// pedidos de la API. Sin <paramref name="warehouseCodes"/> = los CEDIS. Las listas vienen
    /// como <c>,a,b,</c> o <c>null</c>.
    /// </summary>
    Task<List<CommittedInventoryRow>> GetCommittedRowsAsync(string? skus, string? warehouseCodes);

    /// <summary>
    /// Existencia por producto en un almacén: un renglón por código de producto de la
    /// sucursal del almacén. <paramref name="categoryCodes"/> y <paramref name="skus"/>
    /// vienen como <c>,a,b,</c> o <c>null</c> (sin filtro).
    /// </summary>
    Task<List<InventoryStockRow>> GetStockRowsAsync(string warehouseCode, string? categoryCodes, string? skus, bool onlyWithStock);

    /// <summary>Almacenes; con <paramref name="code"/> solo ese (lista vacía si no existe).</summary>
    Task<List<InventoryWarehouseRow>> GetWarehousesAsync(string? code);
}
