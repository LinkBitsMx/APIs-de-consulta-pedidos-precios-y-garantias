using ApisConsulta.Application.PreOrdenes.Models;
using ApisConsulta.Application.PreOrdenes.Requests;
using ApisConsulta.Application.PreOrdenes.Response;

namespace ApisConsulta.Application.Interfaces;

public interface IPreOrdenRepository
{
    /// <summary>Indica si existe un cliente con el customer_code indicado en la tabla customers.</summary>
    Task<bool> ExisteCustomerAsync(string customerCode);

    /// <summary>Busca la sucursal por <c>departments.code</c>; null si no existe.</summary>
    Task<SucursalInfo?> GetSucursalAsync(string branchCode);

    /// <summary>
    /// Paqueterías activas (<c>delivery_services_config.statusId = 1</c>) con cobertura
    /// habilitada en el código postal, igual que las lista ERP-MX al capturar el domicilio.
    /// </summary>
    Task<IReadOnlyList<PaqueteriaOpcionResponse>> GetPaqueteriasAsync(string postalCode);

    /// <summary>Fleteras: mismo filtro que la lista de fleteras de la cotización en ERP-MX.</summary>
    Task<IReadOnlyList<FleteraOpcionResponse>> GetFleterasAsync();

    /// <summary>
    /// Puntos de recolección: los almacenes que la cotización de ERP-MX ofrece para surtir a
    /// esa sucursal (<c>departments.id</c>; sin sucursal, o si no tiene almacenes ligados, los compartidos
    /// por varias), más todos los CEDIS habilitados.
    /// </summary>
    Task<IReadOnlyList<CedisOpcionResponse>> GetCedisAsync(int? departmentId);

    /// <summary>Usuario activo con ese código de vendedor (catUsers.code_seller); null si no existe.</summary>
    Task<VendedorInfo?> GetVendedorAsync(string sellerCode);

    /// <summary>Indica si el folio de cupón ya se usó en otra pre-orden.</summary>
    Task<bool> ExisteCuponAsync(string code);

    /// <summary>Folio de la pre-orden que ya trae ese número de pedido; null si no existe.</summary>
    Task<string?> GetFolioPorPedidoAsync(string orderNo);

    /// <summary>De los códigos indicados (separados por coma), los que existen en <c>starnet_warehouses</c>.</summary>
    Task<IReadOnlyList<string>> GetAlmacenesExistentesAsync(string codigos);

    /// <summary>Inserta la pre-orden con sus items y los datos de entrega y pago.</summary>
    Task<PreOrdenResponse> CrearAsync(CrearPreOrdenRequest request, PreOrdenDatosResueltos resueltos);

    Task<IReadOnlyList<PreOrdenResumenResponse>> GetAllAsync(string? estatus, string? orderNo = null);
    Task<IReadOnlyList<PreOrdenMetricasResponse>> GetMetricasAsync(string? estatus);
    Task<PreOrdenResponse?> GetByIdAsync(int id);
    Task<IReadOnlyList<PreOrdenResponse>> GetAllDetalladoAsync(string? estatus);

    // ---- GET /api/preorders/status ----

    /// <summary>
    /// Ids de pre-órdenes con algún movimiento desde <paramref name="since"/>: sus cotizaciones,
    /// la asignación por almacén, la bitácora de la cotización o la cancelación.
    /// </summary>
    Task<IReadOnlyList<int>> GetPreOrderIdsWithActivitySinceAsync(DateTime since);

    /// <summary>
    /// Página de cabeceras de pre-orden con el total de renglones del filtro (<c>TotalRecords</c>).
    /// Las listas vienen normalizadas como <c>,a,b,</c> (o null).
    /// </summary>
    Task<IReadOnlyList<PreOrderStatusHeaderRow>> GetPreOrderStatusHeadersAsync(
        string? orderNos, string? folios, string? estatus, DateTime? since, string? activeIds,
        DateTime? createdFrom, DateTime? createdTo, int offset, int pageSize);

    /// <summary>Cotizaciones de las pre-órdenes indicadas con su asignación por almacén (una fila por almacén).</summary>
    Task<IReadOnlyList<PreOrderStatusWarehouseRow>> GetPreOrderStatusWarehousesAsync(string preOrderIds);

    /// <summary>SKUs y piezas por cotización y almacén (carrito de surtido).</summary>
    Task<IReadOnlyList<PreOrderStatusItemRow>> GetPreOrderStatusItemsAsync(string preOrderIds);

    /// <summary>Último movimiento de la bitácora por cotización.</summary>
    Task<IReadOnlyList<PreOrderStatusActivityRow>> GetPreOrderStatusActivityAsync(string preOrderIds);
}
