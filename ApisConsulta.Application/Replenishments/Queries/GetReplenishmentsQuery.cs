using ApisConsulta.Application.Interfaces;
using ApisConsulta.Application.Replenishments.Exceptions;
using ApisConsulta.Application.Replenishments.Response;
using MediatR;

namespace ApisConsulta.Application.Replenishments.Queries;

public class GetReplenishmentsQuery : IRequest<PagedReplenishmentsResponse>
{
    public ReplenishmentsFilter Filter { get; set; } = new();
}

public class GetReplenishmentsQueryHandler
    : IRequestHandler<GetReplenishmentsQuery, PagedReplenishmentsResponse>
{
    private readonly IReplenishmentRepository _repository;

    public GetReplenishmentsQueryHandler(IReplenishmentRepository repository)
        => _repository = repository;

    public Task<PagedReplenishmentsResponse> Handle(
        GetReplenishmentsQuery request, CancellationToken cancellationToken)
    {
        var filter = request.Filter.Normalized();

        // A status the API does not publish is rejected instead of silently returning an
        // empty page: a typo in the filter would otherwise read as "there are none".
        var unknown = filter.StatusValues()
            .Where(s => !ReplenishmentsFilter.Statuses.Contains(s))
            .ToList();

        if (unknown.Count > 0)
            throw new ReplenishmentValidationException(
                $"Unknown status: {string.Join(", ", unknown)}. " +
                $"status must be one of: {string.Join(", ", ReplenishmentsFilter.Statuses)}.");

        return _repository.GetReplenishmentsAsync(filter);
    }
}

public class GetReplenishmentByFolioQuery : IRequest<ReplenishmentDetailResponse?>
{
    public string Folio { get; set; } = string.Empty;
}

public class GetReplenishmentByFolioQueryHandler
    : IRequestHandler<GetReplenishmentByFolioQuery, ReplenishmentDetailResponse?>
{
    private readonly IReplenishmentRepository _repository;

    public GetReplenishmentByFolioQueryHandler(IReplenishmentRepository repository)
        => _repository = repository;

    public Task<ReplenishmentDetailResponse?> Handle(
        GetReplenishmentByFolioQuery request, CancellationToken cancellationToken)
        => _repository.GetDetailByFolioAsync(request.Folio);
}
