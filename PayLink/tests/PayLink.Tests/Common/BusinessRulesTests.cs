using PayLink.Application.Configuration;
using PayLink.Domain;
using Xunit;

namespace PayLink.Tests.Common;

public class BusinessRulesTests
{
    // Same content as docs/member2/business-rules.sample.json
    private const string Json = """
    {
      "Fees": {
        "ELECTROCO": { "Type": "fixed", "Amount": 2.50 },
        "AQUACO":    { "Type": "fixed", "Amount": 2.50 },
        "TOPUPNET":  { "Type": "percentage", "Percent": 1.5, "Min": 1.00 },
        "NETCO":     { "Type": "tiered", "Tiers": [ { "UpTo": 200.00, "Fee": 2.00 }, { "UpTo": null, "Fee": 4.00 } ] }
      },
      "Promotion": { "Biller": "ELECTROCO", "Start": "2026-12-01", "End": "2026-12-31" },
      "AgentCommissionPercent": 40,
      "Limits": { "MinPayment": 5.00, "MaxPayment": 10000.00, "DailyBasic": 5000.00, "DailyVerified": 30000.00 },
      "Velocity": { "MaxPayments": 5, "WindowSeconds": 60, "BlockSeconds": 600 }
    }
    """;

    [Fact]
    public void LoadsFeesPromotionAndCommissionFromJson()
    {
        var rules = BusinessRulesLoader.FromJson(Json);
        Assert.Equal(4, rules.Fees.Count);
        Assert.Equal("fixed", rules.Fees["ELECTROCO"].Type);
        Assert.Equal(2.50m, rules.Fees["ELECTROCO"].Amount);
        Assert.Equal(1.5m, rules.Fees["TOPUPNET"].Percent);
        Assert.Equal(2, rules.Fees["NETCO"].Tiers.Count);
        Assert.True(rules.Fees["NETCO"].Tiers[1].UpTo is null);
        Assert.Equal("ELECTROCO", rules.Promotion!.Biller);
        Assert.Equal(new DateOnly(2026, 12, 31), rules.Promotion.End);
        Assert.Equal(40m, rules.AgentCommissionPercent);
    }

    [Fact]
    public void LoadsLimitsAndVelocityFromJson()
    {
        var rules = BusinessRulesLoader.FromJson(Json);
        Assert.Equal(5m, rules.Limits.MinPayment);
        Assert.Equal(10000m, rules.Limits.MaxPayment);
        Assert.Equal(5000m, rules.Limits.DailyFor(VerificationLevel.Basic));
        Assert.Equal(30000m, rules.Limits.DailyFor(VerificationLevel.Verified));
        Assert.Equal(5, rules.Velocity.MaxPayments);
        Assert.Equal(60, rules.Velocity.WindowSeconds);
        Assert.Equal(600, rules.Velocity.BlockSeconds);
    }

    [Fact]
    public void DefaultsMatchTheBrief()
    {
        var rules = BusinessRules.Default();
        Assert.Equal(2.50m, rules.Fees["AQUACO"].Amount);
        Assert.Equal(40m, rules.AgentCommissionPercent);
        Assert.True(rules.Promotion is null);
        Assert.Equal(5000m, rules.Limits.DailyBasic);
    }
}
