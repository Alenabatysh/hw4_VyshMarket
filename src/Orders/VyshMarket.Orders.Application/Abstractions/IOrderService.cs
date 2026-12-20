using VyshMarket.Orders.Application.Models;

namespace VyshMarket.Orders.Application.Abstractions;

public interface IOrderService
{
    Task<OrderDto> CreateAsync(
        string userId,
        decimal amount,
        string description,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<OrderDto>> GetAllAsync(
        string userId,
        int limit,
        int offset,
        CancellationToken cancellationToken);
    Task<OrderDto?> GetByIdAsync(Guid orderId, string userId, CancellationToken cancellationToken);
}
