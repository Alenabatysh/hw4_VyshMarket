using VyshMarket.Payments.Domain;
using Xunit;

namespace VyshMarket.UnitTests;

public sealed class AccountTests
{
    [Fact]
    public void NewAccountStartsWithZeroBalance()
    {
        var account = Account.Create("student-1", DateTime.UtcNow);

        Assert.Equal(0m, account.Balance);
        Assert.Equal("student-1", account.UserId);
    }

    [Fact]
    public void AccountNormalizesUserId()
    {
        var account = Account.Create("  student-1  ", DateTime.UtcNow);

        Assert.Equal("student-1", account.UserId);
    }

    [Fact]
    public void AccountAcceptsUserIdOfExactly128Characters()
    {
        var userId = new string('u', Account.MaximumUserIdLength);
        var account = Account.Create(userId, DateTime.UtcNow);

        Assert.Equal(Account.MaximumUserIdLength, account.UserId.Length);
    }

    [Fact]
    public void AccountRejectsDefaultCreationTimestamp()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Account.Create("student-1", default));
    }

    [Fact]
    public void AccountRejectsUserIdLongerThan128Characters()
    {
        var userId = new string('u', Account.MaximumUserIdLength + 1);

        Assert.Throws<ArgumentException>(() => Account.Create(userId, DateTime.UtcNow));
    }

    [Fact]
    public void AccountRejectsEmptyUserId()
    {
        Assert.Throws<ArgumentException>(() => Account.Create("   ", DateTime.UtcNow));
    }

    [Fact]
    public void AccountRejectsControlCharactersInUserId()
    {
        Assert.Throws<ArgumentException>(() => Account.Create("student\n1", DateTime.UtcNow));
    }
}
