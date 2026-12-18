using PayLink.Domain;
using Xunit;

namespace PayLink.Tests.Wallets;

public class LedgerTests
{
    private static LedgerEntry Entry(long wallet, Bucket bucket, string amount, string key, EntryType type = EntryType.TopUp) =>
        new(0, wallet, bucket, Money.Parse(amount), type, "", key, DateTimeOffset.UnixEpoch, new DateOnly(2026, 11, 15));

    private static Money M(string text) => Money.Parse(text);

    [Fact]
    public void EmptyLedgerHasZeroBalance()
    {
        var ledger = new Ledger();
        Assert.Equal(Money.Zero, ledger.Balance(10, Bucket.Available));
        Assert.Equal(Money.Zero, ledger.Balance(10, Bucket.Held));
    }

    [Fact]
    public void BalanceIsTheSumOfEntries()
    {
        var ledger = new Ledger();
        ledger.Append(Entry(10, Bucket.Available, "500.00", "k1"));
        ledger.Append(Entry(10, Bucket.Available, "-352.50", "k2", EntryType.Hold));
        ledger.Append(Entry(10, Bucket.Held, "352.50", "k3", EntryType.Hold));
        Assert.Equal(M("147.50"), ledger.Balance(10, Bucket.Available));
        Assert.Equal(M("352.50"), ledger.Balance(10, Bucket.Held));
    }

    [Fact]
    public void BalancesOfDifferentWalletsAreSeparate()
    {
        var ledger = new Ledger();
        ledger.Append(Entry(10, Bucket.Available, "100.00", "k1"));
        ledger.Append(Entry(11, Bucket.Available, "40.00", "k2"));
        Assert.Equal(M("100.00"), ledger.Balance(10, Bucket.Available));
        Assert.Equal(M("40.00"), ledger.Balance(11, Bucket.Available));
    }

    [Fact]
    public void AppendAssignsIncreasingIds()
    {
        var ledger = new Ledger();
        var first = ledger.Append(Entry(10, Bucket.Available, "1.00", "k1")).Id;
        var second = ledger.Append(Entry(10, Bucket.Available, "1.00", "k2")).Id;
        Assert.True(first < second);
    }

    [Fact]
    public void SameIdempotencyKeyIsRejected()
    {
        var ledger = new Ledger();
        ledger.Append(Entry(10, Bucket.Available, "100.00", "same"));
        Assert.Throws<DuplicateIdempotencyKeyException>(() => ledger.Append(Entry(10, Bucket.Available, "100.00", "same")));
        Assert.Equal(M("100.00"), ledger.Balance(10, Bucket.Available));   // not applied twice
        Assert.True(ledger.HasKey("same"));
        Assert.False(ledger.HasKey("other"));
    }

    [Fact]
    public void EntriesForReturnsOnlyThatWalletOldestFirst()
    {
        var ledger = new Ledger();
        ledger.Append(Entry(10, Bucket.Available, "1.00", "k1"));
        ledger.Append(Entry(11, Bucket.Available, "2.00", "k2"));
        ledger.Append(Entry(10, Bucket.Available, "3.00", "k3"));
        var list = ledger.EntriesFor(10);
        Assert.Equal(2, list.Count);
        Assert.Equal("k1", list[0].IdempotencyKey);
        Assert.Equal("k3", list[1].IdempotencyKey);
        Assert.Equal(3, ledger.All.Count);
    }
}
