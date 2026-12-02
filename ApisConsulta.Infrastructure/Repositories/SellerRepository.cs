using ApisConsulta.Application.Consultas.Sellers.Queries;
using ApisConsulta.Application.Consultas.Sellers.Response;
using ApisConsulta.Application.Interfaces;
using ApisConsulta.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApisConsulta.Infrastructure.Repositories;

/// <summary>
/// Seller → customer assignment.
///
/// The ERP keeps it in <c>customers.assigned_user_id</c> (set when the customer is
/// created or reassigned), pointing to <c>catUsers.idUsuario</c>. That is the only
/// source: changing a customer's seller in the ERP changes what this API returns.
/// </summary>
public class SellerRepository : ISellerRepository
{
    private readonly ApplicationDbContext _context;
    public SellerRepository(ApplicationDbContext context) => _context = context;

    public async Task<PagedSellersResponse> GetSellersAsync(SellersFilter filter)
    {
        var search = filter.Search;
        var onlyActive = filter.OnlyActive == true;
        var offset = (filter.Page - 1) * filter.PageSize;
        var pageSize = filter.PageSize;

        var total = await _context.Database
            .SqlQuery<int>($@"
                SELECT COUNT(1) AS [Value]
                FROM catUsers u
                WHERE EXISTS (SELECT 1 FROM customers c WHERE c.assigned_user_id = u.idUsuario)
                  AND ({onlyActive} = 0 OR u.idEstatus = 1)
                  AND ({search} IS NULL
                       OR u.vchNombre LIKE '%' + {search} + '%'
                       OR u.vchApellidos LIKE '%' + {search} + '%'
                       OR u.code_seller LIKE '%' + {search} + '%')")
            .FirstOrDefaultAsync();

        var response = new PagedSellersResponse
        {
            Page = filter.Page,
            PageSize = pageSize,
            TotalRecords = total,
            TotalPages = (int)Math.Ceiling(total / (double)pageSize)
        };
        if (total == 0)
            return response;

        response.Sellers = await _context.Database
            .SqlQuery<SellerResponse>($@"
                SELECT
                    u.idUsuario                                                         AS SellerId,
                    LTRIM(RTRIM(ISNULL(u.vchNombre, '') + ' ' + ISNULL(u.vchApellidos, ''))) AS Name,
                    NULLIF(LTRIM(RTRIM(u.code_seller)), '')                             AS SellerCode,
                    NULLIF(LTRIM(RTRIM(u.vchCorreo)), '')                               AS Email,
                    CAST(CASE WHEN u.idEstatus = 1 THEN 1 ELSE 0 END AS BIT)            AS Active,
                    u.idRol                                                             AS RoleId,
                    a.CustomersCount                                                    AS CustomersCount,
                    a.ActiveCustomersCount                                              AS ActiveCustomersCount
                FROM catUsers u
                CROSS APPLY (
                    SELECT COUNT(1) AS CustomersCount,
                           SUM(CASE WHEN c.statusId = 1 THEN 1 ELSE 0 END) AS ActiveCustomersCount
                    FROM customers c
                    WHERE c.assigned_user_id = u.idUsuario
                ) a
                WHERE a.CustomersCount > 0
                  AND ({onlyActive} = 0 OR u.idEstatus = 1)
                  AND ({search} IS NULL
                       OR u.vchNombre LIKE '%' + {search} + '%'
                       OR u.vchApellidos LIKE '%' + {search} + '%'
                       OR u.code_seller LIKE '%' + {search} + '%')
                ORDER BY u.vchNombre, u.vchApellidos, u.idUsuario
                OFFSET {offset} ROWS FETCH NEXT {pageSize} ROWS ONLY")
            .ToListAsync();

        return response;
    }

    public async Task<PagedSellerCustomersResponse> GetSellerCustomersAsync(SellerCustomersFilter filter)
    {
        var sellerId = filter.SellerId;
        var sellerCode = filter.SellerCode;
        var search = filter.Search;
        var onlyActive = filter.OnlyActiveCustomers == true;
        var offset = (filter.Page - 1) * filter.PageSize;
        var pageSize = filter.PageSize;

        var total = await _context.Database
            .SqlQuery<int>($@"
                SELECT COUNT(1) AS [Value]
                FROM customers c
                INNER JOIN catUsers u ON u.idUsuario = c.assigned_user_id
                WHERE ({sellerId} IS NULL OR u.idUsuario = {sellerId})
                  AND ({sellerCode} IS NULL OR u.code_seller = {sellerCode})
                  AND ({onlyActive} = 0 OR c.statusId = 1)
                  AND ({search} IS NULL
                       OR c.customer_code LIKE '%' + {search} + '%'
                       OR c.name LIKE '%' + {search} + '%'
                       OR c.company_name LIKE '%' + {search} + '%')")
            .FirstOrDefaultAsync();

        var response = new PagedSellerCustomersResponse
        {
            Page = filter.Page,
            PageSize = pageSize,
            TotalRecords = total,
            TotalPages = (int)Math.Ceiling(total / (double)pageSize)
        };
        if (total == 0)
            return response;

        response.Customers = await _context.Database
            .SqlQuery<SellerCustomerResponse>($@"
                SELECT
                    u.idUsuario                                                         AS SellerId,
                    LTRIM(RTRIM(ISNULL(u.vchNombre, '') + ' ' + ISNULL(u.vchApellidos, ''))) AS SellerName,
                    NULLIF(LTRIM(RTRIM(u.code_seller)), '')                             AS SellerCode,
                    ISNULL(c.customer_code, '')                                         AS CustomerCode,
                    ISNULL(c.name, '')                                                  AS CustomerName,
                    NULLIF(LTRIM(RTRIM(c.company_name)), '')                            AS CompanyName,
                    e.vchNombre                                                         AS CustomerStatus,
                    c.branchId                                                          AS BranchId,
                    NULLIF(LTRIM(RTRIM(c.branchName)), '')                              AS Branch,
                    NULLIF(LTRIM(RTRIM(c.phone)), '')                                   AS Phone,
                    NULLIF(LTRIM(RTRIM(c.email)), '')                                   AS Email,
                    NULLIF(LTRIM(RTRIM(c.city)), '')                                    AS City,
                    NULLIF(LTRIM(RTRIM(c.states)), '')                                  AS State
                FROM customers c
                INNER JOIN catUsers u ON u.idUsuario = c.assigned_user_id
                LEFT JOIN catEstatus e ON e.idEstatus = c.statusId
                WHERE ({sellerId} IS NULL OR u.idUsuario = {sellerId})
                  AND ({sellerCode} IS NULL OR u.code_seller = {sellerCode})
                  AND ({onlyActive} = 0 OR c.statusId = 1)
                  AND ({search} IS NULL
                       OR c.customer_code LIKE '%' + {search} + '%'
                       OR c.name LIKE '%' + {search} + '%'
                       OR c.company_name LIKE '%' + {search} + '%')
                ORDER BY u.idUsuario, c.customer_code
                OFFSET {offset} ROWS FETCH NEXT {pageSize} ROWS ONLY")
            .ToListAsync();

        return response;
    }
}
