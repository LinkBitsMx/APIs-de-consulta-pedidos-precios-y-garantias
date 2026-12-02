using ApisConsulta.Application.CompraAnticipada.Models;
using ApisConsulta.Application.CompraAnticipada.Queries;
using ApisConsulta.Application.CompraAnticipada.Response;

namespace ApisConsulta.Application.Interfaces;

/// <summary>Pre-órdenes de Compra Anticipada (<c>PreorderPurchases</c>, módulo del ERP-MX).</summary>
public interface ICompraAnticipadaRepository
{
    Task<SucursalCompraInfo?> GetSucursalAsync(string branchCode);
    Task<CedisInfo?> GetCedisAsync(string cedisCode);

    /// <summary>Almacenes por código (cualquier categoría). Los que no existen no vienen.</summary>
    Task<List<AlmacenInfo>> GetAlmacenesAsync(IReadOnlyCollection<string> codes);

    /// <summary>
    /// ¿El folio del cupón ya está en otra pre-orden viva? Revisa Compra Anticipada y
    /// REGIONES (<c>request_quotation_coupons</c>).
    /// </summary>
    Task<bool> CuponEnUsoAsync(string code);

    /// <summary>Folio de la pre-orden que ya recibió este pedido de la Tienda Online; null si ninguna.</summary>
    Task<string?> GetFolioPorPedidoAsync(string orderNo);
    Task<UsuarioInfo?> GetUsuarioActivoAsync(int userId);
    Task<ClienteCompraInfo?> GetClienteAsync(string customerCode);

    /// <summary>¿La terminal POS es de la sucursal y está activa?</summary>
    Task<bool> TerminalEsDeSucursalAsync(string terminalCode, int branchId);

    /// <summary>
    /// Nombre y precio de cada renglón en el catálogo de la sucursal, en el orden de
    /// <paramref name="items"/> (<c>Idx</c> = posición). Un SKU repetido se cotiza con su
    /// cantidad total en la orden.
    /// </summary>
    Task<List<MaterialPrecioInfo>> GetMaterialesAsync(
        int branchId, int? priceType, IReadOnlyList<(string MaterialNumber, decimal Qty)> items);

    /// <summary>
    /// Crea la pre-orden con <c>sp_PreorderPurchase_Create</c> y la marca como surtida
    /// por el CEDIS, en una sola transacción. Devuelve el <c>OrderId</c>.
    /// </summary>
    Task<long> CrearPreordenCedisAsync(PreordenCedisResuelta datos);

    Task<PreordenCompraResponse?> GetByIdAsync(long orderId);
    Task<PagedPreordenesCompraResponse> GetListAsync(PreordenesCompraFilter filter);
    Task<List<CedisResponse>> GetCedisListAsync();
}
