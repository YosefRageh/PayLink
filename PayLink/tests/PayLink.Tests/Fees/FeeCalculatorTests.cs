using PayLink.Application.Configuration;
using PayLink.Application.Fees;
using PayLink.Domain;
using PayLink.Tests.TestSupport;
using Xunit;

namespace PayLink.Tests.Fees;

public class FeeCalculatorTests
{
    private readonly FeeCalculator _calc = new(TestRules.Create());   // promotion: ElectroCo, December 2026

    private Money Fee(string biller, string amount, string date = "2026-11-15") =>
        _calc.Fee(biller, Money.Parse(amount), DateOnly.Parse(date));

    private static Money M(string text) => Money.Parse(text);

    // --- Fixed fee: electricity and water ---
    [Fact]
    public void ElectricityFeeIsFixed2_50() => Assert.Equal(M("2.50"), Fee("ELECTROCO", "350.00"));

    [Fact]
    public void WaterFeeIsFixed2_50EvenForSmallAndBigAmounts()
    {
        Assert.Equal(M("2.50"), Fee("AQUACO", "5.00"));
        Assert.Equal(M("2.50"), Fee("AQUACO", "10000.00"));
    }

    // --- Percentage fee: mobile top-up, 1.5% with a 1 EGP minimum ---
    [Fact]
    public void MobileFeeIsOnePointFivePercent() => Assert.Equal(M("1.50"), Fee("TOPUPNET", "100.00"));

    [Fact]
    public void MobileFeeHasOneEgpMinimum()
    {
        Assert.Equal(M("1.00"), Fee("TOPUPNET", "50.00"));   // 0.75 -> 1.00
        Assert.Equal(M("1.00"), Fee("TOPUPNET", "5.00"));
    }

    [Fact]
    public void MobileFeeRoundsHalfUpToWholePiaster()
    {
        Assert.Equal(M("2.26"), Fee("TOPUPNET", "150.50"));    // 2.2575 -> 2.26
        Assert.Equal(M("1.01"), Fee("TOPUPNET", "67.00"));     // exactly 1.005 -> 1.01 (half up)
        Assert.Equal(M("15.00"), Fee("TOPUPNET", "1000.10"));  // 15.0015 -> 15.00 (rounds down)
    }

    // --- Tiered fee: internet ---
    [Fact]
    public void InternetFeeIs2UpTo200()
    {
        Assert.Equal(M("2.00"), Fee("NETCO", "50.00"));
        Assert.Equal(M("2.00"), Fee("NETCO", "200.00"));   // the boundary belongs to the lower tier
    }

    [Fact]
    public void InternetFeeIs4Above200()
    {
        Assert.Equal(M("4.00"), Fee("NETCO", "200.01"));
        Assert.Equal(M("4.00"), Fee("NETCO", "1000.00"));
    }

    // --- Promotion: fee is 0 for the chosen biller only, inside the date range (inclusive) ---
    [Fact]
    public void PromotionMakesTheChosenBillerFree() => Assert.Equal(Money.Zero, Fee("ELECTROCO", "350.00", "2026-12-16"));

    [Fact]
    public void PromotionBoundariesAreInclusive()
    {
        Assert.Equal(Money.Zero, Fee("ELECTROCO", "350.00", "2026-12-01"));
        Assert.Equal(Money.Zero, Fee("ELECTROCO", "350.00", "2026-12-31"));
    }

    [Fact]
    public void NoPromotionOutsideThePeriod()
    {
        Assert.Equal(M("2.50"), Fee("ELECTROCO", "350.00", "2026-11-30"));
        Assert.Equal(M("2.50"), Fee("ELECTROCO", "350.00", "2027-01-01"));
    }

    [Fact]
    public void PromotionDoesNotAffectOtherBillers() => Assert.Equal(M("2.50"), Fee("AQUACO", "350.00", "2026-12-16"));

    [Fact]
    public void WorksWithoutAnyPromotionConfigured()
    {
        var calc = new FeeCalculator(BusinessRules.Default());
        Assert.Equal(M("2.50"), calc.Fee("ELECTROCO", M("10"), new DateOnly(2026, 12, 16)));
    }

    // --- Bad input ---
    [Fact]
    public void UnknownBillerIsAnError() => Assert.Throws<InvalidOperationException>(() => Fee("NOPE", "100.00"));

    [Fact]
    public void NonPositiveAmountIsAnError()
    {
        Assert.Throws<ArgumentException>(() => Fee("ELECTROCO", "0.00"));
        Assert.Throws<ArgumentException>(() => Fee("ELECTROCO", "-5.00"));
    }

    // --- Agent commission: 40% of the fee ---
    [Fact]
    public void AgentCommissionIs40PercentOfFee()
    {
        Assert.Equal(M("1.00"), _calc.AgentCommission(M("2.50")));
        Assert.Equal(M("0.60"), _calc.AgentCommission(M("1.50")));
    }

    [Fact]
    public void AgentCommissionRoundsHalfUp()
    {
        Assert.Equal(M("0.90"), _calc.AgentCommission(M("2.26")));   // 0.904
        Assert.Equal(M("0.05"), _calc.AgentCommission(M("0.13")));   // 0.052
        Assert.Equal(Money.Zero, _calc.AgentCommission(M("0.01")));  // 0.004
    }

    [Fact]
    public void NoCommissionOnAPromotionFreePayment() => Assert.Equal(Money.Zero, _calc.AgentCommission(Money.Zero));

    // --- FR-24: an admin changes a fee without redeploying ---
    [Fact]
    public void ReloadedValuesApplyImmediately()
    {
        var rules = BusinessRules.Default();
        var calc = new FeeCalculator(rules);
        Assert.Equal(M("2.50"), calc.Fee("AQUACO", M("10"), new DateOnly(2026, 11, 15)));

        var changed = BusinessRules.Default();
        changed.Fees["AQUACO"].Amount = 3.00m;
        changed.AgentCommissionPercent = 50m;
        calc.Reload(changed);

        Assert.Equal(M("3.00"), calc.Fee("AQUACO", M("10"), new DateOnly(2026, 11, 15)));
        Assert.Equal(M("1.50"), calc.AgentCommission(M("3.00")));
    }
}
