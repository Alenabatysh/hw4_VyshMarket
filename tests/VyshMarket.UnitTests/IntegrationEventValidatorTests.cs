using VyshMarket.Contracts;
using Xunit;

namespace VyshMarket.UnitTests;

public sealed class IntegrationEventValidatorTests
{
    [Fact]
    public void PayloadSizeAcceptsConfiguredMaximum()
    {
        IntegrationEventValidator.ValidatePayloadSize(IntegrationEventValidator.MaximumPayloadSizeBytes);
    }

    [Fact]
    public void PayloadSizeRejectsValuesAboveConfiguredMaximum()
    {
        Assert.Throws<InvalidIntegrationMessageException>(() =>
            IntegrationEventValidator.ValidatePayloadSize(
                IntegrationEventValidator.MaximumPayloadSizeBytes + 1));
    }

    [Fact]
    public void PaymentRequestedEventAcceptsValidPayload()
    {
        var message = new PaymentRequestedEvent(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "student-1",
            100m,
            "Термокружка",
            DateTime.UtcNow);

        IntegrationEventValidator.Validate(message);
    }

    [Fact]
    public void PaymentRequestedEventAcceptsMaximumDescriptionLengthAndUserIdLength()
    {
        var message = new PaymentRequestedEvent(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new string('u', IntegrationEventValidator.MaximumUserIdLength),
            IntegrationEventValidator.MaximumAmount,
            new string('d', IntegrationEventValidator.MaximumDescriptionLength),
            DateTime.UtcNow);

        IntegrationEventValidator.Validate(message);
    }

    [Fact]
    public void PaymentRequestedEventRejectsUserIdLongerThanMaximum()
    {
        var message = new PaymentRequestedEvent(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new string('u', IntegrationEventValidator.MaximumUserIdLength + 1),
            1m,
            "Заказ",
            DateTime.UtcNow);

        Assert.Throws<InvalidIntegrationMessageException>(() => IntegrationEventValidator.Validate(message));
    }

    [Fact]
    public void PaymentRequestedEventRejectsDescriptionLongerThanMaximum()
    {
        var message = new PaymentRequestedEvent(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "student-1",
            1m,
            new string('d', IntegrationEventValidator.MaximumDescriptionLength + 1),
            DateTime.UtcNow);

        Assert.Throws<InvalidIntegrationMessageException>(() => IntegrationEventValidator.Validate(message));
    }

    [Fact]
    public void PaymentRequestedEventRejectsAmountWithMoreThanTwoDecimalPlaces()
    {
        var message = new PaymentRequestedEvent(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "student-1",
            100.001m,
            "Термокружка",
            DateTime.UtcNow);

        Assert.Throws<InvalidIntegrationMessageException>(() => IntegrationEventValidator.Validate(message));
    }

    [Fact]
    public void PaymentRequestedEventRejectsAmountAboveMaximum()
    {
        var message = new PaymentRequestedEvent(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "student-1",
            IntegrationEventValidator.MaximumAmount + 0.01m,
            "Термокружка",
            DateTime.UtcNow);

        Assert.Throws<InvalidIntegrationMessageException>(() => IntegrationEventValidator.Validate(message));
    }

    [Fact]
    public void PaymentRequestedEventRejectsDescriptionWithControlCharacters()
    {
        var message = new PaymentRequestedEvent(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "student-1",
            100m,
            "Тест\nзаказ",
            DateTime.UtcNow);

        Assert.Throws<InvalidIntegrationMessageException>(() => IntegrationEventValidator.Validate(message));
    }

    [Fact]
    public void PaymentRequestedEventRejectsNonUtcTimestamp()
    {
        var message = new PaymentRequestedEvent(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "student-1",
            100m,
            "Термокружка",
            DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Local));

        Assert.Throws<InvalidIntegrationMessageException>(() => IntegrationEventValidator.Validate(message));
    }

    [Fact]
    public void PaymentResultEventRequiresFailureReasonWhenFailed()
    {
        var message = new PaymentResultEvent(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "student-1",
            100m,
            PaymentOutcome.Failed,
            null,
            DateTime.UtcNow);

        Assert.Throws<InvalidIntegrationMessageException>(() => IntegrationEventValidator.Validate(message));
    }

    [Fact]
    public void PaymentResultEventRejectsUnknownOutcome()
    {
        var message = new PaymentResultEvent(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "student-1",
            100m,
            (PaymentOutcome)999,
            null,
            DateTime.UtcNow);

        Assert.Throws<InvalidIntegrationMessageException>(() => IntegrationEventValidator.Validate(message));
    }

    [Fact]
    public void PaymentResultEventRejectsFailureReasonWithControlCharacters()
    {
        var message = new PaymentResultEvent(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "student-1",
            100m,
            PaymentOutcome.Failed,
            "INVALID\nREASON",
            DateTime.UtcNow);

        Assert.Throws<InvalidIntegrationMessageException>(() => IntegrationEventValidator.Validate(message));
    }

    [Fact]
    public void PaymentResultEventAcceptsSuccessfulPayload()
    {
        var message = new PaymentResultEvent(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "student-1",
            100m,
            PaymentOutcome.Succeeded,
            null,
            DateTime.UtcNow);

        IntegrationEventValidator.Validate(message);
    }
}
