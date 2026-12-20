using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using VyshMarket.Contracts;
using VyshMarket.Messaging;
using VyshMarket.Payments.Application.Abstractions;

namespace VyshMarket.Payments.Infrastructure.Messaging;

public sealed class PaymentRequestConsumerService(
    IServiceScopeFactory scopeFactory,
    RabbitMqClientFactory rabbitMq,
    ILogger<PaymentRequestConsumerService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await rabbitMq.CreateConnectionAsync(
                    "vyshmarket-payments-payment-requests",
                    stoppingToken);
                await using var channel = await connection.CreateChannelAsync(
                    new CreateChannelOptions(false, false, consumerDispatchConcurrency: 1), stoppingToken);

                await RabbitMqTopology.DeclareConsumerQueueAsync(
                    channel,
                    MessagingConstants.PaymentRequestedQueue,
                    MessagingConstants.PaymentRequestedRoutingKey,
                    MessagingConstants.PaymentRequestedDeadQueue,
                    MessagingConstants.PaymentRequestedDeadRoutingKey,
                    stoppingToken);
                await channel.BasicQosAsync(0, 1, false, stoppingToken);

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += (_, delivery) => HandleDeliveryAsync(channel, delivery, stoppingToken);
                await channel.BasicConsumeAsync(
                    queue: MessagingConstants.PaymentRequestedQueue,
                    autoAck: false,
                    consumer: consumer,
                    cancellationToken: stoppingToken);

                logger.LogInformation("Payments service is consuming payment requests.");
                await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Payment request consumer stopped. Reconnecting.");
                await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
            }
        }
    }

    private async Task HandleDeliveryAsync(
        IChannel channel,
        BasicDeliverEventArgs delivery,
        CancellationToken cancellationToken)
    {
        PaymentRequestedEvent message;

        try
        {
            IntegrationEventValidator.ValidatePayloadSize(delivery.Body.Length);
            message = JsonSerializer.Deserialize<PaymentRequestedEvent>(delivery.Body.ToArray(), JsonDefaults.Options)
                ?? throw new JsonException("Payment request payload is empty.");
            IntegrationEventValidator.Validate(message);
        }
        catch (Exception exception) when (exception is JsonException or InvalidIntegrationMessageException)
        {
            logger.LogWarning(exception, "Invalid payment request was routed to the dead-letter queue.");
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
            var processor = scope.ServiceProvider.GetRequiredService<IPaymentMessageProcessor>();
            await processor.ProcessAsync(message, cancellationToken);
            await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, cancellationToken: cancellationToken);
        }
        catch (InvalidIntegrationMessageException exception)
        {
            logger.LogWarning(
                exception,
                "Payment request {MessageId} conflicts with stored data and was routed to the dead-letter queue.",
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
                "Could not process payment request {MessageId}; message will be retried.",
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
