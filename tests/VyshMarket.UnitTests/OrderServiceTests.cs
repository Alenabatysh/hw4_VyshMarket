using System.Text.Json;
using VyshMarket.Contracts;
using VyshMarket.Orders.Application.Abstractions;
using VyshMarket.Orders.Application.Services;
using VyshMarket.Orders.Domain;
using Xunit;

namespace VyshMarket.UnitTests;

public sealed class OrderServiceTests
{
    [Fact]
    public async Task CreateAsyncPersistsOrderAndOutboxMessageTogether()
    {
        var repository = new FakeOrdersRepository();
        var service = new OrderService(repository);

        var result = await service.CreateAsync(
            "student-1",
            125.50m,
            "Термокружка",
            CancellationToken.None);

        Assert.Equal(1, repository.SaveChangesCalls);
        var storedOrder = Assert.IsType<Order>(repository.Order);
        var outboxMessage = Assert.IsType<OutboxMessageDraft>(repository.OutboxMessage);

        Assert.Equal(storedOrder.Id, result.Id);
        Assert.NotEqual(Guid.Empty, outboxMessage.Id);
        Assert.Equal(MessagingConstants.PaymentRequestedRoutingKey, outboxMessage.RoutingKey);

        var paymentRequested = JsonSerializer.Deserialize<PaymentRequestedEvent>(
            outboxMessage.Payload,
            JsonDefaults.Options);

        Assert.NotNull(paymentRequested);
        Assert.Equal(storedOrder.Id, paymentRequested.OrderId);
        Assert.Equal(result.UserId, paymentRequested.UserId);
        Assert.Equal(result.Amount, paymentRequested.Amount);
        Assert.Equal(result.Description, paymentRequested.Description);
        Assert.Equal(outboxMessage.Id, paymentRequested.MessageId);
    }

    [Fact]
    public async Task CreateAsyncReturnsOrderInNewState()
    {
        var service = new OrderService(new FakeOrdersRepository());

        var result = await service.CreateAsync(
            "student-1",
            10m,
            "Тест",
            CancellationToken.None);

        Assert.Equal("NEW", result.Status);
    }

    [Fact]
    public async Task GetAllAsyncPassesPaginationToRepository()
    {
        var repository = new FakeOrdersRepository();
        var service = new OrderService(repository);

        await service.GetAllAsync("student-1", 25, 50, CancellationToken.None);

        Assert.Equal(25, repository.LastLimit);
        Assert.Equal(50, repository.LastOffset);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(101, 0)]
    [InlineData(10, -1)]
    [InlineData(10, 1_000_001)]
    public async Task GetAllAsyncRejectsInvalidPagination(int limit, int offset)
    {
        var service = new OrderService(new FakeOrdersRepository());

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            service.GetAllAsync("student-1", limit, offset, CancellationToken.None));
    }

    private sealed class FakeOrdersRepository : IOrdersRepository
    {
        public Order? Order { get; private set; }
        public OutboxMessageDraft? OutboxMessage { get; private set; }
        public int SaveChangesCalls { get; private set; }

        public Task AddAsync(Order order, CancellationToken cancellationToken)
        {
            Order = order;
            return Task.CompletedTask;
        }

        public Task AddOutboxMessageAsync(OutboxMessageDraft message, CancellationToken cancellationToken)
        {
            OutboxMessage = message;
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            SaveChangesCalls++;
            return Task.CompletedTask;
        }

        public int LastLimit { get; private set; }
        public int LastOffset { get; private set; }

        public Task<IReadOnlyList<Order>> GetByUserIdAsync(
            string userId,
            int limit,
            int offset,
            CancellationToken cancellationToken)
        {
            LastLimit = limit;
            LastOffset = offset;
            var order = Order;
            IReadOnlyList<Order> orders = order is not null && order.UserId == userId
                ? new[] { order }.Skip(offset).Take(limit).ToArray()
                : Array.Empty<Order>();
            return Task.FromResult(orders);
        }

        public Task<Order?> GetByIdAsync(Guid orderId, string userId, CancellationToken cancellationToken)
        {
            var order = Order;
            var result = order is not null && order.Id == orderId && order.UserId == userId
                ? order
                : null;
            return Task.FromResult(result);
        }
    }
}
