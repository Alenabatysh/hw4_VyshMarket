using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using VyshMarket.Orders.Domain;
using VyshMarket.Orders.Infrastructure.Persistence;
using VyshMarket.Payments.Domain;
using VyshMarket.Payments.Infrastructure.Persistence;
using PaymentsInboxMessage = VyshMarket.Payments.Infrastructure.Persistence.InboxMessage;
using Xunit;

namespace VyshMarket.UnitTests;

public sealed class PersistenceModelTests
{
    [Fact]
    public void PaymentTransactionsHaveUniqueOrderIdIndex()
    {
        using var dbContext = CreatePaymentsDbContext();
        var entityType = dbContext.Model.FindEntityType(typeof(PaymentTransaction));

        Assert.NotNull(entityType);
        var orderIdIndex = Assert.Single(entityType.GetIndexes().Where(index =>
            index.Properties.Count == 1 && index.Properties[0].Name == nameof(PaymentTransaction.OrderId)));
        Assert.True(orderIdIndex.IsUnique);
    }

    [Fact]
    public void PaymentsInboxUsesMessageIdAsPrimaryKey()
    {
        using var dbContext = CreatePaymentsDbContext();
        var entityType = dbContext.Model.FindEntityType(typeof(PaymentsInboxMessage));

        Assert.NotNull(entityType);
        var primaryKey = entityType.FindPrimaryKey();
        Assert.NotNull(primaryKey);
        Assert.Equal(
            nameof(PaymentsInboxMessage.MessageId),
            primaryKey.Properties.Single().Name);
    }

    [Fact]
    public void PaymentsModelContainsBalanceAndPaymentConstraints()
    {
        using var dbContext = CreatePaymentsDbContext();
        var model = dbContext.GetService<IDesignTimeModel>().Model;
        var account = model.FindEntityType(typeof(Account));
        var payment = model.FindEntityType(typeof(PaymentTransaction));

        Assert.NotNull(account);
        Assert.NotNull(payment);
        Assert.Contains(
            account.GetCheckConstraints(),
            constraint => constraint.Name == "ck_accounts_balance_nonnegative");
        Assert.Contains(
            payment.GetCheckConstraints(),
            constraint => constraint.Name == "ck_payment_transactions_amount_range");
        Assert.Contains(
            payment.GetCheckConstraints(),
            constraint => constraint.Name == "ck_payment_transactions_status_failure_reason");
    }

    [Fact]
    public void OrdersUseUpdatedAtAsConcurrencyToken()
    {
        using var dbContext = CreateOrdersDbContext();
        var entityType = dbContext.Model.FindEntityType(typeof(Order));

        Assert.NotNull(entityType);
        var updatedAt = entityType.FindProperty(nameof(Order.UpdatedAtUtc));
        Assert.NotNull(updatedAt);
        Assert.True(updatedAt.IsConcurrencyToken);
    }

    [Fact]
    public void OrdersModelContainsAmountAndStatusConstraints()
    {
        using var dbContext = CreateOrdersDbContext();
        var model = dbContext.GetService<IDesignTimeModel>().Model;
        var entityType = model.FindEntityType(typeof(Order));

        Assert.NotNull(entityType);
        Assert.Contains(entityType.GetCheckConstraints(), constraint => constraint.Name == "ck_orders_amount_range");
        Assert.Contains(entityType.GetCheckConstraints(), constraint => constraint.Name == "ck_orders_status_valid");
    }

    private static PaymentsDbContext CreatePaymentsDbContext()
    {
        var options = new DbContextOptionsBuilder<PaymentsDbContext>()
            .UseNpgsql("Host=localhost;Database=payments_db;Username=vyshmarket;Password=local")
            .Options;
        return new PaymentsDbContext(options);
    }

    private static OrdersDbContext CreateOrdersDbContext()
    {
        var options = new DbContextOptionsBuilder<OrdersDbContext>()
            .UseNpgsql("Host=localhost;Database=orders_db;Username=vyshmarket;Password=local")
            .Options;
        return new OrdersDbContext(options);
    }
}
