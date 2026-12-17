using PayLink.Domain.Entities;
using PayLink.Domain.Enums;
using Xunit;

namespace PayLink.Tests.Domain;

public class LedgerEntryTests
{
    [Fact]
    public void Create_WithValidInputs_StoresValues()
    {
        var id = Guid.NewGuid();
        var walletId = Guid.NewGuid();
        var paymentId = Guid.NewGuid();
        var before = DateTime.UtcNow;

        var entry = new LedgerEntry(
            id, walletId, paymentId, 50.25m, LedgerEntryType.Credit);

        Assert.Equal(id, entry.Id);
        Assert.Equal(walletId, entry.WalletId);
        Assert.Equal(paymentId, entry.PaymentId);
        Assert.Equal(50.25m, entry.Amount);
        Assert.Equal(LedgerEntryType.Credit, entry.Type);
        Assert.True(entry.CreatedAtUtc >= before);
        Assert.True(entry.CreatedAtUtc <= DateTime.UtcNow);
    }

    [Fact]
    public void Create_WithEmptyId_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            new LedgerEntry(Guid.Empty, Guid.NewGuid(), Guid.NewGuid(),
                1m, LedgerEntryType.Credit));
    }

    [Fact]
    public void Create_WithEmptyWalletId_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            new LedgerEntry(Guid.NewGuid(), Guid.Empty, Guid.NewGuid(),
                1m, LedgerEntryType.Credit));
    }

    [Fact]
    public void Create_WithEmptyPaymentId_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            new LedgerEntry(Guid.NewGuid(), Guid.NewGuid(), Guid.Empty,
                1m, LedgerEntryType.Credit));
    }

    [Theory]
    [MemberData(nameof(InvalidAmounts))]
    public void Create_WithNonPositiveAmount_Throws(decimal amount)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new LedgerEntry(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
                amount, LedgerEntryType.Credit));
    }

    public static TheoryData<decimal> InvalidAmounts => new()
    {
        0m,
        -1m
    };

    [Fact]
    public void Create_WithUndefinedType_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new LedgerEntry(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
                1m, (LedgerEntryType)999));
    }
}
