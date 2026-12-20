namespace VyshMarket.Payments.Api.Contracts;

public sealed record AccountBalanceResponse(
    string UserId,
    decimal Balance,
    string Currency,
    DateTime UpdatedAtUtc);
