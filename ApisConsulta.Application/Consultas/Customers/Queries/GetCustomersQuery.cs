using ApisConsulta.Application.Consultas.Customers.Response;
using ApisConsulta.Application.Interfaces;
using MediatR;

namespace ApisConsulta.Application.Consultas.Customers.Queries;

public class GetCustomersQuery : IRequest<PagedCustomersResponse>
{
    public CustomersFilter Filter { get; set; } = new();
}

public class GetCustomersQueryHandler : IRequestHandler<GetCustomersQuery, PagedCustomersResponse>
{
    private readonly ICustomerRepository _repository;

    public GetCustomersQueryHandler(ICustomerRepository repository) => _repository = repository;

    public Task<PagedCustomersResponse> Handle(
        GetCustomersQuery request, CancellationToken cancellationToken)
        => _repository.GetCustomersAsync(request.Filter.Normalized());
}
