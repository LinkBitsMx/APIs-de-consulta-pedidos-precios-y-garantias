using System.ComponentModel.DataAnnotations;

namespace ApisConsulta.Application.PreOrdenes.Requests;

public class CrearPreOrdenRequest
{
    [Required(ErrorMessage = "customerCode is required.")]
    [MaxLength(200)]
    public string CustomerCode { get; set; } = string.Empty;

    [MaxLength(200)]
    [EmailAddress(ErrorMessage = "email format is invalid.")]
    public string? Email { get; set; }

    [MaxLength(50)]
    public string? Phone { get; set; }

    public string? Notes { get; set; }

    [Required(ErrorMessage = "items is required.")]
    [MinLength(1, ErrorMessage = "At least one item is required.")]
    public List<CrearPreOrdenItemRequest> Items { get; set; } = [];

    /// <summary>
    /// Sucursal del pedido: <c>departments.code</c> (ej. <c>801010306</c> Sucursal Izazaga).
    /// Obligatoria cuando <see cref="DeliveryMethod"/> es RECOLECCION y cuando se manda
    /// <see cref="PickupWarehouseCode"/>. La pre-orden y la cotización son de esta sucursal.
    /// </summary>
    [MaxLength(20)]
    public string? BranchCode { get; set; }

    /// <summary>RECOLECCION, PAQUETERIA o FLETERA.</summary>
    [MaxLength(30)]
    public string? DeliveryMethod { get; set; }

    /// <summary>
    /// CEDIS donde recoge el cliente (<c>starnet_warehouses.code</c> de un almacén CEDIS,
    /// ej. <c>80105</c>). Solo con RECOLECCION y <see cref="BranchCode"/>: el pedido es de
    /// la sucursal, pero el cliente recoge en el CEDIS. Si no viene, recoge en la sucursal.
    /// Valores válidos en <c>GET /api/PreOrdenes/opciones-entrega</c> (<c>cedis[]</c>).
    /// </summary>
    [MaxLength(50)]
    public string? PickupWarehouseCode { get; set; }

    /// <summary>
    /// Vendedor del pedido (opcional): su código de vendedor en Kingdee, el mismo que
    /// tiene en ERP-MX (p. ej. SsalesCDMX-081_GW008002_6130535). Tiene que ser de un
    /// usuario activo; la cotización queda a su nombre.
    /// </summary>
    [MaxLength(100)]
    public string? SellerCode { get; set; }

    /// <summary>
    /// Servicio de paquetería (<c>delivery_services_config.Id</c>; 4 = Entrega a Domicilio).
    /// Obligatorio con PAQUETERIA y debe tener cobertura en el C.P. de la dirección.
    /// </summary>
    public int? DeliveryServiceId { get; set; }

    /// <summary>Código de la fletera (producto de la categoría de envíos). Obligatorio con FLETERA.</summary>
    [MaxLength(50)]
    public string? FleteraCode { get; set; }

    /// <summary>Obligatoria con PAQUETERIA o FLETERA.</summary>
    public CrearPreOrdenDireccionRequest? ShippingAddress { get; set; }

    /// <summary>
    /// Formas de pago con su monto y fecha. Si se envían, la suma debe cuadrar con el total.
    /// </summary>
    public List<CrearPreOrdenPagoRequest> Payments { get; set; } = [];

    /// <summary>Horario o turno indicado por el cliente (opcional).</summary>
    [MaxLength(100)]
    public string? PaymentSchedule { get; set; }

    /// <summary>Nota para la sucursal (opcional).</summary>
    [MaxLength(1000)]
    public string? BranchNote { get; set; }

    /// <summary>
    /// Número de pedido en la Tienda Online (opcional). Si se manda, un mismo pedido
    /// solo puede entrar una vez.
    /// </summary>
    [MaxLength(50)]
    public string? OrderNo { get; set; }

    /// <summary>Fecha del pedido en la Tienda Online (opcional).</summary>
    public DateTime? OrderDate { get; set; }

    /// <summary>Grupo de almacenes que eligió el cliente: CDMX, GDL o CDMX+GDL (opcional).</summary>
    [MaxLength(20)]
    public string? WarehouseGroup { get; set; }

    /// <summary>Almacenes físicos (código Kingdee) del grupo elegido (opcional).</summary>
    public List<CrearPreOrdenAlmacenRequest> Warehouses { get; set; } = [];

    /// <summary>
    /// Descuento total por cupones (suma de <c>coupons[].faceValue</c>). Ya viene restado
    /// de <see cref="Payments"/>: la suma de pagos cuadra con el total menos este monto.
    /// </summary>
    public decimal? CouponDiscount { get; set; }

    /// <summary>Cupones de la Tienda Online usados en el pedido (máx. 2).</summary>
    public List<CrearPreOrdenCuponRequest> Coupons { get; set; } = [];
}

public class CrearPreOrdenAlmacenRequest
{
    [MaxLength(20)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(200)]
    public string? Name { get; set; }
}

public class CrearPreOrdenCuponRequest
{
    /// <summary>Folio del cupón en la Tienda Online.</summary>
    [Required(ErrorMessage = "coupons.code is required.")]
    [MaxLength(100)]
    public string Code { get; set; } = string.Empty;

    [Range(0.01, double.MaxValue, ErrorMessage = "coupons.faceValue must be greater than zero.")]
    public decimal FaceValue { get; set; }

    public decimal? MinTotal { get; set; }

    public DateTime? ValidFrom { get; set; }

    public DateTime? ValidUntil { get; set; }

    /// <summary>Productos designados; 0 = cupón general.</summary>
    public int? ScopeCount { get; set; }

    public decimal? ScopeTotal { get; set; }
}

public class CrearPreOrdenItemRequest
{
    [Required(ErrorMessage = "productCode is required.")]
    [MaxLength(50)]
    public string ProductCode { get; set; } = string.Empty;

    [Range(1, int.MaxValue, ErrorMessage = "quantity must be greater than zero.")]
    public int Quantity { get; set; }

    [Range(0, double.MaxValue, ErrorMessage = "unitPrice cannot be negative.")]
    public decimal UnitPrice { get; set; }

    /// <summary>Almacenes (código Kingdee) desde donde puede surtirse este producto (opcional).</summary>
    public List<string> WarehouseCodes { get; set; } = [];
}

/// <summary>Dirección de entrega; los campos siguen a <c>ctedomicilios</c> de ERP-MX.</summary>
public class CrearPreOrdenDireccionRequest
{
    [Required(ErrorMessage = "shippingAddress.recipient is required.")]
    [MaxLength(250)]
    public string Recipient { get; set; } = string.Empty;

    [MaxLength(200)]
    public string? Phone { get; set; }

    [MaxLength(10)]
    public string? PostalCode { get; set; }

    /// <summary>Calle y número.</summary>
    [MaxLength(500)]
    public string? Street { get; set; }

    /// <summary>Colonia.</summary>
    [MaxLength(250)]
    public string? Neighborhood { get; set; }

    [MaxLength(250)]
    public string? City { get; set; }

    [MaxLength(250)]
    public string? State { get; set; }

    [MaxLength(1000)]
    public string? References { get; set; }

    /// <summary>Razón social; solo aplica a envíos por fletera.</summary>
    [MaxLength(250)]
    public string? BusinessName { get; set; }

    /// <summary>RFC; solo aplica a envíos por fletera.</summary>
    [MaxLength(20)]
    public string? TaxId { get; set; }
}

public class CrearPreOrdenPagoRequest
{
    /// <summary>EFECTIVO, TARJETA_CREDITO, TARJETA_DEBITO, TRANSFERENCIA o DEPOSITO.</summary>
    [Required(ErrorMessage = "payments.method is required.")]
    [MaxLength(30)]
    public string Method { get; set; } = string.Empty;

    [Range(0.01, double.MaxValue, ErrorMessage = "payments.amount must be greater than zero.")]
    public decimal Amount { get; set; }

    /// <summary>Fecha en que el cliente realizará el pago.</summary>
    public DateTime? PaymentDate { get; set; }
}
