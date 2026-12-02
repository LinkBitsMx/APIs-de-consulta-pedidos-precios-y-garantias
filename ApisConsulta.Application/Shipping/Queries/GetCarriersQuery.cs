using ApisConsulta.Application.Interfaces;
using ApisConsulta.Application.Shipping.Response;
using MediatR;

namespace ApisConsulta.Application.Shipping.Queries;

/// <summary>Carriers with their box capacity and price, freight carriers and the pricing rules.</summary>
public class GetCarriersQuery : IRequest<CarriersResponse>
{
    public string? PostalCode { get; set; }
    public bool OnlyActive { get; set; } = true;
}

public class GetCarriersQueryHandler : IRequestHandler<GetCarriersQuery, CarriersResponse>
{
    private readonly IShippingRepository _shipping;
    private readonly IPreOrdenRepository _preOrdenes;

    public GetCarriersQueryHandler(IShippingRepository shipping, IPreOrdenRepository preOrdenes)
    {
        _shipping = shipping;
        _preOrdenes = preOrdenes;
    }

    public async Task<CarriersResponse> Handle(GetCarriersQuery request, CancellationToken cancellationToken)
    {
        var postalCode = string.IsNullOrWhiteSpace(request.PostalCode) ? null : request.PostalCode.Trim();

        // Freight carriers: the same list the ERP offers in the quotation (and the
        // pre-orders API), so there is only one place that decides what a fletera is.
        var freight = await _preOrdenes.GetFleterasAsync();

        return new CarriersResponse
        {
            PostalCode = postalCode,
            Carriers = (await _shipping.GetCarriersAsync(postalCode, request.OnlyActive)).ToList(),
            FreightCarriers = freight
                .Select(f => new FreightCarrierResponse { Code = f.Code, Name = f.Name })
                .ToList(),
            Rules = new ShippingRulesResponse
            {
                FreeShippingThreshold = ShippingRules.FreeShippingThreshold,
                MinimumShippingCost = ShippingRules.MinimumShippingCost,
                InsuranceRate = ShippingRules.InsuranceRate,
                BoxRoundUpFraction = ShippingRules.BoxRoundUpFraction,
                LocalDeliveryCode = ShippingRules.LocalDeliveryCode
            }
        };
    }
}
