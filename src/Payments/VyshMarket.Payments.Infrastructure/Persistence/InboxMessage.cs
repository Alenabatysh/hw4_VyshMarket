namespace VyshMarket.Payments.Infrastructure.Persistence;

public sealed class InboxMessage
{
    private InboxMessage()
    {
    }
    public Guid MessageId { get; private set; }
    public string EventType { get; private set; } = string.Empty;
    public DateTime ProcessedAtUtc { get; private set; }

    public static InboxMessage Create(Guid messageId, string eventType, DateTime processedAtUtc) => new()
    {
        MessageId = messageId,
        EventType = eventType,
        ProcessedAtUtc = processedAtUtc
    };
}
