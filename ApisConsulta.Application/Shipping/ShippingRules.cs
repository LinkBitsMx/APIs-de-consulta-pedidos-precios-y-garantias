namespace ApisConsulta.Application.Shipping;

/// <summary>
/// How BambooERP prices the shipping of a sale. Same rules as the stored procedures
/// that save the quotation and build the sales ticket (<c>spUpdateSales</c> and
/// <c>spPriceDelivery</c>), so a quote from this API matches what the ERP charges.
///
/// <list type="bullet">
///   <item>Carrier (paqueteria): per warehouse, weight and volume of its products against
///   the carrier's box capacity; boxes = the larger of the two ratios, +1 when the
///   remainder is 30% or more, minimum 1; cost = boxes × price per box.</item>
///   <item>Local delivery (<see cref="LocalDeliveryCode"/>): free from
///   <see cref="FreeShippingThreshold"/> in products; otherwise
///   <see cref="MinimumShippingCost"/> split among the warehouses.</item>
///   <item>Freight carrier (fletera): <see cref="MinimumShippingCost"/> when the products
///   add up to less than <see cref="FreeShippingThreshold"/>; otherwise free.</item>
///   <item>Insurance: <see cref="InsuranceRate"/> of the products, carriers only and
///   never on local delivery.</item>
/// </list>
/// </summary>
public static class ShippingRules
{
    /// <summary>Product code of the local delivery service ("Entrega a Domicilio").</summary>
    public const string LocalDeliveryCode = "LB00365";

    public const decimal FreeShippingThreshold = 15000m;
    public const decimal MinimumShippingCost = 500m;

    /// <summary>Insurance (product <c>LB00001</c>): 1% of the products.</summary>
    public const decimal InsuranceRate = 0.01m;

    /// <summary>A box is added when the last one is filled to this fraction or more.</summary>
    public const decimal BoxRoundUpFraction = 0.30m;

    /// <summary>Carriers that always carry insurance (ERP: <c>$paqsForzadas</c>).</summary>
    public static readonly IReadOnlyList<string> CarriersWithMandatoryInsurance =
        ["SENDEX", "PAQUETEEXPRESS", "ENVIA"];

    /// <summary>
    /// Boxes needed for a warehouse: the larger of weight / box weight and volume / box
    /// volume, rounded up when the remainder reaches <see cref="BoxRoundUpFraction"/>,
    /// and never less than one. A box capacity of 0 is taken as 1, like the ERP.
    /// </summary>
    public static int Boxes(decimal weightKg, decimal volumeM3, decimal boxMaxWeightKg, decimal boxMaxVolumeM3)
    {
        var maxWeight = boxMaxWeightKg == 0 ? 1 : boxMaxWeightKg;
        var maxVolume = boxMaxVolumeM3 == 0 ? 1 : boxMaxVolumeM3;

        var ratio = Math.Max(weightKg / maxWeight, volumeM3 / maxVolume);
        var whole = Math.Floor(ratio);
        var boxes = (int)whole + (ratio - whole >= BoxRoundUpFraction ? 1 : 0);

        return boxes > 0 ? boxes : 1;
    }

    public static bool HasMandatoryInsurance(string carrierName)
        => CarriersWithMandatoryInsurance.Contains(
            carrierName.Replace(" ", string.Empty).ToUpperInvariant());
}
