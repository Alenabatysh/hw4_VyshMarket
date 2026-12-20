using System.Text.Json;
using VyshMarket.Contracts;
using VyshMarket.Orders.Application.Abstractions;
using VyshMarket.Orders.Application.Models;
using VyshMarket.Orders.Domain;

namespace VyshMarket.Orders.Application.Services;

public sealed class OrderService(IOrdersRepository repository) : IOrderService
{
    public async Task<OrderDto> CreateAsync(
        string userId,
        decimal amount,
        string description,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var order = Order.Create(userId, amount, description, now);
        var messageId = Guid.NewGuid();
        var paymentRequested = new PaymentRequestedEvent(
            messageId,
            order.Id,
            order.UserId,
            order.Amount,
            order.Description,
            now);

        await repository.AddAsync(order, cancellationToken);
        await repository.AddOutboxMessageAsync(
            new OutboxMessageDraft(
                messageId,
                nameof(PaymentRequestedEvent),
                MessagingConstants.PaymentRequestedRoutingKey,
                JsonSerializer.Serialize(paymentRequested, JsonDefaults.Options),
                now),
            cancellationToken);

        await repository.SaveChangesAsync(cancellationToken);
        return Map(order);
    }

    public async Task<IReadOnlyList<OrderDto>> GetAllAsync(
        string userId,
        int limit,
        int offset,
        CancellationToken cancellationToken)
    {
        if (!OrderPagination.IsValid(limit, offset))
        {
            throw new ArgumentOutOfRangeException(
                nameof(limit),
                "Pagination parameters are outside the allowed range.");
        }

        var orders = await repository.GetByUserIdAsync(userId, limit, offset, cancellationToken);
        return orders.Select(Map).ToArray();
    }

    public async Task<OrderDto?> GetByIdAsync(Guid orderId, string userId, CancellationToken cancellationToken)
    {
        var order = await repository.GetByIdAsync(orderId, userId, cancellationToken);
        return order is null ? null : Map(order);
    }

    private static OrderDto Map(Order order) => new(
        order.Id,
        order.UserId,
        order.Amount,
        order.Description,
        order.Status.ToString().ToUpperInvariant(),
        order.CreatedAtUtc,
        order.UpdatedAtUtc);
}
