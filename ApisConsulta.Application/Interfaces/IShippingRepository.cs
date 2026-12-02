using ApisConsulta.Application.Shipping.Response;

namespace ApisConsulta.Application.Interfaces;

public interface IShippingRepository
{
    /// <summary>
    /// Carriers (<c>delivery_services_config</c>). With a postal code, <c>Covered</c> says
    /// whether each one delivers there; <c>onlyActive</c> leaves the inactive ones out.
    /// </summary>
    Task<IReadOnlyList<CarrierResponse>> GetCarriersAsync(string? postalCode, bool onlyActive);

    /// <summary>One carrier by id, or <c>null</c>.</summary>
    Task<CarrierResponse?> GetCarrierAsync(int carrierId, string? postalCode);

    /// <summary>
    /// Branch of a Kingdee department code (<c>departments.code</c>), whose product data
    /// the ERP uses for the sale. <c>null</c> when the code does not exist.
    /// </summary>
    Task<int?> GetBranchIdByDepartmentCodeAsync(string departmentCode);

    /// <summary>
    /// Weight and volume of the products. With a branch, that branch's data; without it,
    /// the branch that has the data captured (weight first, then volume).
    /// </summary>
    Task<IReadOnlyList<ShippingProductResponse>> GetProductsAsync(IReadOnlyCollection<string> codes, int? branchId);
}
