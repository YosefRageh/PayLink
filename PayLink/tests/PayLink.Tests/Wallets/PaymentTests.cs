using PayLink.Application.Configuration;
using PayLink.Application.Fees;
using PayLink.Application.Wallets;
using PayLink.Domain;
using PayLink.Tests.TestSupport;
using Xunit;

namespace PayLink.Tests.Wallets;

public class PaymentTests
{
    private readonly ManualClock _clock = new();
    private readonly WalletService _wallets;
    private int _n;

    public PaymentTests()
    {
        var rules = TestRules.Create();
        _wallets = new WalletService(rules, new FeeCalculator(rules), _clock);
    }

    private static Money M(string text) => Money.Parse(text);

    private long Funded(string amount, string name = "Sara")
    {
        var id = _wallets.RegisterCustomer(name);
        _wallets.TopUp(id, M(amount), "topup-" + ++_n);
        return id;
    }

    /// <summary>Holds amount + fee with a fresh reference ("P1", "P2", ...) and key.</summary>
    private HoldResult Pay(long wallet, string amount, string fee = "2.50", long agent = 0)
    {
        var n = ++_n;
        return _wallets.Hold(wallet, "P" + n, M(amount), M(fee), "key-" + n, agent);
    }

    private string LastRef => "P" + _n;

    // ---------- Hold (FR-12) ----------
    [Fact]
    public void HoldMovesAmountPlusFeeFromAvailableToHeld()
    {
        var sara = Funded("500.00");
        var result = _wallets.Hold(sara, "P1", M("350.00"), M("2.50"), "k1");
        Assert.True(result.Held);
        Assert.Equal(M("147.50"), _wallets.GetBalance(sara).Available);
        Assert.Equal(M("352.50"), _wallets.GetBalance(sara).Held);
        Assert.Equal(PaymentStatus.Held, _wallets.GetPayment("P1").Status);
    }

    [Fact]
    public void HoldWritesLedgerEntriesWithThePaymentReference()
    {
        var sara = Funded("500.00");
        _wallets.Hold(sara, "P1", M("350.00"), M("2.50"), "k1");
        var history = _wallets.History(sara);
        Assert.Equal(3, history.Count);   // top-up + 2 hold entries
        Assert.Equal(EntryType.Hold, history[1].Type);
        Assert.Equal("P1", history[1].PaymentRef);
    }

    [Fact]
    public void HoldIsRejectedWhenFundsAreNotEnough()
    {
        var sara = Funded("100.00");
        var result = Pay(sara, "350.00");
        Assert.False(result.Held);
        Assert.Equal(RejectReason.InsufficientFunds, result.Reason);
        Assert.Equal(M("100.00"), _wallets.GetBalance(sara).Available);
        Assert.Equal(Money.Zero, _wallets.GetBalance(sara).Held);
    }

    [Fact]
    public void FeeCountsTowardsTheFundsNeeded()
    {
        var sara = Funded("350.00");   // covers the bill but not bill + fee
        Assert.Equal(RejectReason.InsufficientFunds, Pay(sara, "350.00").Reason);
    }

    [Fact]
    public void HoldRejectsNonsenseInput()
    {
        var sara = Funded("500.00");
        Assert.Throws<ArgumentException>(() => _wallets.Hold(sara, "P1", Money.Zero, M("2.50"), "k1"));
        Assert.Throws<ArgumentException>(() => _wallets.Hold(sara, "P2", M("10"), M("-1"), "k2"));
        Assert.Throws<KeyNotFoundException>(() => _wallets.Hold(999, "P3", M("10"), M("1"), "k3"));
    }

    [Fact]
    public void PaymentReferenceCannotBeReusedWithADifferentKey()
    {
        var sara = Funded("500.00");
        _wallets.Hold(sara, "P1", M("10"), M("2.50"), "k1");
        Assert.Throws<ArgumentException>(() => _wallets.Hold(sara, "P1", M("10"), M("2.50"), "k2"));
    }

    // ---------- Release = failed payment (FR-12, Hard Case #3) ----------
    [Fact]
    public void ReleaseReturnsTheHeldMoneyToTheCustomer()
    {
        var sara = Funded("500.00");
        Pay(sara, "350.00");
        Assert.True(_wallets.Release(LastRef));
        Assert.Equal(M("500.00"), _wallets.GetBalance(sara).Available);
        Assert.Equal(Money.Zero, _wallets.GetBalance(sara).Held);
        Assert.Equal(PaymentStatus.Released, _wallets.GetPayment(LastRef).Status);
    }

    [Fact]
    public void ReleaseHappensOnlyOnce()
    {
        var sara = Funded("500.00");
        Pay(sara, "350.00");
        Assert.True(_wallets.Release(LastRef));
        Assert.False(_wallets.Release(LastRef));
        Assert.Equal(M("500.00"), _wallets.GetBalance(sara).Available);
    }

    [Fact]
    public void ReleaseOfUnknownPaymentThrows() =>
        Assert.Throws<KeyNotFoundException>(() => _wallets.Release("NOPE"));

    // ---------- Charge = completed payment ----------
    [Fact]
    public void ChargeSpendsTheHeldMoney()
    {
        var sara = Funded("500.00");
        Pay(sara, "350.00");
        Assert.True(_wallets.Charge(LastRef));
        Assert.Equal(Money.Zero, _wallets.GetBalance(sara).Held);
        Assert.Equal(M("147.50"), _wallets.GetBalance(sara).Available);
        Assert.Equal(PaymentStatus.Charged, _wallets.GetPayment(LastRef).Status);
    }

    [Fact]
    public void ChargeCreditsPayLinkTheFeeAndTheBillerTheAmount()
    {
        var sara = Funded("500.00");
        Pay(sara, "350.00");
        _wallets.Charge(LastRef);
        Assert.Equal(M("2.50"), _wallets.GetBalance(WalletService.PayLinkWalletId).Available);
        Assert.Equal(M("350.00"), _wallets.GetBalance(WalletService.BillersWalletId).Available);
    }

    [Fact]
    public void ChargeHappensOnlyOnceAndNotAfterRelease()
    {
        var sara = Funded("500.00");
        Pay(sara, "100.00");
        var completed = LastRef;
        Assert.True(_wallets.Charge(completed));
        Assert.False(_wallets.Charge(completed));
        Assert.False(_wallets.Release(completed));   // completed payments are final

        Pay(sara, "100.00");
        var failed = LastRef;
        Assert.True(_wallets.Release(failed));
        Assert.False(_wallets.Charge(failed));
    }

    // ---------- Agent commission (FR-17) ----------
    [Fact]
    public void AgentEarnsFortyPercentOfTheFeeWhenThePaymentCompletes()
    {
        var agent = _wallets.RegisterAgent("Shop");
        var sara = Funded("500.00");
        Pay(sara, "350.00", "2.50", agent);
        Assert.Equal(Money.Zero, _wallets.GetBalance(agent).Available);   // nothing before completion
        _wallets.Charge(LastRef);
        Assert.Equal(M("1.00"), _wallets.GetBalance(agent).Available);
        Assert.Equal(M("1.50"), _wallets.GetBalance(WalletService.PayLinkWalletId).Available);
        Assert.Equal(M("1.00"), _wallets.GetPayment(LastRef).Commission);
    }

    [Fact]
    public void NoCommissionIfNoAgentOrNoFee()
    {
        var agent = _wallets.RegisterAgent("Shop");
        var sara = Funded("500.00");
        Pay(sara, "100.00", "2.50");           // no agent
        var noAgent = LastRef;
        Pay(sara, "100.00", "0.00", agent);    // promotion: fee 0
        var noFee = LastRef;
        _wallets.Charge(noAgent);
        _wallets.Charge(noFee);
        Assert.Equal(Money.Zero, _wallets.GetBalance(agent).Available);
    }

    [Fact]
    public void NoCommissionWhenThePaymentFails()
    {
        var agent = _wallets.RegisterAgent("Shop");
        var sara = Funded("500.00");
        Pay(sara, "100.00", "2.50", agent);
        _wallets.Release(LastRef);
        Assert.Equal(Money.Zero, _wallets.GetBalance(agent).Available);
    }

    // ---------- Money is never created or lost ----------
    [Fact]
    public void EveryPoundIsAccountedFor()
    {
        var agent = _wallets.RegisterAgent("Shop");
        var a = Funded("1000.00", "A");
        var b = Funded("500.00", "B");
        Pay(a, "300.00", "2.50", agent); var completed = LastRef;
        Pay(a, "200.00"); var failed = LastRef;
        Pay(b, "100.00");                                   // still held
        _wallets.Charge(completed);
        _wallets.Release(failed);

        var everything = Money.Zero;
        foreach (var entry in _wallets.LedgerEntries) everything += entry.Amount;
        Assert.Equal(M("1500.00"), everything);   // exactly what was topped up
    }

    // ---------- Single-payment limits (FR-18) ----------
    [Fact]
    public void BelowMinimumIsRejected()
    {
        var sara = Funded("100.00");
        var result = Pay(sara, "4.99");
        Assert.False(result.Held);
        Assert.Equal(RejectReason.BelowMinimum, result.Reason);
        Assert.True(Pay(sara, "5.00").Held);   // the minimum itself is allowed
    }

    [Fact]
    public void AboveMaximumIsRejected()
    {
        var sara = Funded("50000.00");
        Assert.Equal(RejectReason.AboveMaximum, Pay(sara, "10000.01").Reason);
    }

    [Fact]
    public void MaximumItselfIsAllowedWhenTheDailyLimitAllowsIt()
    {
        var rules = TestRules.Create();
        rules.Limits = rules.Limits with { DailyBasic = 50_000m };
        var wallets = new WalletService(rules, new FeeCalculator(rules), new ManualClock());
        var rich = wallets.RegisterCustomer("Rich");
        wallets.TopUp(rich, M("20000.00"), "t1");
        Assert.True(wallets.Hold(rich, "P1", M("10000.00"), M("2.50"), "k1").Held);
    }

    // ---------- Daily limit (FR-18) ----------
    [Fact]
    public void BasicAccountCanPayUpToFiveThousandPerDay()
    {
        var sara = Funded("10000.00");
        Assert.True(Pay(sara, "3000.00").Held);
        Assert.True(Pay(sara, "2000.00").Held);   // exactly 5000 in total
        var result = Pay(sara, "5.00");
        Assert.False(result.Held);
        Assert.Equal(RejectReason.DailyLimitExceeded, result.Reason);
    }

    [Fact]
    public void FailedPaymentsDoNotCountTowardsTheDailyLimit()
    {
        var sara = Funded("10000.00");
        Pay(sara, "3000.00");
        _wallets.Release(LastRef);
        Assert.True(Pay(sara, "5000.00").Held);
    }

    [Fact]
    public void DailyLimitStartsAgainTomorrow()
    {
        var sara = Funded("10000.00");
        Pay(sara, "5000.00");
        Assert.Equal(RejectReason.DailyLimitExceeded, Pay(sara, "5.00").Reason);
        _clock.Advance(TimeSpan.FromDays(1));
        Assert.True(Pay(sara, "5.00").Held);
    }

    // ---------- Velocity rule (FR-19) ----------
    [Fact]
    public void SixthPaymentInOneMinuteBlocksTheAccountForTenMinutes()
    {
        var sara = Funded("1000.00");
        for (var i = 1; i <= 5; i++)
        {
            Assert.True(Pay(sara, "5.00").Held, $"payment {i}");
            _clock.Advance(TimeSpan.FromSeconds(5));
        }
        Assert.Equal(RejectReason.TooManyPayments, Pay(sara, "5.00").Reason);

        _clock.Advance(TimeSpan.FromSeconds(120));   // after the 60 second window, still inside the 10 minute block
        Assert.Equal(RejectReason.AccountBlocked, Pay(sara, "5.00").Reason);

        _clock.Advance(TimeSpan.FromSeconds(600));   // the block is over
        Assert.True(Pay(sara, "5.00").Held);
    }

    [Fact]
    public void PaymentsSpreadOverTimeAreNotBlocked()
    {
        var sara = Funded("1000.00");
        for (var i = 0; i < 5; i++) Assert.True(Pay(sara, "5.00").Held);
        _clock.Advance(TimeSpan.FromSeconds(61));
        for (var i = 0; i < 5; i++) Assert.True(Pay(sara, "5.00").Held);
    }

    [Fact]
    public void VelocityIsPerAccount()
    {
        var a = Funded("1000.00", "A");
        var b = Funded("1000.00", "B");
        for (var i = 0; i < 6; i++) Pay(a, "5.00");
        Assert.True(Pay(b, "5.00").Held);
    }

    // ---------- Hard Case #1: the same request twice ----------
    [Fact]
    public void SameIdempotencyKeyReturnsTheFirstResultAndChargesOnce()
    {
        var sara = Funded("500.00");
        var first = _wallets.Hold(sara, "P1", M("350.00"), M("2.50"), "same-key");
        var second = _wallets.Hold(sara, "P1", M("350.00"), M("2.50"), "same-key");
        Assert.True(first.Held);
        Assert.Equal(first.Held, second.Held);
        Assert.Equal(first.PaymentRef, second.PaymentRef);
        Assert.Equal(M("352.50"), _wallets.GetBalance(sara).Held);
        Assert.Equal(M("147.50"), _wallets.GetBalance(sara).Available);
    }

    [Fact]
    public void ARejectedRequestRepeatedGivesTheSameRejection()
    {
        var sara = Funded("100.00");
        var first = _wallets.Hold(sara, "P1", M("350.00"), M("2.50"), "k");
        _wallets.TopUp(sara, M("1000.00"), "later");
        var second = _wallets.Hold(sara, "P1", M("350.00"), M("2.50"), "k");
        Assert.False(first.Held);
        Assert.False(second.Held);
        Assert.Equal(first.Reason, second.Reason);
    }

    // ---------- Hard Case #2: the biller is slow, the money stays held ----------
    [Fact]
    public void MoneyStaysHeldWhileTheBillerHasNotAnswered()
    {
        var sara = Funded("500.00");
        Pay(sara, "350.00");
        _clock.Advance(TimeSpan.FromSeconds(12));   // the biller took 12 s; the payment is now "Unknown"
        Assert.Equal(PaymentStatus.Held, _wallets.GetPayment(LastRef).Status);
        Assert.Equal(M("352.50"), _wallets.GetBalance(sara).Held);
        Assert.Equal(M("147.50"), _wallets.GetBalance(sara).Available);
    }

    // ---------- Hard Case #3: the biller refuses, the hold is released ----------
    [Fact]
    public void RefusedPaymentGivesTheMoneyBack()
    {
        var sara = Funded("500.00");
        Pay(sara, "350.00");
        _wallets.Release(LastRef);
        Assert.Equal(M("500.00"), _wallets.GetBalance(sara).Available);
        Assert.Equal(EntryType.Release, _wallets.History(sara)[^1].Type);
    }
}
