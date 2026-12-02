using ApisConsulta.Application.Consultas.Sellers.Queries;
using ApisConsulta.Application.Consultas.Sellers.Response;

namespace ApisConsulta.Application.Interfaces;

public interface ISellerRepository
{
    /// <summary>Users with customers assigned, with how many.</summary>
    Task<PagedSellersResponse> GetSellersAsync(SellersFilter filter);

    /// <summary>Customers with the seller they are assigned to.</summary>
    Task<PagedSellerCustomersResponse> GetSellerCustomersAsync(SellerCustomersFilter filter);
}
