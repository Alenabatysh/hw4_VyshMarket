using VyshMarket.Contracts;

namespace VyshMarket.Orders.Application.Abstractions;

public interface IOrderPaymentResultProcessor
{
    Task ProcessAsync(PaymentResultEvent message, CancellationToken cancellationToken);
}
