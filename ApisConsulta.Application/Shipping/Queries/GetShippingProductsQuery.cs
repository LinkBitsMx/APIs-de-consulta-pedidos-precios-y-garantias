using ApisConsulta.Application.Interfaces;
using ApisConsulta.Application.Shipping.Exceptions;
using ApisConsulta.Application.Shipping.Response;
using MediatR;

namespace ApisConsulta.Application.Shipping.Queries;

/// <summary>Weight and volume of up to <see cref="MaxCodes"/> products.</summary>
public class GetShippingProductsQuery : IRequest<ShippingProductsResponse>
{
    public const int MaxCodes = 500;

    /// <summary>Product codes, comma separated.</summary>
    public string? Codes { get; set; }

    public string? DepartmentCode { get; set; }
}

public class GetShippingProductsQueryHandler : IRequestHandler<GetShippingProductsQuery, ShippingProductsResponse>
{
    private readonly IShippingRepository _repository;

    public GetShippingProductsQueryHandler(IShippingRepository repository) => _repository = repository;

    public async Task<ShippingProductsResponse> Handle(GetShippingProductsQuery request, CancellationToken cancellationToken)
    {
        // Codes are text with leading zeros: never parsed as numbers.
        var codes = (request.Codes ?? string.Empty)
            .Split([',', ' ', ';', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries)
            .Select(c => c.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (codes.Count == 0)
            throw new ShippingValidationException("Send at least one product code in 'codes'.");
        if (codes.Count > GetShippingProductsQuery.MaxCodes)
            throw new ShippingValidationException($"At most {GetShippingProductsQuery.MaxCodes} codes per request.");

        var branchId = await ShippingQuoteHelper.ResolveBranchAsync(_repository, request.DepartmentCode);
        var products = await _repository.GetProductsAsync(codes, branchId);
        var found = products.Select(p => p.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);

        return new ShippingProductsResponse
        {
            Products = products.ToList(),
            NotFound = codes.Where(c => !found.Contains(c)).ToList()
        };
    }
}
