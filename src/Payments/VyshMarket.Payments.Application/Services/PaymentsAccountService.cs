using VyshMarket.Payments.Application.Abstractions;
using VyshMarket.Payments.Domain;

namespace VyshMarket.Payments.Application.Services;

public sealed class PaymentsAccountService(IPaymentsStore store) : IPaymentsAccountService
{
    public async Task<AccountOperationResult> CreateAccountAsync(string userId, CancellationToken cancellationToken)
    {
        if (!TryNormalizeUserId(userId, out var normalizedUserId))
        {
            return new(false, "INVALID_USER_ID", "User id must contain between 1 and 128 printable characters.");
        }

        var account = await store.TryCreateAccountAsync(normalizedUserId, cancellationToken);
        return account is not null
            ? new(true, null, null, account)
            : new(false, "ACCOUNT_ALREADY_EXISTS", "An account already exists for this user.");
    }

    public async Task<AccountOperationResult> DepositAsync(
        string userId,
        decimal amount,
        CancellationToken cancellationToken)
    {
        if (!TryNormalizeUserId(userId, out var normalizedUserId))
        {
            return new(false, "INVALID_USER_ID", "User id must contain between 1 and 128 printable characters.");
        }

        if (amount < 0.01m || amount > PaymentTransaction.MaximumAmount || amount != decimal.Round(amount, 2))
        {
            return new(
                false,
                "INVALID_AMOUNT",
                "Deposit amount must be between 0.01 and 1,000,000,000.00 with at most two decimal places.");
        }

        var outcome = await store.DepositAsync(normalizedUserId, amount, cancellationToken);
        return outcome switch
        {
            DepositOutcome.Deposited => new(true, null, null),
            DepositOutcome.AccountNotFound => new(
                false,
                "ACCOUNT_NOT_FOUND",
                "Create an account before depositing money."),
            DepositOutcome.BalanceLimitExceeded => new(
                false,
                "BALANCE_LIMIT_EXCEEDED",
                "The account balance limit would be exceeded."),
            _ => throw new InvalidOperationException("Unknown deposit outcome.")
        };
    }

    public Task<AccountBalance?> GetBalanceAsync(string userId, CancellationToken cancellationToken)
    {
        if (!TryNormalizeUserId(userId, out var normalizedUserId))
        {
            return Task.FromResult<AccountBalance?>(null);
        }

        return store.GetBalanceAsync(normalizedUserId, cancellationToken);
    }

    private static bool TryNormalizeUserId(string userId, out string normalizedUserId)
    {
        normalizedUserId = string.Empty;
        if (string.IsNullOrWhiteSpace(userId))
        {
            return false;
        }

        normalizedUserId = userId.Trim();
        return normalizedUserId.Length <= Account.MaximumUserIdLength && !normalizedUserId.Any(char.IsControl);
    }
}
