namespace VyshMarket.Contracts;

public enum PaymentOutcome
{
    Succeeded = 1,
    Failed = 2
}

public sealed record PaymentRequestedEvent(
    Guid MessageId,
    Guid OrderId,
    string UserId,
    decimal Amount,
    string Description,
    DateTime OccurredAtUtc);

public sealed record PaymentResultEvent(
    Guid MessageId,
    Guid OrderId,
    string UserId,
    decimal Amount,
    PaymentOutcome Outcome,
    string? FailureReason,
    DateTime OccurredAtUtc);
