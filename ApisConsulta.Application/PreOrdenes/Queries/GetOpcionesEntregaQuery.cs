using ApisConsulta.Application.Interfaces;
using ApisConsulta.Application.PreOrdenes.Response;
using MediatR;

namespace ApisConsulta.Application.PreOrdenes.Queries;

/// <summary>Paqueterías con cobertura en un C.P. y fleteras disponibles para la pre-orden.</summary>
public class GetOpcionesEntregaQuery : IRequest<OpcionesEntregaResponse>
{
    public string? PostalCode { get; set; }
}

public class GetOpcionesEntregaQueryHandler : IRequestHandler<GetOpcionesEntregaQuery, OpcionesEntregaResponse>
{
    private readonly IPreOrdenRepository _repository;

    public GetOpcionesEntregaQueryHandler(IPreOrdenRepository repository) => _repository = repository;

    public async Task<OpcionesEntregaResponse> Handle(GetOpcionesEntregaQuery request, CancellationToken cancellationToken)
    {
        var postalCode = string.IsNullOrWhiteSpace(request.PostalCode) ? null : request.PostalCode.Trim();

        return new OpcionesEntregaResponse
        {
            PostalCode = postalCode,
            Paqueterias = postalCode == null
                ? []
                : (await _repository.GetPaqueteriasAsync(postalCode)).ToList(),
            Fleteras = (await _repository.GetFleterasAsync()).ToList(),
            Cedis = (await _repository.GetCedisAsync()).ToList()
        };
    }
}
