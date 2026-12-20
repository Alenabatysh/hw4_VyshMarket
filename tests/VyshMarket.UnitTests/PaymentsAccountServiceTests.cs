using VyshMarket.Payments.Application.Abstractions;
using VyshMarket.Payments.Application.Services;
using Xunit;

namespace VyshMarket.UnitTests;

public sealed class PaymentsAccountServiceTests
{
    [Fact]
    public async Task CreateAccountRejectsEmptyUserId()
    {
        var store = new FakePaymentsStore();
        var service = new PaymentsAccountService(store);

        var result = await service.CreateAccountAsync("  ", CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Equal("INVALID_USER_ID", result.ErrorCode);
        Assert.Equal(0, store.CreateAccountCalls);
    }

    [Fact]
    public async Task CreateAccountRejectsUserIdLongerThan128Characters()
    {
        var store = new FakePaymentsStore();
        var service = new PaymentsAccountService(store);

        var result = await service.CreateAccountAsync(new string('u', 129), CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Equal("INVALID_USER_ID", result.ErrorCode);
    }

    [Fact]
    public async Task CreateAccountPassesNormalizedUserIdToStore()
    {
        var store = new FakePaymentsStore();
        var service = new PaymentsAccountService(store);

        var result = await service.CreateAccountAsync("  student-1  ", CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal("student-1", store.LastUserId);
        Assert.NotNull(result.Balance);
        Assert.Equal(0m, result.Balance.Balance);
        Assert.Equal(0, store.GetBalanceCalls);
    }

    [Fact]
    public async Task CreateAccountReturnsConflictWhenAccountAlreadyExists()
    {
        var store = new FakePaymentsStore { CreateAccountResult = null };
        var service = new PaymentsAccountService(store);

        var result = await service.CreateAccountAsync("student-1", CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Null(result.Balance);
        Assert.Equal("ACCOUNT_ALREADY_EXISTS", result.ErrorCode);
    }

    [Fact]
    public async Task DepositAcceptsAmountWithTrailingZeroesBeyondTwoDecimalPlaces()
    {
        var store = new FakePaymentsStore();
        var service = new PaymentsAccountService(store);

        var result = await service.DepositAsync("student-1", 12.3400m, CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(12.34m, store.LastAmount);
    }

    [Theory]
    [MemberData(nameof(InvalidAmounts))]
    public async Task DepositRejectsInvalidAmount(decimal amount)
    {
        var store = new FakePaymentsStore();
        var service = new PaymentsAccountService(store);

        var result = await service.DepositAsync("student-1", amount, CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Equal("INVALID_AMOUNT", result.ErrorCode);
        Assert.Equal(0, store.DepositCalls);
    }

    [Fact]
    public async Task DepositAcceptsMinimumAmount()
    {
        var store = new FakePaymentsStore();
        var service = new PaymentsAccountService(store);

        var result = await service.DepositAsync("student-1", 0.01m, CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(0.01m, store.LastAmount);
        Assert.Equal(0, store.GetBalanceCalls);
    }

    [Fact]
    public async Task DepositAcceptsMaximumAmount()
    {
        var store = new FakePaymentsStore();
        var service = new PaymentsAccountService(store);

        var result = await service.DepositAsync("student-1", 1_000_000_000m, CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(1_000_000_000m, store.LastAmount);
        Assert.Equal(0, store.GetBalanceCalls);
    }

    [Fact]
    public async Task DepositReturnsAccountNotFound()
    {
        var store = new FakePaymentsStore { DepositResult = DepositOutcome.AccountNotFound };
        var service = new PaymentsAccountService(store);

        var result = await service.DepositAsync("student-1", 10m, CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Equal("ACCOUNT_NOT_FOUND", result.ErrorCode);
    }

    [Fact]
    public async Task DepositReturnsBalanceLimitExceeded()
    {
        var store = new FakePaymentsStore { DepositResult = DepositOutcome.BalanceLimitExceeded };
        var service = new PaymentsAccountService(store);

        var result = await service.DepositAsync("student-1", 10m, CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Equal("BALANCE_LIMIT_EXCEEDED", result.ErrorCode);
    }

    [Fact]
    public async Task GetBalanceRejectsInvalidUserIdWithoutCallingStore()
    {
        var store = new FakePaymentsStore();
        var service = new PaymentsAccountService(store);

        var result = await service.GetBalanceAsync("\n", CancellationToken.None);

        Assert.Null(result);
        Assert.Equal(0, store.GetBalanceCalls);
    }

    public static IEnumerable<object[]> InvalidAmounts()
    {
        yield return [0m];
        yield return [-0.01m];
        yield return [0.001m];
        yield return [12.345m];
        yield return [1_000_000_000.01m];
    }

    private sealed class FakePaymentsStore : IPaymentsStore
    {
        public int CreateAccountCalls { get; private set; }
        public int DepositCalls { get; private set; }
        public int GetBalanceCalls { get; private set; }
        public string? LastUserId { get; private set; }
        public decimal LastAmount { get; private set; }
        public DepositOutcome DepositResult { get; init; } = DepositOutcome.Deposited;
        public AccountBalance? CreateAccountResult { get; init; } = new("student-1", 0m, DateTime.UtcNow);

        public Task<AccountBalance?> TryCreateAccountAsync(string userId, CancellationToken cancellationToken)
        {
            CreateAccountCalls++;
            LastUserId = userId;
            var result = CreateAccountResult is null
                ? null
                : new AccountBalance(userId, CreateAccountResult.Balance, CreateAccountResult.UpdatedAtUtc);
            return Task.FromResult(result);
        }

        public Task<DepositOutcome> DepositAsync(string userId, decimal amount, CancellationToken cancellationToken)
        {
            DepositCalls++;
            LastUserId = userId;
            LastAmount = amount;
            return Task.FromResult(DepositResult);
        }

        public Task<AccountBalance?> GetBalanceAsync(string userId, CancellationToken cancellationToken)
        {
            GetBalanceCalls++;
            LastUserId = userId;
            return Task.FromResult<AccountBalance?>(new AccountBalance(userId, 100m, DateTime.UtcNow));
        }
    }
}
