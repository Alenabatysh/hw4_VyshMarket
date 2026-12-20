using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using VyshMarket.Contracts;
using VyshMarket.Payments.Application.Abstractions;
using VyshMarket.Payments.Domain;
using VyshMarket.Payments.Infrastructure.Persistence;

namespace VyshMarket.Payments.Infrastructure.Processing;

public sealed class PaymentMessageProcessor(
    PaymentsDbContext dbContext,
    ILogger<PaymentMessageProcessor> logger) : IPaymentMessageProcessor
{
    public async Task ProcessAsync(PaymentRequestedEvent message, CancellationToken cancellationToken)
    {
        IntegrationEventValidator.Validate(message);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        if (await dbContext.InboxMessages.AnyAsync(x => x.MessageId == message.MessageId, cancellationToken))
        {
            logger.LogInformation("Duplicate payment request {MessageId} ignored by Inbox.", message.MessageId);
            await transaction.CommitAsync(cancellationToken);
            return;
        }

        var existingPayment = await dbContext.PaymentTransactions
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.OrderId == message.OrderId, cancellationToken);

        if (existingPayment is not null)
        {
            if (existingPayment.UserId != message.UserId || existingPayment.Amount != message.Amount)
            {
                throw new InvalidIntegrationMessageException(
                    "A payment request conflicts with the existing transaction for this order.");
            }

            dbContext.InboxMessages.Add(InboxMessage.Create(
                message.MessageId,
                nameof(PaymentRequestedEvent),
                DateTime.UtcNow));
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            logger.LogInformation(
                "Order {OrderId} already has payment transaction {PaymentId}; no second debit.",
                message.OrderId,
                existingPayment.Id);
            return;
        }

        var now = DateTime.UtcNow;
        var affected = await dbContext.Accounts
            .Where(x => x.UserId == message.UserId && x.Balance >= message.Amount)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.Balance, x => x.Balance - message.Amount)
                .SetProperty(x => x.UpdatedAtUtc, now), cancellationToken);

        var paymentStatus = affected == 1 ? PaymentStatus.Succeeded : PaymentStatus.Failed;
        string? failureReason = null;

        if (paymentStatus == PaymentStatus.Failed)
        {
            var accountExists = await dbContext.Accounts
                .AsNoTracking()
                .AnyAsync(x => x.UserId == message.UserId, cancellationToken);
            failureReason = accountExists ? "INSUFFICIENT_FUNDS" : "ACCOUNT_NOT_FOUND";
        }

        var payment = PaymentTransaction.Complete(
            message.OrderId,
            message.UserId,
            message.Amount,
            paymentStatus,
            failureReason,
            now);
        dbContext.PaymentTransactions.Add(payment);
        dbContext.InboxMessages.Add(InboxMessage.Create(message.MessageId, nameof(PaymentRequestedEvent), now));

        var resultEvent = new PaymentResultEvent(
            Guid.NewGuid(),
            message.OrderId,
            message.UserId,
            message.Amount,
            paymentStatus == PaymentStatus.Succeeded ? PaymentOutcome.Succeeded : PaymentOutcome.Failed,
            failureReason,
            now);

        dbContext.OutboxMessages.Add(OutboxMessage.Create(
            resultEvent.MessageId,
            nameof(PaymentResultEvent),
            MessagingConstants.PaymentResultRoutingKey,
            JsonSerializer.Serialize(resultEvent, JsonDefaults.Options),
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation("Payment for order {OrderId} completed with {Status}.", message.OrderId, paymentStatus);
    }
}
