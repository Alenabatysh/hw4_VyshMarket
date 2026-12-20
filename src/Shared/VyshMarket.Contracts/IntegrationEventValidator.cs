namespace VyshMarket.Contracts;

public sealed class InvalidIntegrationMessageException(string message) : Exception(message)
{
}

public static class IntegrationEventValidator
{
    public const int MaximumUserIdLength = 128;
    public const int MaximumDescriptionLength = 250;
    public const decimal MaximumAmount = 1_000_000_000m;
    public const int MaximumPayloadSizeBytes = 16 * 1024;

    public static void ValidatePayloadSize(int payloadSizeBytes)
    {
        if (payloadSizeBytes < 0 || payloadSizeBytes > MaximumPayloadSizeBytes)
        {
            throw new InvalidIntegrationMessageException("Integration event payload exceeds the allowed size.");
        }
    }

    public static void Validate(PaymentRequestedEvent message)
    {
        if (message.MessageId == Guid.Empty || message.OrderId == Guid.Empty)
        {
            throw new InvalidIntegrationMessageException(
                "Payment request contains an empty message or order identifier.");
        }

        ValidateUserId(message.UserId);
        ValidateAmount(message.Amount);

        if (string.IsNullOrWhiteSpace(message.Description) ||
            message.Description != message.Description.Trim() ||
            message.Description.Length > MaximumDescriptionLength ||
            message.Description.Any(char.IsControl))
        {
            throw new InvalidIntegrationMessageException("Payment request contains an invalid description.");
        }

        ValidateTimestamp(message.OccurredAtUtc);
    }

    public static void Validate(PaymentResultEvent message)
    {
        if (message.MessageId == Guid.Empty || message.OrderId == Guid.Empty)
        {
            throw new InvalidIntegrationMessageException(
                "Payment result contains an empty message or order identifier.");
        }

        ValidateUserId(message.UserId);
        ValidateAmount(message.Amount);
        ValidateTimestamp(message.OccurredAtUtc);

        if (!Enum.IsDefined(message.Outcome))
        {
            throw new InvalidIntegrationMessageException("Payment result contains an unknown outcome.");
        }

        if (message.FailureReason is not null &&
            (string.IsNullOrWhiteSpace(message.FailureReason) ||
             message.FailureReason != message.FailureReason.Trim() ||
             message.FailureReason.Length > 250 ||
             message.FailureReason.Any(char.IsControl)))
        {
            throw new InvalidIntegrationMessageException("Payment result contains an invalid failure reason.");
        }

        if (message.Outcome == PaymentOutcome.Failed && string.IsNullOrWhiteSpace(message.FailureReason))
        {
            throw new InvalidIntegrationMessageException("Failed payment result must contain a failure reason.");
        }

        if (message.Outcome == PaymentOutcome.Succeeded && message.FailureReason is not null)
        {
            throw new InvalidIntegrationMessageException("Successful payment result cannot contain a failure reason.");
        }
    }

    public static void ValidateUserId(string userId)
    {
        if (string.IsNullOrWhiteSpace(userId) || userId != userId.Trim() ||
            userId.Length > MaximumUserIdLength || userId.Any(char.IsControl))
        {
            throw new InvalidIntegrationMessageException("Integration event contains an invalid user id.");
        }
    }

    public static void ValidateAmount(decimal amount)
    {
        if (amount < 0.01m || amount > MaximumAmount || amount != decimal.Round(amount, 2))
        {
            throw new InvalidIntegrationMessageException("Integration event contains an invalid amount.");
        }
    }

    private static void ValidateTimestamp(DateTime value)
    {
        if (value == default || value.Kind != DateTimeKind.Utc)
        {
            throw new InvalidIntegrationMessageException(
                "Integration event timestamp must be a non-empty UTC timestamp.");
        }
    }
}
