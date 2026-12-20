namespace VyshMarket.Contracts;

public static class MessagingConstants
{
    public const string Exchange = "vyshmarket.events";
    public const string DeadLetterExchange = "vyshmarket.dlx";

    public const string PaymentRequestedQueue = "payments.payment-requests";
    public const string PaymentRequestedDeadQueue = "payments.payment-requests.dead";
    public const string PaymentRequestedRoutingKey = "payment.requested";
    public const string PaymentRequestedDeadRoutingKey = "payment.requested.dead";

    public const string PaymentResultQueue = "orders.payment-results";
    public const string PaymentResultDeadQueue = "orders.payment-results.dead";
    public const string PaymentResultRoutingKey = "payment.result";
    public const string PaymentResultDeadRoutingKey = "payment.result.dead";
}
