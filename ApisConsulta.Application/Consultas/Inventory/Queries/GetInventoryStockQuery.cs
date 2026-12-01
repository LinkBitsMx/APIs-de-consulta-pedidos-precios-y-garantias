using ApisConsulta.Application.Consultas.Inventory.Response;
using ApisConsulta.Application.Interfaces;
using MediatR;

namespace ApisConsulta.Application.Consultas.Inventory.Queries;

/// <summary>A filter of the stock endpoints is missing or wrong (answered with 400).</summary>
public class InventoryValidationException : Exception
{
    public InventoryValidationException(string message) : base(message) { }
}

/// <summary>Filters for the stock of one warehouse.</summary>
public class InventoryStockFilter
{
    /// <summary>Warehouse code (required, e.g. <c>80105</c>).</summary>
    public string? WarehouseCode { get; set; }

    /// <summary>Category codes separated by commas (e.g. <c>06002002,06002003</c>). Empty = all.</summary>
    public string? CategoryCodes { get; set; }

    /// <summary>SKUs separated by commas. Empty = all.</summary>
    public string? Skus { get; set; }

    /// <summary>Only products with stock in the warehouse (<c>erpStock &lt;&gt; 0</c>).</summary>
    public bool OnlyWithStock { get; set; }
}

public class GetInventoryStockQuery : IRequest<InventoryStockResponse>
{
    public InventoryStockFilter Filter { get; set; } = new();
}

public class GetInventoryStockQueryHandler : IRequestHandler<GetInventoryStockQuery, InventoryStockResponse>
{
    private readonly IInventoryRepository _repository;

    public GetInventoryStockQueryHandler(IInventoryRepository repository) => _repository = repository;

    public async Task<InventoryStockResponse> Handle(GetInventoryStockQuery request, CancellationToken cancellationToken)
    {
        var filter = request.Filter;
        var warehouse = await InventoryWarehouseLookup.RequireAsync(_repository, filter.WarehouseCode);

        var rows = await _repository.GetStockRowsAsync(
            warehouse.Code,
            ReservedInventoryFilter.NormalizeList(filter.CategoryCodes),
            ReservedInventoryFilter.NormalizeList(filter.Skus),
            filter.OnlyWithStock);

        // Lo apartado por pedidos pagados en surtido, con la misma regla de /reserved.
        var reserved = (await _repository.GetReservedRowsAsync(null, "," + warehouse.Code + ","))
            .GroupBy(r => r.Sku, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Sum(r => r.CountedQty), StringComparer.OrdinalIgnoreCase);

        return new InventoryStockResponse
        {
            GeneratedAt = DateTime.Now,
            WarehouseCode = warehouse.Code,
            WarehouseName = warehouse.Name,
            Items = rows
                .Select(r => new InventoryStockItem
                {
                    Sku = r.Sku,
                    Name = r.Name,
                    Unit = r.Unit,
                    CategoryCode = r.CategoryCode,
                    CategoryName = r.CategoryName,
                    ErpStock = r.ErpStock,
                    DeliverableQty = r.DeliverableQty,
                    ReservedQty = reserved.TryGetValue(r.Sku, out var qty) ? qty : 0
                })
                .OrderBy(i => i.Sku)
                .ToList()
        };
    }
}

/// <summary>Categories of the products of one warehouse's branch.</summary>
public class GetInventoryCategoriesQuery : IRequest<List<InventoryCategoryItem>>
{
    public string? WarehouseCode { get; set; }
}

public class GetInventoryCategoriesQueryHandler : IRequestHandler<GetInventoryCategoriesQuery, List<InventoryCategoryItem>>
{
    private readonly IInventoryRepository _repository;

    public GetInventoryCategoriesQueryHandler(IInventoryRepository repository) => _repository = repository;

    public async Task<List<InventoryCategoryItem>> Handle(GetInventoryCategoriesQuery request, CancellationToken cancellationToken)
    {
        var warehouse = await InventoryWarehouseLookup.RequireAsync(_repository, request.WarehouseCode);
        var rows = await _repository.GetStockRowsAsync(warehouse.Code, null, null, false);
        return rows
            .GroupBy(r => r.CategoryCode, StringComparer.OrdinalIgnoreCase)
            .Select(g => new InventoryCategoryItem
            {
                Code = g.Key,
                Name = g.Select(r => r.CategoryName).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? string.Empty,
                Products = g.Count(),
                ProductsWithStock = g.Count(r => r.ErpStock > 0)
            })
            .OrderBy(c => c.Name == string.Empty ? 1 : 0)
            .ThenBy(c => c.Name)
            .ThenBy(c => c.Code)
            .ToList();
    }
}

/// <summary>All warehouses (code, name, category and whether they sell).</summary>
public class GetInventoryWarehousesQuery : IRequest<List<InventoryWarehouseItem>> { }

public class GetInventoryWarehousesQueryHandler : IRequestHandler<GetInventoryWarehousesQuery, List<InventoryWarehouseItem>>
{
    private readonly IInventoryRepository _repository;

    public GetInventoryWarehousesQueryHandler(IInventoryRepository repository) => _repository = repository;

    public async Task<List<InventoryWarehouseItem>> Handle(GetInventoryWarehousesQuery request, CancellationToken cancellationToken)
    {
        var rows = await _repository.GetWarehousesAsync(null);
        return rows
            .Select(w => new InventoryWarehouseItem { Code = w.Code, Name = w.Name, Category = w.Category, SalesEnabled = w.SalesEnabled })
            .OrderBy(w => w.Code)
            .ToList();
    }
}

internal static class InventoryWarehouseLookup
{
    /// <summary>The warehouse of the code, or a 400 if the code is missing or does not exist.</summary>
    public static async Task<InventoryWarehouseRow> RequireAsync(IInventoryRepository repository, string? warehouseCode)
    {
        var code = warehouseCode?.Trim();
        if (string.IsNullOrEmpty(code))
            throw new InventoryValidationException("warehouseCode is required (e.g. 80105).");

        var warehouse = (await repository.GetWarehousesAsync(code)).FirstOrDefault();
        return warehouse ?? throw new InventoryValidationException($"Warehouse '{code}' does not exist.");
    }
}
