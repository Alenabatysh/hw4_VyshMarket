namespace VyshMarket.Payments.Application.Abstractions;

public sealed record AccountBalance(string UserId, decimal Balance, DateTime UpdatedAtUtc);

public enum DepositOutcome
{
    Deposited = 1,
    AccountNotFound = 2,
    BalanceLimitExceeded = 3
}

public interface IPaymentsStore
{
    Task<AccountBalance?> TryCreateAccountAsync(string userId, CancellationToken cancellationToken);
    Task<DepositOutcome> DepositAsync(string userId, decimal amount, CancellationToken cancellationToken);
    Task<AccountBalance?> GetBalanceAsync(string userId, CancellationToken cancellationToken);
}
