namespace VyshMarket.Payments.Domain;

public sealed class PaymentTransaction
{
    public const decimal MaximumAmount = 1_000_000_000m;

    private PaymentTransaction()
    {
    }

    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }
    public string UserId { get; private set; } = string.Empty;
    public decimal Amount { get; private set; }
    public PaymentStatus Status { get; private set; }
    public string? FailureReason { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public static PaymentTransaction Complete(
        Guid orderId,
        string userId,
        decimal amount,
        PaymentStatus status,
        string? failureReason,
        DateTime nowUtc)
    {
        if (orderId == Guid.Empty)
        {
            throw new ArgumentException("Order id is required.", nameof(orderId));
        }

        if (amount < 0.01m || amount > MaximumAmount || amount != decimal.Round(amount, 2))
        {
            throw new ArgumentOutOfRangeException(
                nameof(amount),
                "Payment amount must be between 0.01 and 1,000,000,000.00 with at most two decimal places.");
        }

        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        if (failureReason is not null &&
            (string.IsNullOrWhiteSpace(failureReason) ||
             failureReason != failureReason.Trim() ||
             failureReason.Length > 250 ||
             failureReason.Any(char.IsControl)))
        {
            throw new ArgumentException(
                "Failure reason must contain between 1 and 250 printable characters.",
                nameof(failureReason));
        }

        if (nowUtc == default)
        {
            throw new ArgumentOutOfRangeException(nameof(nowUtc), "Timestamp is required.");
        }

        if (status == PaymentStatus.Succeeded && failureReason is not null)
        {
            throw new ArgumentException("A successful payment cannot contain a failure reason.", nameof(failureReason));
        }

        if (status == PaymentStatus.Failed && string.IsNullOrWhiteSpace(failureReason))
        {
            throw new ArgumentException("A failed payment must contain a failure reason.", nameof(failureReason));
        }

        return new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            UserId = Account.NormalizeUserId(userId),
            Amount = amount,
            Status = status,
            FailureReason = failureReason,
            CreatedAtUtc = nowUtc.Kind switch
            {
                DateTimeKind.Utc => nowUtc,
                DateTimeKind.Local => nowUtc.ToUniversalTime(),
                _ => DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc)
            }
        };
    }
}
