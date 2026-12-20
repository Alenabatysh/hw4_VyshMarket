namespace VyshMarket.Payments.Domain;

public sealed class Account
{
    public const int MaximumUserIdLength = 128;
    public const decimal MaximumBalance = 9_999_999_999_999_999.99m;

    private Account()
    {
    }

    public Guid Id { get; private set; }
    public string UserId { get; private set; } = string.Empty;
    public decimal Balance { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public static Account Create(string userId, DateTime nowUtc)
    {
        var normalizedUserId = NormalizeUserId(userId);
        var normalizedTime = NormalizeUtc(nowUtc);

        return new Account
        {
            Id = Guid.NewGuid(),
            UserId = normalizedUserId,
            Balance = 0m,
            CreatedAtUtc = normalizedTime,
            UpdatedAtUtc = normalizedTime
        };
    }

    public static string NormalizeUserId(string userId)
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
