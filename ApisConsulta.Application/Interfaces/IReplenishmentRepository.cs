using ApisConsulta.Application.Replenishments.Queries;
using ApisConsulta.Application.Replenishments.Response;

namespace ApisConsulta.Application.Interfaces;

public interface IReplenishmentRepository
{
    Task<PagedReplenishmentsResponse> GetReplenishmentsAsync(ReplenishmentsFilter filter);
    Task<ReplenishmentDetailResponse?> GetDetailByFolioAsync(string folio);
}
