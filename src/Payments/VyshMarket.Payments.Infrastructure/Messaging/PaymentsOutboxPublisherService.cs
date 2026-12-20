using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using VyshMarket.Contracts;
using VyshMarket.Messaging;
using VyshMarket.Payments.Infrastructure.Persistence;

namespace VyshMarket.Payments.Infrastructure.Messaging;

public sealed class PaymentsOutboxPublisherService(
    IServiceScopeFactory scopeFactory,
    RabbitMqClientFactory rabbitMq,
    ILogger<PaymentsOutboxPublisherService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await rabbitMq.CreateConnectionAsync(
                    "vyshmarket-payments-outbox",
                    stoppingToken);
                await using var channel = await RabbitMqClientFactory.CreateConfirmedPublisherChannelAsync(
                    connection,
                    stoppingToken);
                await RabbitMqTopology.DeclareConsumerQueueAsync(
                    channel,
                    MessagingConstants.PaymentResultQueue,
                    MessagingConstants.PaymentResultRoutingKey,
                    MessagingConstants.PaymentResultDeadQueue,
                    MessagingConstants.PaymentResultDeadRoutingKey,
                    stoppingToken);

                logger.LogInformation("Payments Outbox publisher connected to RabbitMQ.");
                await PublishLoopAsync(channel, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Payments Outbox publisher connection failed. Retrying shortly.");
                await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
            }
        }
    }

    private async Task PublishLoopAsync(IChannel channel, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<PaymentsDbContext>();
            var now = DateTime.UtcNow;
            var messages = await dbContext.OutboxMessages
                .Where(x => x.PublishedAtUtc == null && (x.NextAttemptAtUtc == null || x.NextAttemptAtUtc <= now))
                .OrderBy(x => x.CreatedAtUtc)
                .Take(50)
                .ToListAsync(cancellationToken);

            if (messages.Count == 0)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken);
                continue;
            }

            foreach (var message in messages)
            {
                try
                {
                    var properties = new BasicProperties
                    {
                        Persistent = true,
                        ContentType = "application/json",
                        MessageId = message.Id.ToString(),
                        Type = message.EventType
                    };
                    await channel.BasicPublishAsync(
                        exchange: MessagingConstants.Exchange,
                        routingKey: message.RoutingKey,
                        mandatory: true,
                        basicProperties: properties,
                        body: Encoding.UTF8.GetBytes(message.Payload),
                        cancellationToken: cancellationToken);

                    message.MarkPublished(DateTime.UtcNow);
                    await dbContext.SaveChangesAsync(cancellationToken);
                    logger.LogDebug("Published payment outbox message {MessageId}.", message.Id);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    message.RegisterFailure(exception.Message, DateTime.UtcNow);
                    await dbContext.SaveChangesAsync(cancellationToken);
                    logger.LogWarning(
                        exception,
                        "Unable to publish outbox message {MessageId}; retry scheduled.",
                        message.Id);

                    if (!channel.IsOpen)
                    {
                        throw;
                    }
                }
            }
        }
    }
}
