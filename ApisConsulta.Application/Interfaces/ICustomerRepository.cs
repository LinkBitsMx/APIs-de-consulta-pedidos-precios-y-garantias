using ApisConsulta.Application.Consultas.Customers.Queries;
using ApisConsulta.Application.Consultas.Customers.Response;

namespace ApisConsulta.Application.Interfaces;

public interface ICustomerRepository
{
    /// <summary>Page of customers matching the filter, with their addresses.</summary>
    Task<PagedCustomersResponse> GetCustomersAsync(CustomersFilter filter);

    /// <summary>
    /// One customer by its code, with its addresses. <c>null</c> when the code does not
    /// exist.
    /// </summary>
    Task<CustomerResponse?> GetCustomerByCodeAsync(string customerCode);
}
