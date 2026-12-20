using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using VyshMarket.Contracts;
using VyshMarket.Messaging;
using VyshMarket.Orders.Application.Abstractions;

namespace VyshMarket.Orders.Infrastructure.Messaging;

public sealed class PaymentResultConsumerService(
    IServiceScopeFactory scopeFactory,
    RabbitMqClientFactory rabbitMq,
    ILogger<PaymentResultConsumerService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await rabbitMq.CreateConnectionAsync(
                    "vyshmarket-orders-payment-results",
                    stoppingToken);
                await using var channel = await connection.CreateChannelAsync(
                    new CreateChannelOptions(false, false, consumerDispatchConcurrency: 1), stoppingToken);

                await RabbitMqTopology.DeclareConsumerQueueAsync(
                    channel,
                    MessagingConstants.PaymentResultQueue,
                    MessagingConstants.PaymentResultRoutingKey,
                    MessagingConstants.PaymentResultDeadQueue,
                    MessagingConstants.PaymentResultDeadRoutingKey,
                    stoppingToken);
                await channel.BasicQosAsync(0, 1, false, stoppingToken);

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += (_, delivery) => HandleDeliveryAsync(channel, delivery, stoppingToken);
                await channel.BasicConsumeAsync(
                    queue: MessagingConstants.PaymentResultQueue,
                    autoAck: false,
                    consumer: consumer,
                    cancellationToken: stoppingToken);

                logger.LogInformation("Orders service is consuming payment results.");
                await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Payment result consumer stopped. Reconnecting.");
                await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
            }
        }
    }

    private async Task HandleDeliveryAsync(
        IChannel channel,
        BasicDeliverEventArgs delivery,
        CancellationToken cancellationToken)
    {
        PaymentResultEvent message;

        try
        {
            IntegrationEventValidator.ValidatePayloadSize(delivery.Body.Length);
            message = JsonSerializer.Deserialize<PaymentResultEvent>(delivery.Body.ToArray(), JsonDefaults.Options)
                ?? throw new JsonException("Payment result payload is empty.");
            IntegrationEventValidator.Validate(message);
        }
        catch (Exception exception) when (exception is JsonException or InvalidIntegrationMessageException)
        {
            logger.LogWarning(exception, "Invalid payment result was routed to the dead-letter queue.");
            await channel.BasicNackAsync(
                delivery.DeliveryTag,
                multiple: false,
                requeue: false,
                cancellationToken: cancellationToken);
            return;
        }

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var processor = scope.ServiceProvider.GetRequiredService<IOrderPaymentResultProcessor>();
            await processor.ProcessAsync(message, cancellationToken);
            await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, cancellationToken: cancellationToken);
        }
        catch (InvalidIntegrationMessageException exception)
        {
            logger.LogWarning(
                exception,
                "Payment result {MessageId} does not match a stored order and was routed to the dead-letter queue.",
                message.MessageId);
            await channel.BasicNackAsync(
                delivery.DeliveryTag,
                multiple: false,
                requeue: false,
                cancellationToken: cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Could not process payment result {MessageId}; message will be retried.",
                message.MessageId);
            await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
            await channel.BasicNackAsync(
                delivery.DeliveryTag,
                multiple: false,
                requeue: true,
                cancellationToken: cancellationToken);
        }
    }
}
