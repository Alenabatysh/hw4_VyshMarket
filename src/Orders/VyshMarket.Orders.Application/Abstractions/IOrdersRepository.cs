using VyshMarket.Orders.Domain;

namespace VyshMarket.Orders.Application.Abstractions;

public sealed record OutboxMessageDraft(
    Guid Id,
    string EventType,
    string RoutingKey,
    string Payload,
    DateTime CreatedAtUtc);

public interface IOrdersRepository
{
    Task AddAsync(Order order, CancellationToken cancellationToken);
    Task AddOutboxMessageAsync(OutboxMessageDraft message, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<Order>> GetByUserIdAsync(
        string userId,
        int limit,
        int offset,
        CancellationToken cancellationToken);
    Task<Order?> GetByIdAsync(Guid orderId, string userId, CancellationToken cancellationToken);
}
