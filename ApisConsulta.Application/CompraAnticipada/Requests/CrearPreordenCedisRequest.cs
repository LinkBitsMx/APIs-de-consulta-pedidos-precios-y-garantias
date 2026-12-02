using System.ComponentModel.DataAnnotations;
using ApisConsulta.Application.PreOrdenes.Requests;

namespace ApisConsulta.Application.CompraAnticipada.Requests;

/// <summary>
/// Pre-orden de Compra Anticipada (<c>PreorderPurchases</c>) que vende una sucursal pero
/// se surte en un CEDIS: el cliente la recoge en el CEDIS, así que el CEDIS la asigna,
/// la surte y la valida, y en K3 el inventario sale de su almacén.
/// </summary>
public class CrearPreordenCedisRequest
{
    /// <summary>Sucursal que vende: <c>departments.code</c> (ej. <c>801010306</c>).</summary>
    [Required(ErrorMessage = "branchCode is required.")]
    [MaxLength(20)]
    public string BranchCode { get; set; } = string.Empty;

    /// <summary>
    /// CEDIS que surte: <c>starnet_warehouses.code</c> de un almacén con categoría CEDIS
    /// (ej. <c>80105</c> Cedis Vallejo). Ver <c>GET /api/compra-anticipada/cedis</c>.
    /// </summary>
    [Required(ErrorMessage = "cedisCode is required.")]
    [MaxLength(50)]
    public string CedisCode { get; set; } = string.Empty;

    /// <summary>Vendedor al que se atribuye la venta (<c>catUsers.idUsuario</c>).</summary>
    [Range(1, int.MaxValue, ErrorMessage = "sellerId is required.")]
    public int SellerId { get; set; }

    /// <summary>
    /// Quien captura (<c>catUsers.idUsuario</c>). Si no se manda, es el vendedor.
    /// </summary>
    public int? CreatedBy { get; set; }

    /// <summary>
    /// Terminal POS de la sucursal (<c>PosTerminals.PosCode</c>); K3 la usa como FPOS para
    /// que el POS pueda jalar la pre-orden.
    /// </summary>
    [Required(ErrorMessage = "terminalCode is required.")]
    [MaxLength(50)]
    public string TerminalCode { get; set; } = string.Empty;

    /// <summary>Cliente (<c>customers.customer_code</c>). Define la lista de precios.</summary>
    [MaxLength(100)]
    public string? CustomerCode { get; set; }

    [MaxLength(400)]
    public string? Notes { get; set; }

    /// <summary>
    /// <c>Creada</c> (default) la manda directo al tablero de asignación del CEDIS;
    /// <c>Borrador</c> la guarda sin mandarla a surtir.
    /// </summary>
    [MaxLength(20)]
    public string? Status { get; set; }

    [Required(ErrorMessage = "items is required.")]
    [MinLength(1, ErrorMessage = "At least one item is required.")]
    public List<CrearPreordenCedisItemRequest> Items { get; set; } = [];

    /// <summary>
    /// Número de pedido en la Tienda Online (opcional). Si se manda, un mismo pedido solo
    /// puede entrar una vez; los avisos de estatus a la tienda salen solo para las
    /// pre-órdenes que lo traen.
    /// </summary>
    [MaxLength(50)]
    public string? OrderNo { get; set; }

    /// <summary>
    /// Fecha del pedido en el sistema de origen (opcional). La vigencia de los cupones se
    /// revisa contra ella; si no viene, contra el día en que llega.
    /// </summary>
    public DateTime? OrderDate { get; set; }

    /// <summary>
    /// Descuento total por cupones (suma de <c>coupons[].faceValue</c>). El cliente paga el
    /// total de los items menos este monto.
    /// </summary>
    public decimal? CouponDiscount { get; set; }

    /// <summary>
    /// Cupones del pedido (máx. 2: uno general y uno de productos designados). Mismas reglas
    /// que REGIONES. La orden nace en Bamboo y el POS no puede aplicar el cupón, así que
    /// Bamboo lo genera, publica y recupera en Kingdee.
    /// </summary>
    public List<CrearPreOrdenCuponRequest> Coupons { get; set; } = [];

    /// <summary>Dirección de entrega del cliente (opcional). Mismos campos que REGIONES.</summary>
    public CrearPreOrdenDireccionRequest? ShippingAddress { get; set; }
}

public class CrearPreordenCedisItemRequest
{
    /// <summary>Código del material (<c>starnet_products.code</c>).</summary>
    [Required(ErrorMessage = "items[].materialNumber is required.")]
    [MaxLength(100)]
    public string MaterialNumber { get; set; } = string.Empty;

    /// <summary>
    /// Cantidad en piezas. El precio no se recibe: se calcula con la misma regla del ERP
    /// (<c>fn_PreorderPrecioCliente</c>: lista del cliente, promoción vigente y caja).
    /// </summary>
    [Range(0.001, 999999, ErrorMessage = "items[].qty must be greater than 0.")]
    public decimal Qty { get; set; }

    /// <summary>
    /// Almacén del que sale este SKU (<c>starnet_warehouses.code</c>, ej. <c>80105</c>).
    /// Opcional: si no viene, sale del CEDIS de la orden (<c>cedisCode</c>). En K3 el
    /// renglón va con el almacén y la organización de este almacén. El mismo SKU puede venir
    /// en varios renglones si cada uno sale de un almacén distinto.
    /// </summary>
    [MaxLength(50)]
    public string? WarehouseCode { get; set; }
}
