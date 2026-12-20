namespace VyshMarket.Payments.Application.Abstractions;

public sealed record AccountOperationResult(
    bool Succeeded,
    string? ErrorCode,
    string? ErrorMessage,
    AccountBalance? Balance = null);

public interface IPaymentsAccountService
{
    Task<AccountOperationResult> CreateAccountAsync(string userId, CancellationToken cancellationToken);
    Task<AccountOperationResult> DepositAsync(string userId, decimal amount, CancellationToken cancellationToken);
    Task<AccountBalance?> GetBalanceAsync(string userId, CancellationToken cancellationToken);
}
