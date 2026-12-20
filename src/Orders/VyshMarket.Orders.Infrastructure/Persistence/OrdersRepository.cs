using Microsoft.EntityFrameworkCore;
using VyshMarket.Orders.Application.Abstractions;
using VyshMarket.Orders.Domain;

namespace VyshMarket.Orders.Infrastructure.Persistence;

public sealed class OrdersRepository(OrdersDbContext dbContext) : IOrdersRepository
{
    public Task AddAsync(Order order, CancellationToken cancellationToken)
    {
        dbContext.Orders.Add(order);
        return Task.CompletedTask;
    }

    public Task AddOutboxMessageAsync(OutboxMessageDraft message, CancellationToken cancellationToken)
    {
        dbContext.OutboxMessages.Add(OutboxMessage.Create(
            message.Id,
            message.EventType,
            message.RoutingKey,
            message.Payload,
            message.CreatedAtUtc));
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => dbContext.SaveChangesAsync(cancellationToken);

    public async Task<IReadOnlyList<Order>> GetByUserIdAsync(
        string userId,
        int limit,
        int offset,
        CancellationToken cancellationToken) =>
        await dbContext.Orders.AsNoTracking()
            .Where(x => x.UserId == userId)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .Skip(offset)
            .Take(limit)
            .ToListAsync(cancellationToken);

    public Task<Order?> GetByIdAsync(Guid orderId, string userId, CancellationToken cancellationToken) =>
        dbContext.Orders.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == orderId && x.UserId == userId, cancellationToken);
}
