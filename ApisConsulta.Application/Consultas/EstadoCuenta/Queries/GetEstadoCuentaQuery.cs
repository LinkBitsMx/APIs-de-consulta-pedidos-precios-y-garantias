using ApisConsulta.Application.Consultas.EstadoCuenta.Response;
using ApisConsulta.Application.Interfaces;
using MediatR;

namespace ApisConsulta.Application.Consultas.EstadoCuenta.Queries;

public class GetEstadoCuentaQuery : IRequest<EstadoCuentaResponse?>
{
    public string CustomerCode { get; set; } = string.Empty;
    public EstadoCuentaFilter Filter { get; set; } = new();
}

public class GetEstadoCuentaQueryHandler
    : IRequestHandler<GetEstadoCuentaQuery, EstadoCuentaResponse?>
{
    private readonly IEstadoCuentaRepository _repository;

    public GetEstadoCuentaQueryHandler(IEstadoCuentaRepository repository)
        => _repository = repository;

    public Task<EstadoCuentaResponse?> Handle(
        GetEstadoCuentaQuery request, CancellationToken cancellationToken)
        => _repository.GetEstadoCuentaAsync(request.CustomerCode, request.Filter.Normalized());
}
