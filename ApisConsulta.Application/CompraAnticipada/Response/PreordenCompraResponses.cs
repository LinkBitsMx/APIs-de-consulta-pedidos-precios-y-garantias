namespace ApisConsulta.Application.CompraAnticipada.Response;

/// <summary>Pre-orden de Compra Anticipada (<c>PreorderPurchases</c>) con sus renglones.</summary>
public class PreordenCompraResponse
{
    public long OrderId { get; set; }
    public string Folio { get; set; } = string.Empty;

    /// <summary>Número de pedido de la Tienda Online con el que se creó; null si no vino.</summary>
    public string? OrderNo { get; set; }

    /// <summary>Borrador, Creada, Asignada, Modificada, Surtida, Agotado, Validada o Cancelada.</summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>TIENDA (se surte en la sucursal) o CEDIS (se surte y recoge en el CEDIS).</summary>
    public string FulfillmentType { get; set; } = string.Empty;

    public string BranchId { get; set; } = string.Empty;
    public string? BranchName { get; set; }

    /// <summary>Almacén que surte (<c>starnet_warehouses</c>).</summary>
    public int? WarehouseId { get; set; }
    public string? WarehouseCode { get; set; }
    public string? WarehouseName { get; set; }

    public string? TerminalCode { get; set; }
    public string? CustomerId { get; set; }
    public string? CustomerCode { get; set; }
    public string? CustomerName { get; set; }
    public string? Notes { get; set; }
    public decimal? TotalAmount { get; set; }

    public int? SellerId { get; set; }
    public string? SellerName { get; set; }
    public int? CreatedBy { get; set; }
    public string? CreatedByName { get; set; }
    public string? AssignedToName { get; set; }

    /// <summary>Resultado del envío a K3 al validar: created, audited o error.</summary>
    public string? K3Status { get; set; }
    public string? K3OrderNumber { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    /// <summary>Suma de los cupones; null si no trae.</summary>
    public decimal? CouponDiscount { get; set; }

    /// <summary>Lo que paga el cliente: <c>totalAmount - couponDiscount</c>.</summary>
    public decimal? AmountToPay { get; set; }

    public List<PreordenCompraItemResponse> Items { get; set; } = [];
    public List<PreordenCompraCuponResponse> Coupons { get; set; } = [];
    public PreordenCompraDireccionResponse? ShippingAddress { get; set; }
}

public class PreordenCompraCuponResponse
{
    public string Code { get; set; } = string.Empty;
    public decimal FaceValue { get; set; }
    public decimal? MinTotal { get; set; }
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidUntil { get; set; }
    public int? ScopeCount { get; set; }
    public decimal? ScopeTotal { get; set; }

    /// <summary>Folio del cupón en Kingdee (RT...); null mientras no se crea.</summary>
    public string? KingdeeCode { get; set; }

    /// <summary>PENDIENTE, CREADO, PUBLICADO, CONSUMIDO, DEVUELTO o CANCELADO.</summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>true si se canceló el cupón o la pre-orden; el folio se puede volver a usar.</summary>
    public bool Cancelled { get; set; }
}

public class PreordenCompraDireccionResponse
{
    public string Recipient { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? PostalCode { get; set; }
    public string? Street { get; set; }
    public string? Neighborhood { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? References { get; set; }
    public string? BusinessName { get; set; }
    public string? TaxId { get; set; }
}

public class PreordenCompraItemResponse
{
    public long EntryId { get; set; }
    public int? LineSeq { get; set; }
    public string? MaterialNumber { get; set; }
    public string? MaterialName { get; set; }
    public decimal Qty { get; set; }
    public decimal? Price { get; set; }
    public decimal? Amount { get; set; }
    public decimal QtyPicked { get; set; }
    public bool IsItemComplete { get; set; }

    /// <summary>Almacén del que sale el renglón (si no trae uno propio, el de la orden).</summary>
    public int? WarehouseId { get; set; }
    public string? WarehouseCode { get; set; }
    public string? WarehouseName { get; set; }

    /// <summary>ok, diff o null (sin validar).</summary>
    public string? ValStatus { get; set; }
    public decimal? ValQty { get; set; }
}

/// <summary>Renglón del listado (sin items).</summary>
public class PreordenCompraListItemResponse
{
    public long OrderId { get; set; }
    public string Folio { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string FulfillmentType { get; set; } = string.Empty;
    public string BranchId { get; set; } = string.Empty;
    public string? BranchName { get; set; }
    public int? WarehouseId { get; set; }
    public string? WarehouseCode { get; set; }
    public string? WarehouseName { get; set; }
    public string? CustomerName { get; set; }
    public string? SellerName { get; set; }
    public decimal? TotalAmount { get; set; }
    public int Items { get; set; }
    public string? K3Status { get; set; }
    public string? K3OrderNumber { get; set; }
    public DateTime CreatedAt { get; set; }

    /// <summary>Número de pedido de la Tienda Online; null si no vino.</summary>
    public string? OrderNo { get; set; }
}

public class PagedPreordenesCompraResponse
{
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalRecords { get; set; }
    public int TotalPages { get; set; }
    public List<PreordenCompraListItemResponse> Preordenes { get; set; } = [];
}

/// <summary>Almacén CEDIS que puede surtir pre-órdenes.</summary>
public class CedisResponse
{
    public int WarehouseId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool SalesEnabled { get; set; }
}
