namespace ApisConsulta.Application.Shipping.Response;

/// <summary>Carriers (paqueterias) and freight carriers (fleteras) the ERP offers.</summary>
public class CarriersResponse
{
    /// <summary>Postal code the coverage was checked for, when one was sent.</summary>
    public string? PostalCode { get; set; }

    public List<CarrierResponse> Carriers { get; set; } = [];

    public List<FreightCarrierResponse> FreightCarriers { get; set; } = [];

    /// <summary>The fixed amounts of the pricing rules, so they do not have to be hard coded.</summary>
    public ShippingRulesResponse Rules { get; set; } = new();
}

public class CarrierResponse
{
    /// <summary><c>delivery_services_config.id</c>: the value of <c>carrierId</c>.</summary>
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>Product code of the service in the sale and in Kingdee.</summary>
    public string ProductCode { get; set; } = string.Empty;

    /// <summary>Weight one box takes, in kg.</summary>
    public decimal BoxMaxWeightKg { get; set; }

    /// <summary>Volume one box takes, in m³.</summary>
    public decimal BoxMaxVolumeM3 { get; set; }

    public decimal PricePerBox { get; set; }

    public bool Active { get; set; }

    /// <summary>Always carries insurance (SENDEX, PAQUETEEXPRESS, ENVIA).</summary>
    public bool MandatoryInsurance { get; set; }

    /// <summary>
    /// Delivers to <see cref="CarriersResponse.PostalCode"/>. <c>null</c> when no postal
    /// code was sent.
    /// </summary>
    public bool? Covered { get; set; }
}

public class FreightCarrierResponse
{
    /// <summary>Product code of the freight carrier: the value of <c>freightCarrierCode</c>.</summary>
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
}

public class ShippingRulesResponse
{
    public decimal FreeShippingThreshold { get; set; }
    public decimal MinimumShippingCost { get; set; }
    public decimal InsuranceRate { get; set; }
    public decimal BoxRoundUpFraction { get; set; }
    public string LocalDeliveryCode { get; set; } = string.Empty;
}

/// <summary>
/// Weight and volume of a product, as the ERP uses them for shipping. The catalog stores
/// them per box; the per-piece values divide by the pieces per box.
/// </summary>
public class ShippingProductResponse
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    /// <summary>Branch whose product data was used (<c>starnet_products.branch_id</c>).</summary>
    public int BranchId { get; set; }

    /// <summary>Pieces per box (<c>starnet_products.alias_name</c>; 1 when it is not a number).</summary>
    public decimal PiecesPerBox { get; set; }

    /// <summary>Weight of a full box, in kg (<c>starnet_products.weight</c>).</summary>
    public decimal BoxWeightKg { get; set; }

    /// <summary>Volume of a full box, in m³ (<c>starnet_products.volume</c>).</summary>
    public decimal BoxVolumeM3 { get; set; }

    public decimal UnitWeightKg { get; set; }
    public decimal UnitVolumeM3 { get; set; }

    /// <summary>
    /// <c>false</c> when weight or volume is not captured: that product adds 0 and the
    /// shipping comes out lower than it should.
    /// </summary>
    public bool HasWeight { get; set; }
    public bool HasVolume { get; set; }
}

public class ShippingProductsResponse
{
    public List<ShippingProductResponse> Products { get; set; } = [];

    /// <summary>Codes that do not exist in the catalog.</summary>
    public List<string> NotFound { get; set; } = [];
}

/// <summary>What the shipping would cost, broken down per warehouse.</summary>
public class ShippingQuoteResponse
{
    /// <summary><c>CARRIER</c>, <c>FREIGHT</c> or <c>PICKUP</c>.</summary>
    public string Mode { get; set; } = string.Empty;

    public CarrierResponse? Carrier { get; set; }
    public FreightCarrierResponse? FreightCarrier { get; set; }

    public string? PostalCode { get; set; }

    /// <summary>The carrier delivers to the postal code. <c>null</c> for freight carriers and pickup.</summary>
    public bool? Covered { get; set; }

    public decimal? ProductsTotal { get; set; }

    public decimal ShippingCost { get; set; }

    /// <summary>Insurance (1% of the products). 0 when it does not apply.</summary>
    public decimal Insurance { get; set; }

    /// <summary>Shipping plus insurance.</summary>
    public decimal Total { get; set; }

    public List<WarehouseShippingResponse> Warehouses { get; set; } = [];

    /// <summary>Products without weight or volume captured: they add 0 to the boxes.</summary>
    public List<string> ProductsWithoutWeight { get; set; } = [];

    /// <summary>Product codes that do not exist in the catalog: left out of the quote.</summary>
    public List<string> ProductsNotFound { get; set; } = [];

    /// <summary>Which rule was applied and anything worth knowing about the result.</summary>
    public List<string> Notes { get; set; } = [];
}

public class WarehouseShippingResponse
{
    /// <summary>Warehouse id sent in the items; 0 when none was sent.</summary>
    public int WarehouseId { get; set; }

    public decimal WeightKg { get; set; }
    public decimal VolumeM3 { get; set; }

    /// <summary>Boxes for this warehouse. 0 for freight carriers and pickup.</summary>
    public int Boxes { get; set; }

    public decimal PricePerBox { get; set; }
    public decimal Cost { get; set; }
}
