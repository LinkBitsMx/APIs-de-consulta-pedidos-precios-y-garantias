using ApisConsulta.Application.Consultas.Customers.Response;
using ApisConsulta.Application.Interfaces;
using MediatR;

namespace ApisConsulta.Application.Consultas.Customers.Queries;

public class GetCustomerByCodeQuery : IRequest<CustomerResponse?>
{
    public string CustomerCode { get; set; } = string.Empty;
}

public class GetCustomerByCodeQueryHandler : IRequestHandler<GetCustomerByCodeQuery, CustomerResponse?>
{
    private readonly ICustomerRepository _repository;

    public GetCustomerByCodeQueryHandler(ICustomerRepository repository) => _repository = repository;

    public Task<CustomerResponse?> Handle(
        GetCustomerByCodeQuery request, CancellationToken cancellationToken)
        => _repository.GetCustomerByCodeAsync(request.CustomerCode);
}
