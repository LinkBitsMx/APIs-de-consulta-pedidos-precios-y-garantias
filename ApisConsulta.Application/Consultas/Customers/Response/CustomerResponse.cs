namespace ApisConsulta.Application.Consultas.Customers.Response;

public class PagedCustomersResponse
{
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalRecords { get; set; }
    public int TotalPages { get; set; }
    public List<CustomerResponse> Customers { get; set; } = [];
}

/// <summary>
/// Basic customer data from <c>customers</c> plus its addresses from
/// <c>customer_addresses</c>.
/// </summary>
public class CustomerResponse
{
    /// <summary>
    /// Internal key of the row (<c>customers.id</c>). This is the one
    /// <c>customer_addresses</c> points at, not <see cref="CustomerId"/>.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Customer id used across the rest of the ERP (<c>customers.customer_id</c>): the
    /// one that sales, payments and the ledger join on. Null on rows that never got one.
    /// </summary>
    public int? CustomerId { get; set; }

    /// <summary>Customer code, unique in the catalog (<c>customers.customer_code</c>).</summary>
    public string? CustomerCode { get; set; }

    public string? Name { get; set; }

    /// <summary>Status of the customer (1 ACTIVO, 2 ELIMINADO, 8 CANCELADO).</summary>
    public int StatusId { get; set; }

    /// <summary>Status name from <c>catEstatus</c>. Null when the id has no catalog entry.</summary>
    public string? Status { get; set; }

    public string? Phone { get; set; }

    /// <summary>Second phone number (<c>customers.phoneAlt</c>).</summary>
    public string? PhoneAlt { get; set; }

    public string? Email { get; set; }

    /// <summary>
    /// Free-text address kept on the customer row itself (<c>customers.address</c>).
    /// It is the one captured at sign-up and is independent of
    /// <see cref="Addresses"/>.
    /// </summary>
    public string? Address { get; set; }

    public string? Country { get; set; }

    /// <summary>State of the customer (<c>customers.states</c>).</summary>
    public string? State { get; set; }

    public string? City { get; set; }

    public DateTime? BirthDate { get; set; }
    public string? Gender { get; set; }

    public string? CompanyName { get; set; }
    public string? CompanyType { get; set; }
    public string? CompanySize { get; set; }

    /// <summary>Category code (<c>customers.customer_categoryId</c>). Example: <c>C5</c>.</summary>
    public string? CategoryCode { get; set; }

    /// <summary>Category name from <c>Customer_categories</c>. Example: <c>MIEMBRO</c>.</summary>
    public string? Category { get; set; }

    public int? BranchId { get; set; }

    /// <summary>Branch name as denormalized on the customer row (<c>customers.branchName</c>).</summary>
    public string? Branch { get; set; }

    /// <summary>Seller the customer is assigned to (<c>customers.assigned_user_id</c>).</summary>
    public int? AssignedUserId { get; set; }

    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    /// <summary>Tax data used to invoice the customer.</summary>
    public CustomerTaxResponse Tax { get; set; } = new();

    /// <summary>
    /// Addresses registered for the customer (<c>customer_addresses</c>), billing and
    /// shipping alike. Empty when the customer has none, or when the list was asked for
    /// with <c>includeAddresses=false</c>.
    /// </summary>
    public List<CustomerAddressResponse> Addresses { get; set; } = [];
}

/// <summary>Tax data of the customer, all of it from the <c>customers</c> row.</summary>
public class CustomerTaxResponse
{
    /// <summary>Whether the customer asks for an invoice (<c>customers.invoice_required</c>).</summary>
    public bool? InvoiceRequired { get; set; }

    /// <summary>RFC of the customer (<c>customers.taxId</c>).</summary>
    public string? TaxId { get; set; }

    /// <summary>Legal name for invoicing (<c>customers.taxName</c>).</summary>
    public string? Name { get; set; }

    public string? Email { get; set; }

    /// <summary>Tax address (<c>customers.taxAddress</c>).</summary>
    public string? Address { get; set; }

    /// <summary>Tax postal code (<c>customers.taxZipCode</c>).</summary>
    public string? ZipCode { get; set; }

    /// <summary>SAT tax regime code (<c>customers.taxRegimeCode</c>).</summary>
    public string? RegimeCode { get; set; }

    /// <summary>SAT CFDI use code (<c>customers.taxUseCode</c>).</summary>
    public string? UseCode { get; set; }

    /// <summary>Whether the customer is a person or a company (<c>customers.person_type</c>).</summary>
    public string? PersonType { get; set; }
}

/// <summary>One row of <c>customer_addresses</c>.</summary>
public class CustomerAddressResponse
{
    public int Id { get; set; }

    /// <summary>
    /// Kind of address as captured in the ERP: <c>Punto de Venta</c>,
    /// <c>Envío a domicilio</c>, <c>Facturación</c> or <c>POS</c>. The value is returned
    /// exactly as stored — a handful of rows carry double-encoded accents from older
    /// imports, so match on it leniently.
    /// </summary>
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
