using PayLink.Application.Configuration;
using PayLink.Application.Fees;
using PayLink.Application.Wallets;
using PayLink.Domain;
using PayLink.Tests.TestSupport;
using Xunit;

namespace PayLink.Tests.Wallets;

public class AdminTests
{
    private readonly BusinessRules _rules = TestRules.Create();
    private readonly ManualClock _clock = new();
    private readonly WalletService _wallets;
    private int _n;

    public AdminTests() => _wallets = new WalletService(_rules, new FeeCalculator(_rules), _clock);

    private static Money M(string text) => Money.Parse(text);

    private long Funded(string amount)
    {
        var id = _wallets.RegisterCustomer("Sara");
        _wallets.TopUp(id, M(amount), "t" + ++_n);
        return id;
    }

    private HoldResult Pay(long wallet, string amount, long agent = 0)
    {
        var n = ++_n;
        return _wallets.Hold(wallet, "P" + n, M(amount), M("2.50"), "k" + n, agent);
    }

    private string LastRef => "P" + _n;

    private int AuditCount(string action) => _wallets.AuditEntries.Count(a => a.Action == action);

    // ---------- FR-2: verified accounts have higher limits ----------
    [Fact]
    public void UpgradeRaisesTheDailyLimitToThirtyThousand()
    {
        var sara = Funded("40000.00");
        _wallets.UpgradeToVerified(sara, "admin:1");
        Assert.Equal(VerificationLevel.Verified, _wallets.GetWallet(sara).Level);
        Assert.True(Pay(sara, "10000.00").Held);
        Assert.True(Pay(sara, "10000.00").Held);
        Assert.True(Pay(sara, "10000.00").Held);   // 30000 in total
        Assert.Equal(RejectReason.DailyLimitExceeded, Pay(sara, "5.00").Reason);
    }

    [Fact]
    public void BasicAccountStaysLimitedBeforeTheUpgrade()
    {
        var sara = Funded("40000.00");
        Assert.Equal(RejectReason.DailyLimitExceeded, Pay(sara, "5001.00").Reason);
    }

    [Fact]
    public void SystemWalletsCannotBeUpgraded() =>
        Assert.Throws<ArgumentException>(() => _wallets.UpgradeToVerified(WalletService.PayLinkWalletId, "admin:1"));

    // ---------- FR-21: support blocks and unblocks ----------
    [Fact]
    public void BlockedAccountCannotPay()
    {
        var sara = Funded("500.00");
        _wallets.BlockWallet(sara, "support:7", "suspected fraud");
        var result = Pay(sara, "10.00");
        Assert.False(result.Held);
        Assert.Equal(RejectReason.AccountBlocked, result.Reason);
    }

    [Fact]
    public void UnblockAllowsPaymentsAgain()
    {
        var sara = Funded("500.00");
        _wallets.BlockWallet(sara, "support:7", "suspected fraud");
        _wallets.UnblockWallet(sara, "support:7", "customer verified");
        Assert.True(Pay(sara, "10.00").Held);
    }

    [Fact]
    public void UnblockAlsoEndsAVelocityBlock()
    {
        var sara = Funded("500.00");
        for (var i = 0; i < 6; i++) Pay(sara, "5.00");   // the 6th triggers the 10 minute block
        Assert.Equal(RejectReason.AccountBlocked, Pay(sara, "5.00").Reason);
        _wallets.UnblockWallet(sara, "support:7", "false alarm");
        _clock.Advance(TimeSpan.FromSeconds(61));
        Assert.True(Pay(sara, "5.00").Held);
    }

    // ---------- FR-27: refund of a completed payment ----------
    [Fact]
    public void RefundGivesBackAmountPlusFeeAndReversesPayLinkIncome()
    {
        var sara = Funded("500.00");
        Pay(sara, "350.00");
        _wallets.Charge(LastRef);
        var result = _wallets.Refund(LastRef, "support:7");
        Assert.True(result.Refunded);
        Assert.Equal(M("500.00"), _wallets.GetBalance(sara).Available);
        Assert.Equal(Money.Zero, _wallets.GetBalance(WalletService.PayLinkWalletId).Available);
        Assert.Equal(Money.Zero, _wallets.GetBalance(WalletService.BillersWalletId).Available);
        Assert.Equal(PaymentStatus.Refunded, _wallets.GetPayment(LastRef).Status);
    }

    [Fact]
    public void RefundTakesTheCommissionBackFromTheAgent()
    {
        var agent = _wallets.RegisterAgent("Shop");
        var sara = Funded("500.00");
        Pay(sara, "350.00", agent);
        _wallets.Charge(LastRef);
        Assert.Equal(M("1.00"), _wallets.GetBalance(agent).Available);
        Assert.True(_wallets.Refund(LastRef, "support:7").Refunded);
        Assert.Equal(Money.Zero, _wallets.GetBalance(agent).Available);
        Assert.Equal(Money.Zero, _wallets.GetBalance(WalletService.PayLinkWalletId).Available);
    }

    [Fact]
    public void OnlyCompletedPaymentsCanBeRefundedAndOnlyOnce()
    {
        var sara = Funded("500.00");
        Pay(sara, "100.00");   // still held
        Assert.False(_wallets.Refund(LastRef, "support:7").Refunded);
        _wallets.Charge(LastRef);
        Assert.True(_wallets.Refund(LastRef, "support:7").Refunded);
        Assert.False(_wallets.Refund(LastRef, "support:7").Refunded);
        Assert.Equal(M("500.00"), _wallets.GetBalance(sara).Available);   // refunded once only

        Pay(sara, "100.00");
        _wallets.Release(LastRef);
        Assert.False(_wallets.Refund(LastRef, "support:7").Refunded);   // failed payments use Release
    }

    [Fact]
    public void RefundIsRefusedIfTheAgentAlreadySpentTheCommission()
    {
        // lower the minimum so the agent can spend the 1.00 commission on a tiny payment
        _wallets.UpdateLimits(_rules.Limits with { MinPayment = 0.50m }, "admin:1");

        var agent = _wallets.RegisterAgent("Shop");
        var sara = Funded("500.00");
        Pay(sara, "350.00", agent);
        var big = LastRef;
        _wallets.Charge(big);                                                                  // the agent has 1.00
        _wallets.Hold(agent, "AGENT-SPEND", M("0.50"), M("0.50"), "ak");                       // spends 1.00

        var result = _wallets.Refund(big, "support:7");
        Assert.False(result.Refunded);
        Assert.False(string.IsNullOrEmpty(result.Reason));
        Assert.Equal(PaymentStatus.Charged, _wallets.GetPayment(big).Status);
        Assert.True(_wallets.GetBalance(agent).Available >= Money.Zero);   // never negative
    }

    // ---------- FR-24: change values without redeploying ----------
    [Fact]
    public void UpdatedLimitsApplyToTheNextPayment()
    {
        var sara = Funded("500.00");
        _wallets.UpdateLimits(_rules.Limits with { DailyBasic = 100m }, "admin:1");
        Assert.Equal(RejectReason.DailyLimitExceeded, Pay(sara, "150.00").Reason);
        Assert.True(Pay(sara, "100.00").Held);
    }

    // ---------- FR-25: audit log ----------
    [Fact]
    public void AdminActionsAreAudited()
    {
        var sara = Funded("500.00");
        _wallets.UpgradeToVerified(sara, "admin:1");
        _wallets.BlockWallet(sara, "support:7", "suspected fraud");
        _wallets.UnblockWallet(sara, "support:7", "customer verified");
        _wallets.UpdateLimits(_rules.Limits, "admin:1");

        Assert.Equal(1, AuditCount("UPGRADE"));
        Assert.Equal(1, AuditCount("BLOCK"));
        Assert.Equal(1, AuditCount("UNBLOCK"));
        Assert.Equal(1, AuditCount("UPDATE_LIMITS"));
        foreach (var entry in _wallets.AuditEntries)
        {
            Assert.False(string.IsNullOrEmpty(entry.Actor));    // who
            Assert.True(entry.At > DateTimeOffset.UnixEpoch);   // when
            Assert.False(string.IsNullOrEmpty(entry.Reason));   // why
        }
    }

    [Fact]
    public void EveryMoneyMovementHasAnAuditRecord()
    {
        var agent = _wallets.RegisterAgent("Shop");
        var sara = Funded("1000.00");
        Pay(sara, "100.00", agent); var refunded = LastRef;
        Pay(sara, "100.00"); var failed = LastRef;
        Pay(sara, "100.00"); var completed = LastRef;
        _wallets.Charge(refunded);
        _wallets.Release(failed);
        _wallets.Charge(completed);
        _wallets.Refund(refunded, "support:7");

        bool Audited(string paymentRef, string action) =>
            _wallets.AuditEntries.Any(a => a.PaymentRef == paymentRef && a.Action == action);

        foreach (var entry in _wallets.LedgerEntries.Where(e => e.PaymentRef != ""))
        {
            var action = entry.Type switch
            {
                EntryType.Hold => "HOLD",
                EntryType.Release => "RELEASE",
                EntryType.Charge or EntryType.FeeIncome or EntryType.Commission => "CHARGE",
                EntryType.Refund => "REFUND",
                _ => ""
            };
            Assert.True(Audited(entry.PaymentRef, action), $"{entry.Type} of {entry.PaymentRef} has no audit record");
        }

        // top-ups too: one audit record per top-up entry
        var topUps = _wallets.LedgerEntries.Count(e => e.Type == EntryType.TopUp);
        Assert.Equal(topUps, AuditCount("TOPUP"));
    }
}
