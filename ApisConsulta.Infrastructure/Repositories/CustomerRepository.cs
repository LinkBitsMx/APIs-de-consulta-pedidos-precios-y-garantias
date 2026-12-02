using ApisConsulta.Application.Consultas.Customers.Queries;
using ApisConsulta.Application.Consultas.Customers.Response;
using ApisConsulta.Application.Interfaces;
using ApisConsulta.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApisConsulta.Infrastructure.Repositories;

/// <summary>
/// Customer catalog queries against BambooERP.
///
/// The <c>customers</c> table carries two different keys and they are easy to confuse:
/// <c>id</c> is the row's own primary key and <c>customer_id</c> is the id the rest of
/// the ERP joins on (sales, payments, the ledger). The addresses in
/// <c>customer_addresses</c> hang off <c>customers.id</c>, NOT off <c>customer_id</c>,
/// so that is the key used to bring them.
///
/// The status name comes from <c>catEstatus</c> and the category name from
/// <c>Customer_categories</c>, joined by its <c>code</c> because
/// <c>customers.customer_categoryId</c> stores the code (<c>C5</c>, <c>C9</c>, ...) and
/// not the catalog id.
/// </summary>
public class CustomerRepository : ICustomerRepository
{
    private readonly ApplicationDbContext _context;
    public CustomerRepository(ApplicationDbContext context) => _context = context;

    public async Task<PagedCustomersResponse> GetCustomersAsync(CustomersFilter filter)
    {
        var search = filter.Search;
        var customerCode = filter.CustomerCode;
        var statusId = filter.StatusId;
        var categoryCode = filter.CategoryCode;
        var branchId = filter.BranchId;
        var city = filter.City;
        var state = filter.State;
        var startDate = filter.StartDate;
        var endDate = filter.EndDate;
        var offset = (filter.Page - 1) * filter.PageSize;
        var pageSize = filter.PageSize;

        var total = await _context.Database
            .SqlQuery<int>($@"
                SELECT COUNT(1) AS [Value]
                FROM customers c
                WHERE ({customerCode} IS NULL OR c.customer_code = {customerCode})
                  AND ({statusId} IS NULL OR c.statusId = {statusId})
                  AND ({categoryCode} IS NULL OR c.customer_categoryId = {categoryCode})
                  AND ({branchId} IS NULL OR c.branchId = {branchId})
                  AND ({city} IS NULL OR c.city LIKE '%' + {city} + '%')
                  AND ({state} IS NULL OR c.states LIKE '%' + {state} + '%')
                  AND ({startDate} IS NULL OR c.createdAt >= {startDate})
                  AND ({endDate} IS NULL OR c.createdAt <= {endDate})
                  AND ({search} IS NULL
                       OR c.customer_code LIKE '%' + {search} + '%'
                       OR c.name LIKE '%' + {search} + '%'
                       OR c.company_name LIKE '%' + {search} + '%'
                       OR c.email LIKE '%' + {search} + '%'
                       OR c.phone LIKE '%' + {search} + '%'
                       OR c.phoneAlt LIKE '%' + {search} + '%'
                       OR c.taxId LIKE '%' + {search} + '%')")
            .FirstOrDefaultAsync();

        if (total == 0)
        {
            return new PagedCustomersResponse
            {
                Page = filter.Page,
                PageSize = pageSize,
                TotalRecords = 0,
                TotalPages = 0
            };
        }

        var rows = await _context.Database
            .SqlQuery<CustomerRow>($@"
                SELECT
                    c.id                    AS Id,
                    c.customer_id           AS CustomerId,
                    c.customer_code         AS CustomerCode,
                    c.name                  AS Name,
                    c.statusId              AS StatusId,
                    e.vchNombre             AS Status,
                    c.phone                 AS Phone,
                    c.phoneAlt              AS PhoneAlt,
                    c.email                 AS Email,
                    c.address               AS Address,
                    c.country               AS Country,
                    c.states                AS State,
                    c.city                  AS City,
                    c.birth_date            AS BirthDate,
                    c.gender                AS Gender,
                    c.company_name          AS CompanyName,
                    c.company_type          AS CompanyType,
                    c.company_size          AS CompanySize,
                    c.customer_categoryId   AS CategoryCode,
                    cat.name                AS Category,
                    c.branchId              AS BranchId,
                    c.branchName            AS Branch,
                    c.assigned_user_id      AS AssignedUserId,
                    c.createdAt             AS CreatedAt,
                    c.updatedAt             AS UpdatedAt,
                    c.invoice_required      AS InvoiceRequired,
                    c.taxId                 AS TaxId,
                    c.taxName               AS TaxName,
                    c.taxEmail              AS TaxEmail,
                    c.taxAddress            AS TaxAddress,
                    c.taxZipCode            AS TaxZipCode,
                    c.taxRegimeCode         AS TaxRegimeCode,
                    c.taxUseCode            AS TaxUseCode,
                    c.person_type           AS PersonType
                FROM customers c
                LEFT JOIN catEstatus e ON e.idEstatus = c.statusId
                LEFT JOIN Customer_categories cat ON cat.code = c.customer_categoryId
                WHERE ({customerCode} IS NULL OR c.customer_code = {customerCode})
                  AND ({statusId} IS NULL OR c.statusId = {statusId})
                  AND ({categoryCode} IS NULL OR c.customer_categoryId = {categoryCode})
                  AND ({branchId} IS NULL OR c.branchId = {branchId})
                  AND ({city} IS NULL OR c.city LIKE '%' + {city} + '%')
                  AND ({state} IS NULL OR c.states LIKE '%' + {state} + '%')
                  AND ({startDate} IS NULL OR c.createdAt >= {startDate})
                  AND ({endDate} IS NULL OR c.createdAt <= {endDate})
                  AND ({search} IS NULL
                       OR c.customer_code LIKE '%' + {search} + '%'
                       OR c.name LIKE '%' + {search} + '%'
                       OR c.company_name LIKE '%' + {search} + '%'
                       OR c.email LIKE '%' + {search} + '%'
                       OR c.phone LIKE '%' + {search} + '%'
                       OR c.phoneAlt LIKE '%' + {search} + '%'
                       OR c.taxId LIKE '%' + {search} + '%')
                ORDER BY c.name, c.id
                OFFSET {offset} ROWS FETCH NEXT {pageSize} ROWS ONLY")
            .ToListAsync();

        var addresses = filter.IncludeAddresses
            ? await GetAddressesAsync(rows.Select(r => r.Id))
            : [];

        return new PagedCustomersResponse
        {
            Page = filter.Page,
            PageSize = pageSize,
            TotalRecords = total,
            TotalPages = (int)Math.Ceiling(total / (double)pageSize),
            Customers = rows
                .Select(r => Map(r, addresses.TryGetValue(r.Id, out var own) ? own : []))
                .ToList()
        };
    }

    public async Task<CustomerResponse?> GetCustomerByCodeAsync(string customerCode)
    {
        var row = await _context.Database
            .SqlQuery<CustomerRow>($@"
                SELECT TOP 1
                    c.id                    AS Id,
                    c.customer_id           AS CustomerId,
                    c.customer_code         AS CustomerCode,
                    c.name                  AS Name,
                    c.statusId              AS StatusId,
                    e.vchNombre             AS Status,
                    c.phone                 AS Phone,
                    c.phoneAlt              AS PhoneAlt,
                    c.email                 AS Email,
                    c.address               AS Address,
                    c.country               AS Country,
                    c.states                AS State,
                    c.city                  AS City,
                    c.birth_date            AS BirthDate,
                    c.gender                AS Gender,
                    c.company_name          AS CompanyName,
                    c.company_type          AS CompanyType,
                    c.company_size          AS CompanySize,
                    c.customer_categoryId   AS CategoryCode,
                    cat.name                AS Category,
                    c.branchId              AS BranchId,
                    c.branchName            AS Branch,
                    c.assigned_user_id      AS AssignedUserId,
                    c.createdAt             AS CreatedAt,
                    c.updatedAt             AS UpdatedAt,
                    c.invoice_required      AS InvoiceRequired,
                    c.taxId                 AS TaxId,
                    c.taxName               AS TaxName,
                    c.taxEmail              AS TaxEmail,
                    c.taxAddress            AS TaxAddress,
                    c.taxZipCode            AS TaxZipCode,
                    c.taxRegimeCode         AS TaxRegimeCode,
                    c.taxUseCode            AS TaxUseCode,
                    c.person_type           AS PersonType
                FROM customers c
                LEFT JOIN catEstatus e ON e.idEstatus = c.statusId
                LEFT JOIN Customer_categories cat ON cat.code = c.customer_categoryId
                WHERE c.customer_code = {customerCode}")
            .FirstOrDefaultAsync();

        if (row == null)
            return null;

        var addresses = await GetAddressesAsync([row.Id]);

        return Map(row, addresses.TryGetValue(row.Id, out var own) ? own : []);
    }

    /// <summary>
    /// Addresses of the given customers, keyed by <c>customers.id</c> — the column
    /// <c>customer_addresses.customer_id</c> actually points at, despite its name.
    /// </summary>
    private async Task<Dictionary<int, List<CustomerAddressResponse>>> GetAddressesAsync(
        IEnumerable<int> customerIds)
    {
        var ids = string.Join(",", customerIds.Distinct());
        if (ids.Length == 0)
            return [];

        var rows = await _context.Database
            .SqlQuery<AddressRow>($@"
                SELECT
                    a.id            AS Id,
                    a.customer_id   AS CustomerId,
                    a.address_type  AS AddressType,
                    a.street        AS Street,
                    a.neighborhood  AS Neighborhood,
                    a.postal_code   AS PostalCode,
                    a.city          AS City,
                    a.state         AS State,
                    a.country       AS Country,
                    a.created_at    AS CreatedAt,
                    a.updated_at    AS UpdatedAt
                FROM customer_addresses a
                JOIN STRING_SPLIT({ids}, ',') sp ON sp.value = a.customer_id
                ORDER BY a.customer_id, a.id")
            .ToListAsync();

        return rows
            .GroupBy(a => a.CustomerId)
            .ToDictionary(g => g.Key, g => g.Select(a => new CustomerAddressResponse
            {
                Id = a.Id,
                AddressType = a.AddressType.Trim(),
                Street = a.Street.Trim(),
                Neighborhood = Clean(a.Neighborhood),
                PostalCode = a.PostalCode.Trim(),
                City = a.City.Trim(),
                State = a.State.Trim(),
                Country = a.Country.Trim(),
                CreatedAt = a.CreatedAt,
                UpdatedAt = a.UpdatedAt
            }).ToList());
    }

    private static CustomerResponse Map(CustomerRow r, List<CustomerAddressResponse> addresses)
        => new()
        {
            Id = r.Id,
            CustomerId = r.CustomerId,
            CustomerCode = Clean(r.CustomerCode),
            Name = Clean(r.Name),
            StatusId = r.StatusId,
            Status = Clean(r.Status),
            Phone = Clean(r.Phone),
            PhoneAlt = Clean(r.PhoneAlt),
            Email = Clean(r.Email),
            Address = Clean(r.Address),
            Country = Clean(r.Country),
            State = Clean(r.State),
            City = Clean(r.City),
            BirthDate = r.BirthDate,
            Gender = Clean(r.Gender),
            CompanyName = Clean(r.CompanyName),
            CompanyType = Clean(r.CompanyType),
            CompanySize = Clean(r.CompanySize),
            CategoryCode = Clean(r.CategoryCode),
            Category = Clean(r.Category),
            BranchId = r.BranchId,
            Branch = Clean(r.Branch),
            AssignedUserId = r.AssignedUserId,
            CreatedAt = r.CreatedAt,
            UpdatedAt = r.UpdatedAt,
            Tax = new CustomerTaxResponse
            {
                InvoiceRequired = r.InvoiceRequired,
                TaxId = Clean(r.TaxId),
                Name = Clean(r.TaxName),
                Email = Clean(r.TaxEmail),
                Address = Clean(r.TaxAddress),
                ZipCode = Clean(r.TaxZipCode),
                RegimeCode = Clean(r.TaxRegimeCode),
                UseCode = Clean(r.TaxUseCode),
                PersonType = Clean(r.PersonType)
            },
            Addresses = addresses
        };

    /// <summary>Trims the value and turns the blanks the ERP stores into <c>null</c>.</summary>
    private static string? Clean(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private sealed class CustomerRow
    {
        public int Id { get; set; }
        public int? CustomerId { get; set; }
        public string? CustomerCode { get; set; }
        public string? Name { get; set; }
        public int StatusId { get; set; }
        public string? Status { get; set; }
        public string? Phone { get; set; }
        public string? PhoneAlt { get; set; }
        public string? Email { get; set; }
        public string? Address { get; set; }
        public string? Country { get; set; }
        public string? State { get; set; }
        public string? City { get; set; }
        public DateTime? BirthDate { get; set; }
        public string? Gender { get; set; }
        public string? CompanyName { get; set; }
        public string? CompanyType { get; set; }
        public string? CompanySize { get; set; }
        public string? CategoryCode { get; set; }
        public string? Category { get; set; }
        public int? BranchId { get; set; }
        public string? Branch { get; set; }
        public int? AssignedUserId { get; set; }
        public DateTime? CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public bool? InvoiceRequired { get; set; }
        public string? TaxId { get; set; }
        public string? TaxName { get; set; }
        public string? TaxEmail { get; set; }
        public string? TaxAddress { get; set; }
        public string? TaxZipCode { get; set; }
        public string? TaxRegimeCode { get; set; }
        public string? TaxUseCode { get; set; }
        public string? PersonType { get; set; }
    }

    private sealed class AddressRow
    {
        public int Id { get; set; }
        public int CustomerId { get; set; }
        public string AddressType { get; set; } = string.Empty;
        public string Street { get; set; } = string.Empty;
        public string? Neighborhood { get; set; }
        public string PostalCode { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public string State { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
        public DateTime? CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
