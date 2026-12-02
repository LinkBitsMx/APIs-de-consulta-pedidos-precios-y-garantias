using ApisConsulta.Application.CompraAnticipada.Response;
using ApisConsulta.Application.Interfaces;
using MediatR;

namespace ApisConsulta.Application.CompraAnticipada.Queries;

public class PreordenesCompraFilter
{
    /// <summary>Estatus local (Creada, Asignada, Surtida, Validada, ...).</summary>
    public string? Status { get; set; }

    /// <summary>TIENDA o CEDIS.</summary>
    public string? FulfillmentType { get; set; }

    /// <summary>Almacén que surte (<c>starnet_warehouses.code</c>, ej. <c>80105</c>).</summary>
    public string? WarehouseCode { get; set; }

    /// <summary>Sucursal que vende (<c>departments.code</c>).</summary>
    public string? BranchCode { get; set; }

    /// <summary>Número de pedido de la Tienda Online (<c>orderNo</c> con el que se creó).</summary>
    public string? OrderNo { get; set; }

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;
}

public class GetPreordenCompraByIdQuery : IRequest<PreordenCompraResponse?>
{
    public long OrderId { get; set; }
}

public class GetPreordenCompraByIdQueryHandler : IRequestHandler<GetPreordenCompraByIdQuery, PreordenCompraResponse?>
{
    private readonly ICompraAnticipadaRepository _repository;
    public GetPreordenCompraByIdQueryHandler(ICompraAnticipadaRepository repository) => _repository = repository;

    public Task<PreordenCompraResponse?> Handle(GetPreordenCompraByIdQuery request, CancellationToken cancellationToken)
        => _repository.GetByIdAsync(request.OrderId);
}

public class GetPreordenesCompraQuery : IRequest<PagedPreordenesCompraResponse>
{
    public PreordenesCompraFilter Filter { get; set; } = new();
}

public class GetPreordenesCompraQueryHandler : IRequestHandler<GetPreordenesCompraQuery, PagedPreordenesCompraResponse>
{
    private const int MaxPageSize = 500;

    private readonly ICompraAnticipadaRepository _repository;
    public GetPreordenesCompraQueryHandler(ICompraAnticipadaRepository repository) => _repository = repository;

    public Task<PagedPreordenesCompraResponse> Handle(GetPreordenesCompraQuery request, CancellationToken cancellationToken)
    {
        var filter = request.Filter;
        filter.Page = Math.Max(1, filter.Page);
        filter.PageSize = Math.Clamp(filter.PageSize, 1, MaxPageSize);
        filter.Status = Limpiar(filter.Status);
        filter.FulfillmentType = Limpiar(filter.FulfillmentType)?.ToUpperInvariant();
        filter.WarehouseCode = Limpiar(filter.WarehouseCode);
        filter.BranchCode = Limpiar(filter.BranchCode);
        filter.OrderNo = Limpiar(filter.OrderNo);
        return _repository.GetListAsync(filter);
    }

    private static string? Limpiar(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
}

public class GetCedisQuery : IRequest<List<CedisResponse>> { }

public class GetCedisQueryHandler : IRequestHandler<GetCedisQuery, List<CedisResponse>>
{
    private readonly ICompraAnticipadaRepository _repository;
    public GetCedisQueryHandler(ICompraAnticipadaRepository repository) => _repository = repository;

    public Task<List<CedisResponse>> Handle(GetCedisQuery request, CancellationToken cancellationToken)
        => _repository.GetCedisListAsync();
}
