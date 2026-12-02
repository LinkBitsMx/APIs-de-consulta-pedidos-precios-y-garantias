using ApisConsulta.Application.Consultas.Inventory.Response;
using ApisConsulta.Application.Interfaces;
using MediatR;

namespace ApisConsulta.Application.Consultas.Inventory.Queries;

/// <summary>Filters for the reserved stock. Without filters it returns everything reserved.</summary>
public class ReservedInventoryFilter
{
    public const int MaxCodes = 500;

    /// <summary>SKUs separated by commas (e.g. <c>001439,003156</c>). Empty = all.</summary>
    public string? Skus { get; set; }

    /// <summary>Warehouse codes separated by commas (e.g. <c>80103,80105</c>). Empty = all.</summary>
    public string? WarehouseCodes { get; set; }

    /// <summary>Also return the orders that hold the stock.</summary>
    public bool IncludeOrders { get; set; }

    /// <summary>
    /// The list cleaned up: trimmed, no empty values or duplicates, no more than
    /// <see cref="MaxCodes"/>, and joined with commas around (<c>,a,b,</c>) so the
    /// query can match a whole code. <c>null</c> = no filter.
    /// </summary>
    public static string? NormalizeList(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var codes = raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(c => !c.Contains('%') && !c.Contains('_') && !c.Contains('['))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(MaxCodes)
            .ToList();

        return codes.Count == 0 ? null : "," + string.Join(",", codes) + ",";
    }
}

public class GetReservedInventoryQuery : IRequest<ReservedInventoryResponse>
{
    public ReservedInventoryFilter Filter { get; set; } = new();
}

public class GetReservedInventoryQueryHandler : IRequestHandler<GetReservedInventoryQuery, ReservedInventoryResponse>
{
    private readonly IInventoryRepository _repository;

    public GetReservedInventoryQueryHandler(IInventoryRepository repository) => _repository = repository;

    public async Task<ReservedInventoryResponse> Handle(GetReservedInventoryQuery request, CancellationToken cancellationToken)
    {
        var filter = request.Filter;
        var rows = await _repository.GetReservedRowsAsync(
            ReservedInventoryFilter.NormalizeList(filter.Skus),
            ReservedInventoryFilter.NormalizeList(filter.WarehouseCodes));

        var items = rows
            .GroupBy(r => new { r.Sku, r.WarehouseCode })
            .Select(g =>
            {
                var first = g.First();
                var reserved = g.Sum(r => r.CountedQty);
                return new ReservedInventoryItem
                {
                    Sku = first.Sku,
                    WarehouseCode = first.WarehouseCode,
                    WarehouseName = first.WarehouseName,
                    ErpStock = first.ErpStock,
                    ReservedQty = reserved,
                    AvailableQty = Math.Max(first.ErpStock - reserved, 0),
                    // Un pedido con varias asignaciones de surtido el ERP lo resta varias
                    // veces (reservedQty también, para cuadrar con Bamboo); en la lista
                    // va una sola vez con su cantidad real.
                    Orders = filter.IncludeOrders
                        ? g.OrderBy(r => r.CreatedAt)
                            .Select(r => new ReservedInventoryOrder
                            {
                                QuoteId = r.QuoteId,
                                Folio = r.Folio,
                                Quantity = r.Quantity,
                                PickingStatus = PickingStatusCode(r.PickingStatusId),
                                CreatedAt = r.CreatedAt
                            }).ToList()
                        : null
                };
            })
            .OrderBy(i => i.Sku)
            .ThenBy(i => i.WarehouseCode)
            .ToList();

        return new ReservedInventoryResponse { GeneratedAt = DateTime.Now, Items = items };
    }

    /// <summary>
    /// Etapa de surtido (startnet_sales_orders_status): 27 Pago validado, 1 Sin procesar,
    /// 2 Surtido en proceso. Son las únicas que apartan inventario.
    /// </summary>
    private static string PickingStatusCode(int statusId) => statusId switch
    {
        27 => "PAID_WAITING_PICKING",
        1 => "NOT_STARTED",
        2 => "IN_PROGRESS",
        _ => statusId.ToString()
    };
}
