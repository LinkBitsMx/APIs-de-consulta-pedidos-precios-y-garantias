namespace ApisConsulta.Application.Replenishments.Queries;

public class ReplenishmentsFilter
{
    public const int MaxPageSize = 200;

    /// <summary>
    /// Statuses a replenishment can be filtered by. They are the English values published
    /// in <c>status</c>; the mapping to BambooERP lives in <c>ReplenishmentStatusMapper</c>.
    /// </summary>
    public static readonly string[] Statuses =
        ["DRAFT", "PENDING", "IN_PICKING", "PICKED", "SHIPPED", "RECEIVED", "CANCELLED"];

    /// <summary>
    /// One or more statuses, comma separated (<c>status=PICKED,SHIPPED</c>). Without it
    /// every status except <c>DRAFT</c> is returned: a draft is the store's cart, not a
    /// request yet.
    /// </summary>
    public string? Status { get; set; }

    /// <summary>Lower bound of the creation date (<c>replenishment_orders.createdAt</c>).</summary>
    public DateTime? StartDate { get; set; }

    /// <summary>Upper bound of the creation date. Without a time part the whole day is included.</summary>
    public DateTime? EndDate { get; set; }

    /// <summary>Partial match on the folio or on the folio of the original request.</summary>
    public string? Folio { get; set; }

    /// <summary>Branch that receives the goods (<c>starnet_branches.code</c>).</summary>
    public string? BranchCode { get; set; }

    /// <summary>Warehouse that receives the goods (<c>starnet_warehouses.code</c>), e.g. the store.</summary>
    public string? WarehouseCode { get; set; }

    /// <summary>Warehouse that ships the goods (<c>starnet_warehouses.code</c>), e.g. the CEDIS.</summary>
    public string? SourceWarehouseCode { get; set; }

    /// <summary>
    /// <c>order_no</c> of the replenishment-system orders, comma separated: only the requests
    /// created from those orders.
    /// </summary>
    public string? ExternalOrderNo { get; set; }

    public const int MaxExternalOrderNos = 200;

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;

    /// <summary>
    /// <see cref="Status"/> split, trimmed and upper cased. Empty when none was sent.
    /// </summary>
    public string[] StatusValues()
        => string.IsNullOrWhiteSpace(Status)
            ? []
            : Status
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(s => s.ToUpperInvariant())
                .Distinct()
                .ToArray();

    public ReplenishmentsFilter Normalized() => new()
    {
        Status = Status,
        StartDate = StartDate,
        EndDate = EndDate.HasValue && EndDate.Value.TimeOfDay == TimeSpan.Zero
            ? EndDate.Value.AddDays(1).AddTicks(-1)
            : EndDate,
        Folio = Clean(Folio),
        BranchCode = Clean(BranchCode),
        WarehouseCode = Clean(WarehouseCode),
        SourceWarehouseCode = Clean(SourceWarehouseCode),
        ExternalOrderNo = CleanList(ExternalOrderNo),
        Page = Page < 1 ? 1 : Page,
        PageSize = PageSize switch
        {
            < 1 => 50,
            > MaxPageSize => MaxPageSize,
            _ => PageSize
        }
    };

    private static string? Clean(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>The list trimmed, without duplicates, joined with commas around (<c>,a,b,</c>).</summary>
    private static string? CleanList(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        var values = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(MaxExternalOrderNos)
            .ToList();
        return values.Count == 0 ? null : "," + string.Join(",", values) + ",";
    }
}
