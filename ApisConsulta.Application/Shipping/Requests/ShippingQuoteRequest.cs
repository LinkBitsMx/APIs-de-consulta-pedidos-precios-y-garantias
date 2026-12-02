namespace ApisConsulta.Application.Shipping.Requests;

/// <summary>
/// What to ship and how. Exactly one of <see cref="CarrierId"/>,
/// <see cref="FreightCarrierCode"/> or <see cref="Pickup"/> must be sent.
/// </summary>
public class ShippingQuoteRequest
{
    /// <summary>Carrier (paqueteria): <c>id</c> from <c>GET /api/shipping/carriers</c>.</summary>
    public int? CarrierId { get; set; }

    /// <summary>Freight carrier (fletera): <c>code</c> from <c>GET /api/shipping/carriers</c>.</summary>
    public string? FreightCarrierCode { get; set; }

    /// <summary>The customer picks the order up at the branch: no shipping cost.</summary>
    public bool Pickup { get; set; }

    /// <summary>Destination postal code (5 digits). Required for a carrier.</summary>
    public string? PostalCode { get; set; }

    /// <summary>
    /// Department of the sale, as in Kingdee (<c>departments.code</c>, e.g.
    /// <c>801010302</c>). It decides which branch's product data is used. Optional.
    /// </summary>
    public string? DepartmentCode { get; set; }

    /// <summary>
    /// Value of the products (sum of quantity × price). Needed for local delivery, freight
    /// carriers and insurance, which depend on it.
    /// </summary>
    public decimal? ProductsTotal { get; set; }

    /// <summary>
    /// Add insurance (1% of the products). Carriers only; the ERP adds it by default and
    /// SENDEX, PAQUETEEXPRESS and ENVIA always carry it.
    /// </summary>
    public bool IncludeInsurance { get; set; } = true;

    public List<ShippingQuoteItem> Items { get; set; } = [];
}

public class ShippingQuoteItem
{
    /// <summary>Product code (<c>starnet_products.code</c>), with its leading zeros.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Pieces.</summary>
    public decimal Quantity { get; set; }

    /// <summary>
    /// Warehouse it ships from. Boxes are counted per warehouse, so products from
    /// different warehouses never share a box. Optional: without it everything is one
    /// shipment.
    /// </summary>
    public int? WarehouseId { get; set; }
}
