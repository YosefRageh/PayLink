using PayLink.Application.Configuration;
using PayLink.Application.Fees;
using PayLink.Application.Wallets;
using PayLink.Domain;
using PayLink.Tests.TestSupport;
using Xunit;

namespace PayLink.Tests.Wallets;

public class WalletBasicsTests
{
    private readonly ManualClock _clock = new();
    private readonly WalletService _wallets;

    public WalletBasicsTests()
    {
        var rules = TestRules.Create();
        _wallets = new WalletService(rules, new FeeCalculator(rules), _clock);
    }

    private static Money M(string text) => Money.Parse(text);

    // FR-1
    [Fact]
    public void NewCustomerHasABasicWalletWithZeroBalance()
    {
        var sara = _wallets.RegisterCustomer("Sara");
        var wallet = _wallets.GetWallet(sara);
        Assert.Equal(VerificationLevel.Basic, wallet.Level);
        Assert.Equal(OwnerType.Customer, wallet.Owner);
        Assert.Equal(Money.Zero, _wallets.GetBalance(sara).Available);
        Assert.Equal(Money.Zero, _wallets.GetBalance(sara).Held);
    }

    [Fact]
    public void WalletIdsAreUniqueAndAgentsAreMarkedAsAgents()
    {
        var customer = _wallets.RegisterCustomer("A");
        var agent = _wallets.RegisterAgent("Shop");
        Assert.NotEqual(customer, agent);
        Assert.Equal(OwnerType.Agent, _wallets.GetWallet(agent).Owner);
    }

    [Fact]
    public void SystemWalletsExist()
    {
        Assert.Equal(OwnerType.System, _wallets.GetWallet(WalletService.PayLinkWalletId).Owner);
        Assert.Equal(OwnerType.System, _wallets.GetWallet(WalletService.BillersWalletId).Owner);
    }

    [Fact]
    public void UnknownWalletThrows()
    {
        Assert.Throws<KeyNotFoundException>(() => _wallets.GetWallet(999));
        Assert.Throws<KeyNotFoundException>(() => _wallets.GetBalance(999));
    }

    // FR-4, FR-5
    [Fact]
    public void TopUpAddsToAvailableAndCreatesALedgerEntry()
    {
        var sara = _wallets.RegisterCustomer("Sara");
        Assert.True(_wallets.TopUp(sara, M("500.00"), "topup-1"));
        Assert.Equal(M("500.00"), _wallets.GetBalance(sara).Available);
        var history = _wallets.History(sara);
        var entry = Assert.Single(history);
        Assert.Equal(EntryType.TopUp, entry.Type);
        Assert.Equal(M("500.00"), entry.Amount);
    }

    [Fact]
    public void TopUpWithTheSameKeyIsAppliedOnce()
    {
        var sara = _wallets.RegisterCustomer("Sara");
        Assert.True(_wallets.TopUp(sara, M("100.00"), "same"));
        Assert.False(_wallets.TopUp(sara, M("100.00"), "same"));
        Assert.Equal(M("100.00"), _wallets.GetBalance(sara).Available);
    }

    [Fact]
    public void TopUpMustBePositive()
    {
        var sara = _wallets.RegisterCustomer("Sara");
        Assert.Throws<ArgumentException>(() => _wallets.TopUp(sara, Money.Zero, "k1"));
        Assert.Throws<ArgumentException>(() => _wallets.TopUp(sara, M("-5.00"), "k2"));
    }

    // FR-3
    [Fact]
    public void HistoryListsMovementsOldestFirst()
    {
        var sara = _wallets.RegisterCustomer("Sara");
        _wallets.TopUp(sara, M("100.00"), "k1");
        _wallets.TopUp(sara, M("50.00"), "k2");
        var history = _wallets.History(sara);
        Assert.Equal(2, history.Count);
        Assert.Equal(M("100.00"), history[0].Amount);
        Assert.Equal(M("50.00"), history[1].Amount);
    }

    // FR-25
    [Fact]
    public void RegistrationAndTopUpAreWrittenToTheAuditLog()
    {
        var sara = _wallets.RegisterCustomer("Sara", "admin:1");
        _wallets.TopUp(sara, M("100.00"), "k1", "customer:sara");
        var log = _wallets.AuditEntries;
        Assert.Equal(2, log.Count);
        Assert.Equal("REGISTER", log[0].Action);
        Assert.Equal("admin:1", log[0].Actor);
        Assert.Equal("TOPUP", log[1].Action);
        Assert.Equal("customer:sara", log[1].Actor);
        Assert.Equal(M("100.00"), log[1].Amount);
        Assert.False(string.IsNullOrEmpty(log[1].Reason));
        Assert.Equal(sara, log[1].WalletId);
    }
}
