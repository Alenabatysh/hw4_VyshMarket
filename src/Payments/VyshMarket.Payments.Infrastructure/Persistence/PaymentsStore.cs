using Microsoft.EntityFrameworkCore;
using Npgsql;
using VyshMarket.Payments.Application.Abstractions;
using VyshMarket.Payments.Domain;

namespace VyshMarket.Payments.Infrastructure.Persistence;

public sealed class PaymentsStore(PaymentsDbContext dbContext) : IPaymentsStore
{
    public async Task<AccountBalance?> TryCreateAccountAsync(string userId, CancellationToken cancellationToken)
    {
        var account = Account.Create(userId, DateTime.UtcNow);
        dbContext.Accounts.Add(account);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return new AccountBalance(account.UserId, account.Balance, account.UpdatedAtUtc);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            dbContext.ChangeTracker.Clear();
            return null;
        }
    }

    public async Task<DepositOutcome> DepositAsync(string userId, decimal amount, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var affected = await dbContext.Accounts
            .Where(x => x.UserId == userId && x.Balance <= Account.MaximumBalance - amount)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.Balance, x => x.Balance + amount)
                .SetProperty(x => x.UpdatedAtUtc, now), cancellationToken);

        if (affected == 1)
        {
            return DepositOutcome.Deposited;
        }

        var accountExists = await dbContext.Accounts
            .AsNoTracking()
            .AnyAsync(x => x.UserId == userId, cancellationToken);

        return accountExists ? DepositOutcome.BalanceLimitExceeded : DepositOutcome.AccountNotFound;
    }

    public async Task<AccountBalance?> GetBalanceAsync(string userId, CancellationToken cancellationToken)
    {
        return await dbContext.Accounts
            .AsNoTracking()
            .Where(x => x.UserId == userId)
            .Select(x => new AccountBalance(x.UserId, x.Balance, x.UpdatedAtUtc))
            .SingleOrDefaultAsync(cancellationToken);
    }

    private static bool IsUniqueViolation(Exception exception) =>
        exception is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } ||
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
