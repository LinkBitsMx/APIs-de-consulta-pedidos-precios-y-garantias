namespace ApisConsulta.Application.Consultas.Sellers.Response;

public class PagedSellersResponse
{
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalRecords { get; set; }
    public int TotalPages { get; set; }
    public List<SellerResponse> Sellers { get; set; } = [];
}

/// <summary>
/// A user that has customers assigned (<c>customers.assigned_user_id</c> →
/// <c>catUsers</c>).
/// </summary>
public class SellerResponse
{
    /// <summary><c>catUsers.idUsuario</c>: the value of <c>sellerId</c>.</summary>
    public int SellerId { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>Seller code (<c>catUsers.code_seller</c>), the one used in Kingdee. May be empty.</summary>
    public string? SellerCode { get; set; }

    public string? Email { get; set; }

    /// <summary>User is active in the ERP (<c>catUsers.idEstatus = 1</c>).</summary>
    public bool Active { get; set; }

    public int? RoleId { get; set; }

    /// <summary>Customers assigned to the seller, any status.</summary>
    public int CustomersCount { get; set; }

    /// <summary>Active customers assigned to the seller.</summary>
    public int ActiveCustomersCount { get; set; }
}

public class PagedSellerCustomersResponse
{
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalRecords { get; set; }
    public int TotalPages { get; set; }
    public List<SellerCustomerResponse> Customers { get; set; } = [];
}

/// <summary>One customer with the seller it is assigned to.</summary>
public class SellerCustomerResponse
{
    public int SellerId { get; set; }
    public string SellerName { get; set; } = string.Empty;
    public string? SellerCode { get; set; }

    public string CustomerCode { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string? CompanyName { get; set; }

    /// <summary>Customer status (<c>catEstatus</c>): ACTIVO, ELIMINADO, CANCELADO...</summary>
    public string? CustomerStatus { get; set; }

    public int? BranchId { get; set; }
    public string? Branch { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
}
