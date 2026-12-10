namespace ApisConsulta.Application.PreOrdenes.Response;

/// <summary>
/// Opciones de envío que ERP-MX le ofrece al vendedor para un código postal: las
/// paqueterías con cobertura y las fleteras. Sirve para que el catálogo mande ids válidos.
/// </summary>
public class OpcionesEntregaResponse
{
    public string? PostalCode { get; set; }

    /// <summary>Sucursal consultada; null si no se mandó <c>branchCode</c>.</summary>
    public string? BranchCode { get; set; }

    /// <summary>
    /// Paqueterías activas con cobertura en <see cref="PostalCode"/>. Vacía si no se
    /// indicó código postal.
    /// </summary>
    public List<PaqueteriaOpcionResponse> Paqueterias { get; set; } = [];

    public List<FleteraOpcionResponse> Fleteras { get; set; } = [];

    /// <summary>
    /// Almacenes donde el cliente puede recoger un pedido de sucursal (<c>pickupWarehouseCode</c>):
    /// los que la cotización ofrece para surtir a la sucursal. Sin <c>branchCode</c>, los
    /// compartidos por varias sucursales.
    /// </summary>
    public List<CedisOpcionResponse> Cedis { get; set; } = [];
}

public class CedisOpcionResponse
{
    /// <summary>Código del almacén: el valor de <c>pickupWarehouseCode</c>.</summary>
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

public class PaqueteriaOpcionResponse
{
    /// <summary><c>delivery_services_config.Id</c>: el valor de <c>deliveryServiceId</c>.</summary>
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class FleteraOpcionResponse
{
    /// <summary>Código del producto de la fletera: el valor de <c>fleteraCode</c>.</summary>
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}
