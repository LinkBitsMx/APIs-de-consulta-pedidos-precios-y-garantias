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
    /// Existencia por producto en un almacén: un renglón por código de producto de la
    /// sucursal del almacén. <paramref name="categoryCodes"/> y <paramref name="skus"/>
    /// vienen como <c>,a,b,</c> o <c>null</c> (sin filtro).
    /// </summary>
    Task<List<InventoryStockRow>> GetStockRowsAsync(string warehouseCode, string? categoryCodes, string? skus, bool onlyWithStock);

    /// <summary>Almacenes; con <paramref name="code"/> solo ese (lista vacía si no existe).</summary>
    Task<List<InventoryWarehouseRow>> GetWarehousesAsync(string? code);
}
