using VyshMarket.Contracts;

namespace VyshMarket.Payments.Application.Abstractions;

public interface IPaymentMessageProcessor
{
    Task ProcessAsync(PaymentRequestedEvent message, CancellationToken cancellationToken);
}
