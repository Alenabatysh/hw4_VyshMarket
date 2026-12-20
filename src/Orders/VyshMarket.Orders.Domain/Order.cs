namespace VyshMarket.Orders.Domain;

public sealed class Order
{
    public const int MaximumUserIdLength = 128;
    public const int MaximumDescriptionLength = 250;
    public const decimal MaximumAmount = 1_000_000_000m;

    private Order()
    {
    }

    public Guid Id { get; private set; }
    public string UserId { get; private set; } = string.Empty;
    public decimal Amount { get; private set; }
    public string Description { get; private set; } = string.Empty;
    public OrderStatus Status { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }

    public static Order Create(string userId, decimal amount, string description, DateTime nowUtc)
    {
        var normalizedUserId = NormalizeUserId(userId);
        var normalizedDescription = NormalizeDescription(description);

        if (amount < 0.01m || amount > MaximumAmount || amount != decimal.Round(amount, 2))
        {
            throw new ArgumentOutOfRangeException(
                nameof(amount),
                "Order amount must be between 0.01 and 1,000,000,000.00 with at most two decimal places.");
        }

        return new Order
        {
            Id = Guid.NewGuid(),
            UserId = normalizedUserId,
            Amount = amount,
            Description = normalizedDescription,
            Status = OrderStatus.New,
            CreatedAtUtc = NormalizeUtc(nowUtc)
        };
    }

    public bool ApplyPaymentResult(bool succeeded, DateTime nowUtc)
    {
        if (Status != OrderStatus.New)
        {
            return false;
        }

        var normalizedTime = NormalizeUtc(nowUtc);
        if (normalizedTime < CreatedAtUtc)
        {
            throw new ArgumentOutOfRangeException(nameof(nowUtc), "Payment result cannot precede order creation.");
        }

        Status = succeeded ? OrderStatus.Finished : OrderStatus.Cancelled;
        UpdatedAtUtc = normalizedTime;
        return true;
    }

    private static string NormalizeUserId(string userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new ArgumentException("User id is required.", nameof(userId));
        }

        var normalizedUserId = userId.Trim();
        if (normalizedUserId.Length > MaximumUserIdLength || normalizedUserId.Any(char.IsControl))
        {
            throw new ArgumentException("User id must contain between 1 and 128 printable characters.", nameof(userId));
        }

        return normalizedUserId;
    }

    private static string NormalizeDescription(string description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            throw new ArgumentException("Description is required.", nameof(description));
        }

        var normalizedDescription = description.Trim();
        if (normalizedDescription.Length > MaximumDescriptionLength || normalizedDescription.Any(char.IsControl))
        {
            throw new ArgumentException(
                "Description must contain between 1 and 250 printable characters.",
                nameof(description));
        }

        return normalizedDescription;
    }

    private static DateTime NormalizeUtc(DateTime value)
    {
        if (value == default)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Timestamp is required.");
        }

        return value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };
    }
}
