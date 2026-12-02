namespace ApisConsulta.Application.PreOrdenes.Models;

/// <summary>Sucursal resuelta desde <c>departments</c> por su código.</summary>
public class SucursalInfo
{
    /// <summary><c>departments.id</c>: el mismo que va en <c>quotation.DepartamentoId</c>.</summary>
    public int DepartmentId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

/// <summary>Datos ya validados por el handler que se guardan junto con la pre-orden.</summary>
public class PreOrdenDatosResueltos
{
    public int? DepartmentId { get; set; }
    public string? BranchCode { get; set; }
    public string? DeliveryMethod { get; set; }

    /// <summary><c>delivery_services_config.Id</c> (solo PAQUETERIA).</summary>
    public int? DeliveryServiceId { get; set; }

    /// <summary>Código de la fletera (solo FLETERA).</summary>
    public string? FleteraCode { get; set; }

    public List<PreOrdenPagoResuelto> Payments { get; set; } = [];

    /// <summary>Descuento por cupones; null si la pre-orden no trae cupones.</summary>
    public decimal? CouponDiscount { get; set; }

    /// <summary>CDMX, GDL o CDMX+GDL (normalizado).</summary>
    public string? WarehouseGroup { get; set; }

    /// <summary>CEDIS donde recoge el cliente (solo RECOLECCION); null = en la sucursal.</summary>
    public string? PickupWarehouseCode { get; set; }

    /// <summary><c>catUsers.idUsuario</c> del vendedor (sellerCode); null = sin vendedor.</summary>
    public int? SellerId { get; set; }
}

/// <summary>Usuario de ERP-MX encontrado por su código de vendedor de Kingdee.</summary>
public class VendedorInfo
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

public class PreOrdenPagoResuelto
{
    public string Method { get; set; } = string.Empty;

    /// <summary><c>sat_FormaPago.ID</c>.</summary>
    public int PaymentFormId { get; set; }

    public decimal Amount { get; set; }
    public DateTime? PaymentDate { get; set; }
}
