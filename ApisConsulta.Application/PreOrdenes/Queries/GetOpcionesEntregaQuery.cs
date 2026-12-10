using ApisConsulta.Application.Interfaces;
using ApisConsulta.Application.PreOrdenes.Exceptions;
using ApisConsulta.Application.PreOrdenes.Response;
using MediatR;

namespace ApisConsulta.Application.PreOrdenes.Queries;

/// <summary>Paqueterías con cobertura en un C.P. y fleteras disponibles para la pre-orden.</summary>
public class GetOpcionesEntregaQuery : IRequest<OpcionesEntregaResponse>
{
    public string? PostalCode { get; set; }

    /// <summary>Sucursal del pedido (<c>departments.code</c>): da sus puntos de recolección exactos.</summary>
    public string? BranchCode { get; set; }
}

public class GetOpcionesEntregaQueryHandler : IRequestHandler<GetOpcionesEntregaQuery, OpcionesEntregaResponse>
{
    private readonly IPreOrdenRepository _repository;

    public GetOpcionesEntregaQueryHandler(IPreOrdenRepository repository) => _repository = repository;

    public async Task<OpcionesEntregaResponse> Handle(GetOpcionesEntregaQuery request, CancellationToken cancellationToken)
    {
        var postalCode = string.IsNullOrWhiteSpace(request.PostalCode) ? null : request.PostalCode.Trim();

        int? departmentId = null;
        string? branchCode = null;
        if (!string.IsNullOrWhiteSpace(request.BranchCode))
        {
            var sucursal = await _repository.GetSucursalAsync(request.BranchCode.Trim())
                ?? throw new PreOrdenValidationException(
                    $"La sucursal '{request.BranchCode.Trim()}' no existe en el catálogo de departamentos.");
            departmentId = sucursal.DepartmentId;
            branchCode = sucursal.Code;
        }

        return new OpcionesEntregaResponse
        {
            PostalCode = postalCode,
            BranchCode = branchCode,
            Paqueterias = postalCode == null
                ? []
                : (await _repository.GetPaqueteriasAsync(postalCode)).ToList(),
            Fleteras = (await _repository.GetFleterasAsync()).ToList(),
            Cedis = (await _repository.GetCedisAsync(departmentId)).ToList()
        };
    }
}
