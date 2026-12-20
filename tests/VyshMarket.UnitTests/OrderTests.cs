using VyshMarket.Orders.Domain;
using Xunit;

namespace VyshMarket.UnitTests;

public sealed class OrderTests
{
    [Fact]
    public void NewOrderStartsInNewState()
    {
        var order = CreateOrder();

        Assert.Equal(OrderStatus.New, order.Status);
        Assert.Null(order.UpdatedAtUtc);
    }

    [Fact]
    public void OrderNormalizesUserIdAndDescription()
    {
        var order = Order.Create("  student-1  ", 250m, "  Термокружка  ", DateTime.UtcNow);

        Assert.Equal("student-1", order.UserId);
        Assert.Equal("Термокружка", order.Description);
    }

    [Fact]
    public void OrderAcceptsMinimumAmount()
    {
        var order = Order.Create("student-1", 0.01m, "Минимальный заказ", DateTime.UtcNow);

        Assert.Equal(0.01m, order.Amount);
    }

    [Fact]
    public void OrderAcceptsMaximumAmount()
    {
        var order = Order.Create(
            "student-1",
            Order.MaximumAmount,
            "Максимальный заказ",
            DateTime.UtcNow);

        Assert.Equal(Order.MaximumAmount, order.Amount);
    }

    [Theory]
    [MemberData(nameof(InvalidAmounts))]
    public void OrderRejectsInvalidAmount(decimal amount)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Order.Create("student-1", amount, "Тест", DateTime.UtcNow));
    }

    [Fact]
    public void OrderAcceptsAmountWithTrailingZeroesBeyondTwoDecimalPlaces()
    {
        var order = Order.Create("student-1", 12.3400m, "Тест", DateTime.UtcNow);

        Assert.Equal(12.34m, order.Amount);
    }

    [Fact]
    public void OrderAcceptsDescriptionOfExactly250Characters()
    {
        var description = new string('x', Order.MaximumDescriptionLength);
        var order = Order.Create("student-1", 1m, description, DateTime.UtcNow);

        Assert.Equal(Order.MaximumDescriptionLength, order.Description.Length);
    }

    [Fact]
    public void OrderRejectsDescriptionLongerThan250Characters()
    {
        var description = new string('x', Order.MaximumDescriptionLength + 1);

        Assert.Throws<ArgumentException>(() =>
            Order.Create("student-1", 1m, description, DateTime.UtcNow));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t")]
    public void OrderRejectsEmptyDescription(string description)
    {
        Assert.Throws<ArgumentException>(() =>
            Order.Create("student-1", 1m, description, DateTime.UtcNow));
    }

    [Fact]
    public void OrderRejectsDescriptionWithControlCharacters()
    {
        Assert.Throws<ArgumentException>(() =>
            Order.Create("student-1", 1m, "Тест\nзаказ", DateTime.UtcNow));
    }

    [Fact]
    public void OrderRejectsDefaultCreationTimestamp()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Order.Create("student-1", 1m, "Тест", default));
    }

    [Fact]
    public void OrderAcceptsUserIdOfExactly128Characters()
    {
        var userId = new string('u', Order.MaximumUserIdLength);
        var order = Order.Create(userId, 1m, "Тест", DateTime.UtcNow);

        Assert.Equal(Order.MaximumUserIdLength, order.UserId.Length);
    }

    [Fact]
    public void OrderRejectsUserIdLongerThan128Characters()
    {
        var userId = new string('u', Order.MaximumUserIdLength + 1);

        Assert.Throws<ArgumentException>(() =>
            Order.Create(userId, 1m, "Тест", DateTime.UtcNow));
    }

    [Fact]
    public void OrderRejectsControlCharactersInUserId()
    {
        Assert.Throws<ArgumentException>(() =>
            Order.Create("student\n1", 1m, "Тест", DateTime.UtcNow));
    }

    [Fact]
    public void SuccessfulPaymentMovesOrderToFinished()
    {
        var order = CreateOrder();
        var changed = order.ApplyPaymentResult(true, DateTime.UtcNow.AddSeconds(1));

        Assert.True(changed);
        Assert.Equal(OrderStatus.Finished, order.Status);
    }

    [Fact]
    public void FailedPaymentMovesOrderToCancelled()
    {
        var order = CreateOrder();
        var changed = order.ApplyPaymentResult(false, DateTime.UtcNow.AddSeconds(1));

        Assert.True(changed);
        Assert.Equal(OrderStatus.Cancelled, order.Status);
    }

    [Fact]
    public void TerminalOrderCannotBeTransitionedAgain()
    {
        var order = CreateOrder();
        order.ApplyPaymentResult(true, DateTime.UtcNow.AddSeconds(1));
        var changed = order.ApplyPaymentResult(false, DateTime.UtcNow.AddSeconds(2));

        Assert.False(changed);
        Assert.Equal(OrderStatus.Finished, order.Status);
    }

    [Fact]
    public void OrderRejectsPaymentResultBeforeCreation()
    {
        var createdAt = DateTime.UtcNow;
        var order = Order.Create("student-1", 250m, "Тест", createdAt);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            order.ApplyPaymentResult(true, createdAt.AddTicks(-1)));
    }

    public static IEnumerable<object[]> InvalidAmounts()
    {
        yield return [0m];
        yield return [-0.01m];
        yield return [0.001m];
        yield return [12.345m];
        yield return [Order.MaximumAmount + 0.01m];
    }

    private static Order CreateOrder() =>
        Order.Create("student-1", 250m, "Термокружка", DateTime.UtcNow);
}
