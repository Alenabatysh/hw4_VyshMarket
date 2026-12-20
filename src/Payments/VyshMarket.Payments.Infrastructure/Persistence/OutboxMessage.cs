namespace VyshMarket.Payments.Infrastructure.Persistence;

public sealed class OutboxMessage
{
    private OutboxMessage()
    {
    }

    public Guid Id { get; private set; }
    public string EventType { get; private set; } = string.Empty;
    public string RoutingKey { get; private set; } = string.Empty;
    public string Payload { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? PublishedAtUtc { get; private set; }
    public DateTime? NextAttemptAtUtc { get; private set; }
    public int Attempts { get; private set; }
    public string? LastError { get; private set; }

    public static OutboxMessage Create(
        Guid id,
        string eventType,
        string routingKey,
        string payload,
        DateTime createdAtUtc) => new()
    {
        Id = id,
        EventType = eventType,
        RoutingKey = routingKey,
        Payload = payload,
        CreatedAtUtc = createdAtUtc
    };

    public void MarkPublished(DateTime nowUtc)
    {
        PublishedAtUtc = nowUtc;
        LastError = null;
        NextAttemptAtUtc = null;
    }

    public void RegisterFailure(string error, DateTime nowUtc)
    {
        PublishedAtUtc = null;
        Attempts++;
        var seconds = Math.Min(60, Math.Pow(2, Math.Min(Attempts, 6)));
        NextAttemptAtUtc = nowUtc.AddSeconds(seconds);
        LastError = error.Length <= 1000 ? error : error[..1000];
    }
}
