using ApisConsulta.Application.Consultas.Sellers.Response;
using ApisConsulta.Application.Interfaces;
using MediatR;

namespace ApisConsulta.Application.Consultas.Sellers.Queries;

public class GetSellersQuery : IRequest<PagedSellersResponse>
{
    public SellersFilter Filter { get; set; } = new();
}

public class GetSellersQueryHandler : IRequestHandler<GetSellersQuery, PagedSellersResponse>
{
    private readonly ISellerRepository _repository;

    public GetSellersQueryHandler(ISellerRepository repository) => _repository = repository;

    public Task<PagedSellersResponse> Handle(GetSellersQuery request, CancellationToken cancellationToken)
        => _repository.GetSellersAsync(request.Filter.Normalized());
}

public class GetSellerCustomersQuery : IRequest<PagedSellerCustomersResponse>
{
    public SellerCustomersFilter Filter { get; set; } = new();
}

public class GetSellerCustomersQueryHandler : IRequestHandler<GetSellerCustomersQuery, PagedSellerCustomersResponse>
{
    private readonly ISellerRepository _repository;

    public GetSellerCustomersQueryHandler(ISellerRepository repository) => _repository = repository;

    public Task<PagedSellerCustomersResponse> Handle(GetSellerCustomersQuery request, CancellationToken cancellationToken)
        => _repository.GetSellerCustomersAsync(request.Filter.Normalized());
}
