namespace ApisConsulta.Application.Consultas.Sellers.Queries;

/// <summary>Filters for the seller list. Only users with at least one customer assigned are listed.</summary>
public class SellersFilter
{
    public const int MaxPageSize = 500;

    /// <summary>Partial match over the seller's name, last name or seller code.</summary>
    public string? Search { get; set; }

    /// <summary>Only users active in the ERP.</summary>
    public bool? OnlyActive { get; set; }

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 100;

    public SellersFilter Normalized() => new()
    {
        Search = string.IsNullOrWhiteSpace(Search) ? null : Search.Trim(),
        OnlyActive = OnlyActive,
        Page = Page < 1 ? 1 : Page,
        PageSize = PageSize switch { < 1 => 100, > MaxPageSize => MaxPageSize, _ => PageSize }
    };
}

/// <summary>
/// Filters for the seller → customer list. Without filters it is the whole assignment,
/// ordered by seller and customer, to sync it page by page.
/// </summary>
public class SellerCustomersFilter
{
    public const int MaxPageSize = 1000;

    /// <summary>Only the customers of this seller (<c>sellerId</c> from <c>GET /api/sellers</c>).</summary>
    public int? SellerId { get; set; }

    /// <summary>Only the customers of the seller with this code (<c>catUsers.code_seller</c>).</summary>
    public string? SellerCode { get; set; }

    /// <summary>Partial match over the customer code, name or company name.</summary>
    public string? Search { get; set; }

    /// <summary>Only active customers (<c>customers.statusId = 1</c>).</summary>
    public bool? OnlyActiveCustomers { get; set; }

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 200;

    public SellerCustomersFilter Normalized() => new()
    {
        SellerId = SellerId,
        SellerCode = string.IsNullOrWhiteSpace(SellerCode) ? null : SellerCode.Trim(),
        Search = string.IsNullOrWhiteSpace(Search) ? null : Search.Trim(),
        OnlyActiveCustomers = OnlyActiveCustomers,
        Page = Page < 1 ? 1 : Page,
        PageSize = PageSize switch { < 1 => 200, > MaxPageSize => MaxPageSize, _ => PageSize }
    };
}
