using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace VyshMarket.Messaging;

public sealed class RabbitMqClientFactory(IOptions<RabbitMqOptions> options)
{
    private readonly RabbitMqOptions _options = options.Value;

    public Task<IConnection> CreateConnectionAsync(string clientName, CancellationToken cancellationToken)
    {
        var factory = new ConnectionFactory
        {
            Uri = new Uri(_options.Uri),
            ClientProvidedName = clientName,
            AutomaticRecoveryEnabled = true,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(5)
        };

        return factory.CreateConnectionAsync(cancellationToken);
    }

    public static Task<IChannel> CreateConfirmedPublisherChannelAsync(
        IConnection connection,
        CancellationToken cancellationToken)
    {
        var channelOptions = new CreateChannelOptions(
            publisherConfirmationsEnabled: true,
            publisherConfirmationTrackingEnabled: true,
            consumerDispatchConcurrency: 1);

        return connection.CreateChannelAsync(channelOptions, cancellationToken);
    }
}
