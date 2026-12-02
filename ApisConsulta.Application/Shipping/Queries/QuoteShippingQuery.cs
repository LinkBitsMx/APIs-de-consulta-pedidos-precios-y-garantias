using ApisConsulta.Application.Interfaces;
using ApisConsulta.Application.Shipping.Exceptions;
using ApisConsulta.Application.Shipping.Requests;
using ApisConsulta.Application.Shipping.Response;
using MediatR;

namespace ApisConsulta.Application.Shipping.Queries;

/// <summary>
/// Quote the shipping of a list of products with the ERP's rules (see
/// <see cref="ShippingRules"/>). Read only: nothing is saved.
/// </summary>
public class QuoteShippingQuery : IRequest<ShippingQuoteResponse>
{
    public const int MaxItems = 500;

    public ShippingQuoteRequest Request { get; set; } = new();
}

public class QuoteShippingQueryHandler : IRequestHandler<QuoteShippingQuery, ShippingQuoteResponse>
{
    private readonly IShippingRepository _shipping;
    private readonly IPreOrdenRepository _preOrdenes;

    public QuoteShippingQueryHandler(IShippingRepository shipping, IPreOrdenRepository preOrdenes)
    {
        _shipping = shipping;
        _preOrdenes = preOrdenes;
    }

    public async Task<ShippingQuoteResponse> Handle(QuoteShippingQuery query, CancellationToken cancellationToken)
    {
        var request = query.Request ?? throw new ShippingValidationException("Send the request body.");
        var items = (request.Items ?? [])
            .Select(i => new { Code = (i.Code ?? string.Empty).Trim(), i.Quantity, Warehouse = i.WarehouseId ?? 0 })
            .ToList();

        if (items.Count == 0)
            throw new ShippingValidationException("Send at least one item.");
        if (items.Count > QuoteShippingQuery.MaxItems)
            throw new ShippingValidationException($"At most {QuoteShippingQuery.MaxItems} items per request.");
        if (items.Any(i => i.Code.Length == 0 || i.Quantity <= 0))
            throw new ShippingValidationException("Every item needs a product code and a quantity greater than 0.");

        var freightCode = string.IsNullOrWhiteSpace(request.FreightCarrierCode) ? null : request.FreightCarrierCode.Trim();
        var modes = (request.CarrierId.HasValue ? 1 : 0) + (freightCode != null ? 1 : 0) + (request.Pickup ? 1 : 0);
        if (modes != 1)
            throw new ShippingValidationException("Send exactly one of 'carrierId', 'freightCarrierCode' or 'pickup': true.");

        if (request.ProductsTotal is < 0)
            throw new ShippingValidationException("'productsTotal' cannot be negative.");

        var postalCode = string.IsNullOrWhiteSpace(request.PostalCode) ? null : request.PostalCode.Trim();
        var response = new ShippingQuoteResponse
        {
            PostalCode = postalCode,
            ProductsTotal = request.ProductsTotal
        };

        // Weight and volume per warehouse, like the ERP: SUM(quantity) * (box weight /
        // pieces per box) over the products of each warehouse.
        var branchId = await ShippingQuoteHelper.ResolveBranchAsync(_shipping, request.DepartmentCode);
        var codes = items.Select(i => i.Code).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var products = (await _shipping.GetProductsAsync(codes, branchId))
            .ToDictionary(p => p.Code, StringComparer.OrdinalIgnoreCase);

        response.ProductsNotFound = codes.Where(c => !products.ContainsKey(c)).ToList();
        response.ProductsWithoutWeight = products.Values
            .Where(p => !p.HasWeight && !p.HasVolume)
            .Select(p => p.Code)
            .ToList();

        var warehouses = items
            .Where(i => products.ContainsKey(i.Code))
            .GroupBy(i => i.Warehouse)
            .OrderBy(g => g.Key)
            .Select(g => new WarehouseShippingResponse
            {
                WarehouseId = g.Key,
                WeightKg = g.Sum(i => i.Quantity * products[i.Code].UnitWeightKg),
                VolumeM3 = g.Sum(i => i.Quantity * products[i.Code].UnitVolumeM3)
            })
            .ToList();

        if (warehouses.Count == 0)
            throw new ShippingValidationException("None of the product codes exist in the catalog.");

        if (request.CarrierId.HasValue)
            await QuoteCarrierAsync(request, response, warehouses);
        else if (freightCode != null)
            await QuoteFreightAsync(request, freightCode, response, warehouses);
        else
        {
            response.Mode = "PICKUP";
            response.Notes.Add("Pickup at the branch: no shipping cost.");
        }

        foreach (var w in warehouses)
        {
            w.WeightKg = Math.Round(w.WeightKg, 3);
            w.VolumeM3 = Math.Round(w.VolumeM3, 6);
            w.Cost = Money(w.Cost);
        }

        response.Warehouses = warehouses;
        response.ShippingCost = Money(warehouses.Sum(w => w.Cost));
        response.Total = Money(response.ShippingCost + response.Insurance);

        if (response.ProductsWithoutWeight.Count > 0)
            response.Notes.Add("Some products have no weight or volume captured; they add 0 to the boxes.");
        if (response.ProductsNotFound.Count > 0)
            response.Notes.Add("Some product codes do not exist and were left out.");

        return response;
    }

    private async Task QuoteCarrierAsync(ShippingQuoteRequest request, ShippingQuoteResponse response,
        List<WarehouseShippingResponse> warehouses)
    {
        if (response.PostalCode == null || response.PostalCode.Length != 5 || !response.PostalCode.All(char.IsDigit))
            throw new ShippingValidationException("A carrier needs the destination 'postalCode' (5 digits).");

        var carrier = await _shipping.GetCarrierAsync(request.CarrierId!.Value, response.PostalCode)
            ?? throw new ShippingValidationException($"Carrier {request.CarrierId} does not exist.");
        if (!carrier.Active)
            throw new ShippingValidationException($"Carrier {carrier.Name} is not active.");

        response.Mode = "CARRIER";
        response.Carrier = carrier;
        response.Covered = carrier.Covered;
        if (carrier.Covered == false)
            response.Notes.Add($"{carrier.Name} does not deliver to postal code {response.PostalCode}; the ERP would not offer it.");

        var isLocal = string.Equals(carrier.ProductCode, ShippingRules.LocalDeliveryCode, StringComparison.OrdinalIgnoreCase);
        if (isLocal && request.ProductsTotal == null)
            throw new ShippingValidationException("Local delivery depends on the value of the products: send 'productsTotal'.");

        foreach (var w in warehouses)
        {
            w.Boxes = ShippingRules.Boxes(w.WeightKg, w.VolumeM3, carrier.BoxMaxWeightKg, carrier.BoxMaxVolumeM3);
            w.PricePerBox = carrier.PricePerBox;
            w.Cost = isLocal
                ? (request.ProductsTotal >= ShippingRules.FreeShippingThreshold
                    ? 0
                    : ShippingRules.MinimumShippingCost / warehouses.Count)
                : w.Boxes * carrier.PricePerBox;
        }

        response.Notes.Add(isLocal
            ? $"Local delivery: free from {ShippingRules.FreeShippingThreshold:0.00} in products, otherwise {ShippingRules.MinimumShippingCost:0.00} split among the warehouses."
            : "Boxes per warehouse: the larger of weight / box weight and volume / box volume, +1 when the remainder is 30% or more, minimum 1; cost = boxes x price per box.");

        if (carrier.Name.Contains("FEDEX", StringComparison.OrdinalIgnoreCase))
            response.Notes.Add("FedEx: when its rate service is on, the ERP charges FedEx's live rate instead of the boxes; this quote uses the boxes.");

        // Insurance: carriers only, and never on local delivery (the ERP sets is_assured = 0
        // for it). The ERP adds it by default; some carriers always carry it.
        var insurance = !isLocal && (carrier.MandatoryInsurance || request.IncludeInsurance);
        if (isLocal)
            response.Notes.Add("Local delivery does not carry insurance.");
        if (insurance)
        {
            if (request.ProductsTotal == null)
                response.Notes.Add("Insurance not calculated: send 'productsTotal' (it is 1% of the products).");
            else
                response.Insurance = Money(request.ProductsTotal.Value * ShippingRules.InsuranceRate);
        }
        if (carrier.MandatoryInsurance)
            response.Notes.Add($"{carrier.Name} always carries insurance.");
    }

    private async Task QuoteFreightAsync(ShippingQuoteRequest request, string freightCode,
        ShippingQuoteResponse response, List<WarehouseShippingResponse> warehouses)
    {
        var freight = (await _preOrdenes.GetFleterasAsync())
            .FirstOrDefault(f => string.Equals(f.Code, freightCode, StringComparison.OrdinalIgnoreCase))
            ?? throw new ShippingValidationException($"Freight carrier {freightCode} does not exist.");
        if (request.ProductsTotal == null)
            throw new ShippingValidationException("A freight carrier depends on the value of the products: send 'productsTotal'.");

        response.Mode = "FREIGHT";
        response.FreightCarrier = new FreightCarrierResponse { Code = freight.Code, Name = freight.Name };

        // One flat amount for the whole sale, split among the warehouses like the ticket does.
        var cost = request.ProductsTotal < ShippingRules.FreeShippingThreshold ? ShippingRules.MinimumShippingCost : 0;
        foreach (var w in warehouses)
            w.Cost = cost / warehouses.Count;

        response.Notes.Add($"Freight carrier: {ShippingRules.MinimumShippingCost:0.00} when the products add up to less than {ShippingRules.FreeShippingThreshold:0.00}, otherwise free.");
    }

    private static decimal Money(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}

internal static class ShippingQuoteHelper
{
    /// <summary>Branch of a department code, or <c>null</c> when none was sent. Unknown codes are a 400.</summary>
    public static async Task<int?> ResolveBranchAsync(IShippingRepository repository, string? departmentCode)
    {
        if (string.IsNullOrWhiteSpace(departmentCode))
            return null;

        return await repository.GetBranchIdByDepartmentCodeAsync(departmentCode.Trim())
            ?? throw new ShippingValidationException($"Department {departmentCode.Trim()} does not exist.");
    }
}
