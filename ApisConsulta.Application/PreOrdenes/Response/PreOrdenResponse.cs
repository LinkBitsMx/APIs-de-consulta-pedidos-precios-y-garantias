namespace ApisConsulta.Application.PreOrdenes.Response;

public class PreOrdenResponse
{
    public int Id { get; set; }
    public string Folio { get; set; } = string.Empty;
    public string CustomerCode { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Notes { get; set; }
    public string Status { get; set; } = string.Empty;
    public bool IsApproved { get; set; }
    public decimal Total { get; set; }
    public DateTime CreatedAt { get; set; }

    /// <summary>Código de la sucursal (<c>departments.code</c>).</summary>
    public string? BranchCode { get; set; }
    public string? BranchName { get; set; }

    /// <summary>RECOLECCION, PAQUETERIA o FLETERA; null en pre-órdenes anteriores.</summary>
    public string? DeliveryMethod { get; set; }

    /// <summary>CEDIS donde recoge el cliente (solo RECOLECCION); null = en la sucursal.</summary>
    public string? PickupWarehouseCode { get; set; }
    public string? PickupWarehouseName { get; set; }

    /// <summary>Vendedor del pedido: código de Kingdee y nombre en ERP-MX; null si no se mandó.</summary>
    public string? SellerCode { get; set; }
    public string? SellerName { get; set; }

    /// <summary><c>delivery_services_config.Id</c> (solo PAQUETERIA).</summary>
    public int? DeliveryServiceId { get; set; }
    public string? DeliveryServiceName { get; set; }

    /// <summary>Código de la fletera (solo FLETERA).</summary>
    public string? FleteraCode { get; set; }

    public ShippingAddressResponse? ShippingAddress { get; set; }

    public List<PreOrdenPagoResponse> Payments { get; set; } = [];
    public string? PaymentSchedule { get; set; }
    public string? BranchNote { get; set; }

    /// <summary>Número de pedido de la Tienda Online.</summary>
    public string? OrderNo { get; set; }
    public DateTime? OrderDate { get; set; }

    /// <summary>Grupo de almacenes que eligió el cliente: CDMX, GDL o CDMX+GDL.</summary>
    public string? WarehouseGroup { get; set; }

    /// <summary>Códigos Kingdee de los almacenes del grupo.</summary>
    public List<string> WarehouseCodes { get; set; } = [];

    public decimal? CouponDiscount { get; set; }
    public List<PreOrdenCuponResponse> Coupons { get; set; } = [];

    public List<PreOrdenItemResponse> Items { get; set; } = [];
}

public class PreOrdenCuponResponse
{
    /// <summary>Folio del cupón en la Tienda Online.</summary>
    public string Code { get; set; } = string.Empty;
    public decimal FaceValue { get; set; }
    public decimal? MinTotal { get; set; }
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidUntil { get; set; }
    public int? ScopeCount { get; set; }
    public decimal? ScopeTotal { get; set; }

    /// <summary>Folio del cupón en Kingdee; null mientras no se crea.</summary>
    public string? KingdeeCode { get; set; }

    /// <summary>True cuando ya se aplicó como pago en la cotización.</summary>
    public bool Applied { get; set; }

    /// <summary>True cuando se canceló (pre-orden o cotización cancelada); el código se puede volver a usar.</summary>
    public bool Cancelled { get; set; }
}

/// <summary>Dirección de entrega de la pre-orden (mismos campos que <c>ctedomicilios</c>).</summary>
public class ShippingAddressResponse
{
    public string Recipient { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? PostalCode { get; set; }
    public string? Street { get; set; }
    public string? Neighborhood { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? References { get; set; }

    /// <summary>Razón social (envíos por fletera).</summary>
    public string? BusinessName { get; set; }

    /// <summary>RFC (envíos por fletera).</summary>
    public string? TaxId { get; set; }
}

public class PreOrdenPagoResponse
{
    /// <summary>EFECTIVO, TARJETA_CREDITO, TARJETA_DEBITO, TRANSFERENCIA o DEPOSITO.</summary>
    public string Method { get; set; } = string.Empty;

    /// <summary><c>sat_FormaPago.ID</c>.</summary>
    public int PaymentFormId { get; set; }

    public decimal Amount { get; set; }
    public DateTime? PaymentDate { get; set; }
}

public class PreOrdenItemResponse
{
    public int Id { get; set; }
    public string ProductCode { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Amount { get; set; }

    /// <summary>Almacenes (código Kingdee) desde donde puede surtirse; vacío = cualquiera.</summary>
    public List<string> WarehouseCodes { get; set; } = [];

    /// <summary>Stock total entregable sumando todos los almacenes de venta.</summary>
    public int StockDisponible { get; set; }

    /// <summary>Cantidad de la solicitud que sí se puede cubrir con el stock disponible.</summary>
    public int CantidadCubierta { get; set; }

    /// <summary>Cantidad que no alcanza a cubrirse (agotado/faltante).</summary>
    public int CantidadAgotada { get; set; }

    /// <summary>
    /// Estado del surtido:
    /// CUBIERTA (un solo almacén cubre todo), DISTRIBUIR (hay stock suficiente
    /// pero repartido en varios almacenes), AGOTADO_PARCIAL (falta stock) o
    /// SIN_STOCK (ningún almacén tiene existencia).
    /// </summary>
    public string EstadoSurtido { get; set; } = string.Empty;

    /// <summary>Desglose de existencias por almacén (solo almacenes con stock).</summary>
    public List<StockAlmacenResponse> Almacenes { get; set; } = [];
}

/// <summary>Existencia de un producto en un almacén de venta.</summary>
public class StockAlmacenResponse
{
    public int AlmacenId { get; set; }
    public string Almacen { get; set; } = string.Empty;
    /// <summary>Piezas entregables en este almacén.</summary>
    public int StockDisponible { get; set; }
    /// <summary>Piezas sugeridas a surtir desde este almacén (reparto greedy).</summary>
    public int CantidadSurtir { get; set; }
}

/// <summary>Vista resumida para el listado que consulta el vendedor.</summary>
public class PreOrdenResumenResponse
{
    public int Id { get; set; }
    public string Folio { get; set; } = string.Empty;
    /// <summary>Número de pedido del sistema externo, si lo mandó.</summary>
    public string? OrderNo { get; set; }
    public string CustomerCode { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public int TotalItems { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>Vista agregada para métricas de cada pre-orden.</summary>
public class PreOrdenMetricasResponse
{
    public int Id { get; set; }
    public string Folio { get; set; } = string.Empty;
    public string CustomerCode { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public bool IsApproved { get; set; }
    public int RequestedItemsCount { get; set; }
    public int RequestedQuantity { get; set; }
    public decimal RequestedAmount { get; set; }
    public int ConfirmedQuantity { get; set; }
    public decimal ConfirmedAmount { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<PreOrdenMetricItemResponse> Items { get; set; } = [];
}

public class PreOrdenMetricItemResponse
{
    public int Id { get; set; }
    public string ProductCode { get; set; } = string.Empty;
    public int RequestedQuantity { get; set; }
    public decimal RequestedAmount { get; set; }
    public int ConfirmedQuantity { get; set; }
    public decimal ConfirmedAmount { get; set; }
}
