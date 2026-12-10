using ApisConsulta.Application.Consultas.Inventory.Response;
using ApisConsulta.Application.Interfaces;
using MediatR;

namespace ApisConsulta.Application.Consultas.Inventory.Queries;

/// <summary>Filters for the committed stock. Without filters: every CEDIS and every SKU.</summary>
public class CommittedInventoryFilter
{
    /// <summary>SKUs separated by commas (e.g. <c>000449,003070</c>). Empty = all.</summary>
    public string? Skus { get; set; }

    /// <summary>
    /// Warehouse codes separated by commas (e.g. <c>80103,80105</c>). Empty = the CEDIS
    /// (warehouses named "Cedis" or with category CEDIS).
    /// </summary>
    public string? WarehouseCodes { get; set; }
}

public class GetCommittedInventoryQuery : IRequest<CommittedInventoryResponse>
{
    public CommittedInventoryFilter Filter { get; set; } = new();
}

public class GetCommittedInventoryQueryHandler : IRequestHandler<GetCommittedInventoryQuery, CommittedInventoryResponse>
{
    private readonly IInventoryRepository _repository;

    public GetCommittedInventoryQueryHandler(IInventoryRepository repository) => _repository = repository;

    public async Task<CommittedInventoryResponse> Handle(GetCommittedInventoryQuery request, CancellationToken cancellationToken)
    {
        var asOf = DateTimeOffset.Now;
        var rows = await _repository.GetCommittedRowsAsync(
            ReservedInventoryFilter.NormalizeList(request.Filter.Skus),
            ReservedInventoryFilter.NormalizeList(request.Filter.WarehouseCodes));

        var items = rows
            .Select(r =>
            {
                var committed = r.SalesQty + r.ReplenishmentQty;
                return new CommittedInventoryItem
                {
                    WarehouseCode = r.WarehouseCode,
                    WarehouseName = r.WarehouseName,
                    Sku = r.Sku,
                    ErpStock = r.ErpStock,
                    CommittedSalesQty = r.SalesQty,
                    CommittedReplenishmentQty = r.ReplenishmentQty,
                    CommittedQty = committed,
                    AvailableQty = Math.Max(r.ErpStock - committed, 0),
                    PendingApiQty = r.PendingApiQty
                };
            })
            .OrderBy(i => i.WarehouseCode)
            .ThenBy(i => i.Sku)
            .ToList();

        return new CommittedInventoryResponse { AsOf = asOf, TotalRecords = items.Count, Items = items };
    }
}
