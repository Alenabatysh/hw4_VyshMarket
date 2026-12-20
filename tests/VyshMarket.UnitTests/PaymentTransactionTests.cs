using VyshMarket.Payments.Domain;
using Xunit;

namespace VyshMarket.UnitTests;

public sealed class PaymentTransactionTests
{
    [Fact]
    public void PaymentTransactionKeepsOrderAndAmount()
    {
        var orderId = Guid.NewGuid();
        var payment = PaymentTransaction.Complete(
            orderId,
            "student-1",
            150m,
            PaymentStatus.Succeeded,
            null,
            DateTime.UtcNow);

        Assert.Equal(orderId, payment.OrderId);
        Assert.Equal(150m, payment.Amount);
        Assert.Equal(PaymentStatus.Succeeded, payment.Status);
    }

    [Fact]
    public void FailedPaymentStoresReason()
    {
        var payment = PaymentTransaction.Complete(
            Guid.NewGuid(),
            "student-1",
            150m,
            PaymentStatus.Failed,
            "INSUFFICIENT_FUNDS",
            DateTime.UtcNow);

        Assert.Equal(PaymentStatus.Failed, payment.Status);
        Assert.Equal("INSUFFICIENT_FUNDS", payment.FailureReason);
    }

    [Fact]
    public void PaymentTransactionAcceptsMinimumAmount()
    {
        var payment = PaymentTransaction.Complete(
            Guid.NewGuid(),
            "student-1",
            0.01m,
            PaymentStatus.Succeeded,
            null,
            DateTime.UtcNow);

        Assert.Equal(0.01m, payment.Amount);
    }

    [Fact]
    public void PaymentTransactionAcceptsMaximumAmount()
    {
        var payment = PaymentTransaction.Complete(
            Guid.NewGuid(),
            "student-1",
            PaymentTransaction.MaximumAmount,
            PaymentStatus.Succeeded,
            null,
            DateTime.UtcNow);

        Assert.Equal(PaymentTransaction.MaximumAmount, payment.Amount);
    }

    [Fact]
    public void PaymentTransactionAcceptsAmountWithTrailingZeroesBeyondTwoDecimalPlaces()
    {
        var payment = PaymentTransaction.Complete(
            Guid.NewGuid(),
            "student-1",
            12.3400m,
            PaymentStatus.Succeeded,
            null,
            DateTime.UtcNow);

        Assert.Equal(12.34m, payment.Amount);
    }

    [Theory]
    [MemberData(nameof(InvalidAmounts))]
    public void PaymentTransactionRejectsInvalidAmount(decimal amount)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            PaymentTransaction.Complete(
                Guid.NewGuid(),
                "student-1",
                amount,
                PaymentStatus.Succeeded,
                null,
                DateTime.UtcNow));
    }

    [Fact]
    public void SuccessfulPaymentRejectsFailureReason()
    {
        Assert.Throws<ArgumentException>(() =>
            PaymentTransaction.Complete(
                Guid.NewGuid(),
                "student-1",
                1m,
                PaymentStatus.Succeeded,
                "INVALID",
                DateTime.UtcNow));
    }

    [Fact]
    public void FailedPaymentRequiresFailureReason()
    {
        Assert.Throws<ArgumentException>(() =>
            PaymentTransaction.Complete(Guid.NewGuid(), "student-1", 1m, PaymentStatus.Failed, null, DateTime.UtcNow));
    }

    [Fact]
    public void PaymentTransactionRejectsFailureReasonWithControlCharacters()
    {
        Assert.Throws<ArgumentException>(() =>
            PaymentTransaction.Complete(
                Guid.NewGuid(),
                "student-1",
                1m,
                PaymentStatus.Failed,
                "INVALID\nREASON",
                DateTime.UtcNow));
    }

    [Fact]
    public void PaymentTransactionRejectsDefaultTimestamp()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            PaymentTransaction.Complete(
                Guid.NewGuid(),
                "student-1",
                1m,
                PaymentStatus.Succeeded,
                null,
                default));
    }

    [Fact]
    public void PaymentTransactionRejectsUserIdLongerThan128Characters()
    {
        var userId = new string('u', 129);

        Assert.Throws<ArgumentException>(() =>
            PaymentTransaction.Complete(
                Guid.NewGuid(),
                userId,
                1m,
                PaymentStatus.Succeeded,
                null,
                DateTime.UtcNow));
    }

    [Fact]
    public void PaymentTransactionRejectsEmptyOrderId()
    {
        Assert.Throws<ArgumentException>(() =>
            PaymentTransaction.Complete(Guid.Empty, "student-1", 1m, PaymentStatus.Succeeded, null, DateTime.UtcNow));
    }

    [Fact]
    public void PaymentTransactionRejectsInvalidStatus()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            PaymentTransaction.Complete(Guid.NewGuid(), "student-1", 1m, (PaymentStatus)999, null, DateTime.UtcNow));
    }

    public static IEnumerable<object[]> InvalidAmounts()
    {
        yield return [0m];
        yield return [-1m];
        yield return [0.001m];
        yield return [1.234m];
        yield return [PaymentTransaction.MaximumAmount + 0.01m];
    }
}
