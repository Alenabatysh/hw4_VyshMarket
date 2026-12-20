using RabbitMQ.Client;
using VyshMarket.Contracts;

namespace VyshMarket.Messaging;

public static class RabbitMqTopology
{
    public static Task DeclareExchangeAsync(IChannel channel, CancellationToken cancellationToken) =>
        channel.ExchangeDeclareAsync(
            exchange: MessagingConstants.Exchange,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

    public static async Task DeclareConsumerQueueAsync(
        IChannel channel,
        string queue,
        string routingKey,
        string deadLetterQueue,
        string deadLetterRoutingKey,
        CancellationToken cancellationToken)
    {
        await DeclareExchangeAsync(channel, cancellationToken);
        await channel.ExchangeDeclareAsync(
            exchange: MessagingConstants.DeadLetterExchange,
            type: ExchangeType.Direct,
            durable: true,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        var arguments = new Dictionary<string, object?>
        {
            ["x-dead-letter-exchange"] = MessagingConstants.DeadLetterExchange,
            ["x-dead-letter-routing-key"] = deadLetterRoutingKey
        };

        await channel.QueueDeclareAsync(
            queue: queue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: arguments,
            cancellationToken: cancellationToken);
        await channel.QueueBindAsync(
            queue,
            MessagingConstants.Exchange,
            routingKey,
            cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
            queue: deadLetterQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);
        await channel.QueueBindAsync(
            deadLetterQueue,
            MessagingConstants.DeadLetterExchange,
            deadLetterRoutingKey,
            cancellationToken: cancellationToken);
    }
}
