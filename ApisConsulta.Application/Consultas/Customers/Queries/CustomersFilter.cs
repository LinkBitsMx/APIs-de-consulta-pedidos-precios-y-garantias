namespace ApisConsulta.Application.Consultas.Customers.Queries;

/// <summary>
/// Filters for the customer list. All of them are optional: without any, the list walks
/// the whole customer catalog ordered by name.
/// </summary>
public class CustomersFilter
{
    public const int MaxPageSize = 200;

    /// <summary>
    /// Partial match over the customer code, name, company name, e-mail, phone
    /// (<c>phone</c> or <c>phoneAlt</c>) or tax id.
    /// </summary>
    public string? Search { get; set; }

    /// <summary>Exact customer code (<c>customers.customer_code</c>). Unique in the catalog.</summary>
    public string? CustomerCode { get; set; }

    /// <summary>
    /// Status of the customer (<c>customers.statusId</c> → <c>catEstatus.idEstatus</c>):
    /// 1 (ACTIVO), 2 (ELIMINADO) or 8 (CANCELADO).
    /// </summary>
    public int? StatusId { get; set; }

    /// <summary>
    /// Only active customers. Shortcut for <c>statusId = 1</c>; ignored when
    /// <see cref="StatusId"/> is supplied.
    /// </summary>
    public bool? OnlyActive { get; set; }

    /// <summary>
    /// Customer category code (<c>customers.customer_categoryId</c>, which stores the
    /// <c>code</c> of <c>Customer_categories</c>). Example: <c>C5</c> (MIEMBRO).
    /// </summary>
    public string? CategoryCode { get; set; }

    /// <summary>Branch the customer belongs to (<c>customers.branchId</c>).</summary>
    public int? BranchId { get; set; }

    /// <summary>Partial match over the customer's city (<c>customers.city</c>).</summary>
    public string? City { get; set; }

    /// <summary>Partial match over the customer's state (<c>customers.states</c>).</summary>
    public string? State { get; set; }

    /// <summary>Customers registered on or after this day (<c>customers.createdAt</c>).</summary>
    public DateTime? StartDate { get; set; }

    /// <summary>Customers registered on or before this day. Takes the whole day.</summary>
    public DateTime? EndDate { get; set; }

    /// <summary>
    /// Bring the addresses of every customer in the page. On by default; turn it off to
    /// save the extra query when only the customer data is needed.
    /// </summary>
    public bool IncludeAddresses { get; set; } = true;

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;

    public CustomersFilter Normalized() => new()
    {
        Search = string.IsNullOrWhiteSpace(Search) ? null : Search.Trim(),
        CustomerCode = string.IsNullOrWhiteSpace(CustomerCode) ? null : CustomerCode.Trim(),
        // OnlyActive is a shortcut for the active status, so an explicit statusId wins.
        StatusId = StatusId ?? (OnlyActive == true ? 1 : null),
        CategoryCode = string.IsNullOrWhiteSpace(CategoryCode) ? null : CategoryCode.Trim(),
        BranchId = BranchId,
        City = string.IsNullOrWhiteSpace(City) ? null : City.Trim(),
        State = string.IsNullOrWhiteSpace(State) ? null : State.Trim(),
        StartDate = StartDate?.Date,
        // EndDate is received as a day and compared against a datetime: take the whole
        // day when no time part was supplied.
        EndDate = EndDate.HasValue && EndDate.Value.TimeOfDay == TimeSpan.Zero
            ? EndDate.Value.AddDays(1).AddTicks(-1)
            : EndDate,
        IncludeAddresses = IncludeAddresses,
        Page = Page < 1 ? 1 : Page,
        PageSize = PageSize switch
        {
            < 1 => 50,
            > MaxPageSize => MaxPageSize,
            _ => PageSize
        }
    };
}
