namespace VyshMarket.Payments.Api.Contracts;

public sealed record DepositResponse(
    string UserId,
    decimal DepositedAmount,
    string Currency,
    string Status);
