using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using VyshMarket.Contracts;
using VyshMarket.Orders.Application.Abstractions;
using VyshMarket.Orders.Domain;
using VyshMarket.Orders.Infrastructure.Persistence;

namespace VyshMarket.Orders.Infrastructure.Processing;

public sealed class OrderPaymentResultProcessor(
    OrdersDbContext dbContext,
    ILogger<OrderPaymentResultProcessor> logger) : IOrderPaymentResultProcessor
{
    public async Task ProcessAsync(PaymentResultEvent message, CancellationToken cancellationToken)
    {
        IntegrationEventValidator.Validate(message);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        if (await dbContext.InboxMessages.AnyAsync(x => x.MessageId == message.MessageId, cancellationToken))
        {
            logger.LogInformation("Duplicate payment result {MessageId} ignored.", message.MessageId);
            await transaction.CommitAsync(cancellationToken);
            return;
        }

        var order = await dbContext.Orders
            .SingleOrDefaultAsync(x => x.Id == message.OrderId && x.UserId == message.UserId, cancellationToken);

        if (order is null)
        {
            throw new InvalidIntegrationMessageException("Payment result references an unknown order or user.");
        }

        if (order.Amount != message.Amount || message.OccurredAtUtc < order.CreatedAtUtc)
        {
            throw new InvalidIntegrationMessageException("Payment result does not match the stored order.");
        }

        var expectedStatus = message.Outcome == PaymentOutcome.Succeeded
            ? OrderStatus.Finished
            : OrderStatus.Cancelled;

        if (order.Status != OrderStatus.New)
        {
            if (order.Status != expectedStatus)
            {
                throw new InvalidIntegrationMessageException(
                    "Payment result conflicts with the terminal status of the order.");
            }

            dbContext.InboxMessages.Add(InboxMessage.Create(
                message.MessageId,
                nameof(PaymentResultEvent),
                DateTime.UtcNow));
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            logger.LogInformation(
                "Equivalent payment result for completed order {OrderId} was ignored.",
                message.OrderId);
            return;
        }

        dbContext.InboxMessages.Add(InboxMessage.Create(
            message.MessageId,
            nameof(PaymentResultEvent),
            DateTime.UtcNow));

        order.ApplyPaymentResult(message.Outcome == PaymentOutcome.Succeeded, message.OccurredAtUtc);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            await transaction.RollbackAsync(cancellationToken);
            logger.LogInformation("Concurrent duplicate payment result {MessageId} ignored.", message.MessageId);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private static bool IsUniqueViolation(Exception exception) =>
        exception is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } ||
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
