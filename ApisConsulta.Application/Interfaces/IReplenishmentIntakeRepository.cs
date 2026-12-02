using ApisConsulta.Application.ReplenishmentIntake;

namespace ApisConsulta.Application.Interfaces;

public interface IReplenishmentIntakeRepository
{
    Task<ExistingOrder?> FindOrderAsync(string orderNo);
    Task<IntakeStore?> GetStoreAsync(string storeCode);
    Task<HashSet<string>> GetAllowedCedisAsync(string storeCode);
    Task<HashSet<string>> GetExistingSkusAsync(IReadOnlyCollection<string> skus);

    /// <summary>
    /// Saves the order, its lines and one Bamboo request per CEDIS in one transaction.
    /// Throws <see cref="DuplicateOrderNoException"/> if another call saved the same
    /// <c>order_no</c> first.
    /// </summary>
    Task<(int OrderId, List<CreatedRequest> Requests)> CreateOrderAsync(
        PushRequest request, DateTimeOffset? externalCreatedAt, string contentHash, string requestJson);

    Task SaveResponseAsync(int orderId, string responseJson);
    Task<DateTime> CancelAsync(int orderId, string? reason);
    Task<OrderDetailData?> GetOrderDetailAsync(string orderNo);

    Task LogAsync(string action, string? orderNo, int httpStatus, int code,
        string? requestJson, string? responseJson, string? remoteIp);
}

/// <summary>Another request saved the same <c>order_no</c> a moment earlier.</summary>
public class DuplicateOrderNoException : Exception
{
    public DuplicateOrderNoException(Exception inner) : base("order_no already saved", inner) { }
}
