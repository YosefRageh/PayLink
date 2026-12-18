using System.Text.Json;
using PayLink.Domain;

namespace PayLink.Application.Configuration;

/// <summary>
/// Every business number from the brief (section 2.6). They live in configuration, never in code (FR-24).
/// Bind it from appsettings.json ("BusinessRules" section) or load it with <see cref="BusinessRulesLoader"/>.
/// </summary>
public sealed class BusinessRules
{
    /// <summary>Fee rule per biller id (ELECTROCO, AQUACO, TOPUPNET, NETCO ...).</summary>
    public Dictionary<string, FeeRule> Fees { get; set; } = new();

    /// <summary>During the promotion the fee is 0 for ONE biller (optional).</summary>
    public PromotionRule? Promotion { get; set; }

    /// <summary>Agent commission as a percentage of the service fee.</summary>
    public decimal AgentCommissionPercent { get; set; } = 40m;

    public LimitRules Limits { get; set; } = new();
    public VelocityRules Velocity { get; set; } = new();

    /// <summary>The numbers of the brief, without any promotion.</summary>
    public static BusinessRules Default() => new()
    {
        Fees = new Dictionary<string, FeeRule>
        {
            ["ELECTROCO"] = new() { Type = "fixed", Amount = 2.50m },
            ["AQUACO"] = new() { Type = "fixed", Amount = 2.50m },
            ["TOPUPNET"] = new() { Type = "percentage", Percent = 1.5m, Min = 1.00m },
            ["NETCO"] = new()
            {
                Type = "tiered",
                Tiers = { new FeeTier { UpTo = 200m, Fee = 2.00m }, new FeeTier { UpTo = null, Fee = 4.00m } }
            }
        },
        AgentCommissionPercent = 40m
    };
}

/// <summary>Type is "fixed", "percentage" or "tiered".</summary>
public sealed class FeeRule
{
    public string Type { get; set; } = "fixed";
    public decimal Amount { get; set; }                    // fixed
    public decimal Percent { get; set; }                   // percentage: 1.5 means 1.5%
    public decimal Min { get; set; }                       // percentage: minimum fee
    public List<FeeTier> Tiers { get; set; } = new();      // tiered, in order
}

/// <summary>UpTo = null means "everything above the previous tiers".</summary>
public sealed class FeeTier
{
    public decimal? UpTo { get; set; }
    public decimal Fee { get; set; }
}

public sealed class PromotionRule
{
    public string Biller { get; set; } = "";
    public DateOnly Start { get; set; }   // inclusive
    public DateOnly End { get; set; }     // inclusive
}

public sealed record LimitRules
{
    public decimal MinPayment { get; init; } = 5m;
    public decimal MaxPayment { get; init; } = 10_000m;
    public decimal DailyBasic { get; init; } = 5_000m;
    public decimal DailyVerified { get; init; } = 30_000m;

    public decimal DailyFor(VerificationLevel level) =>
        level == VerificationLevel.Verified ? DailyVerified : DailyBasic;
}

/// <summary>More than MaxPayments in WindowSeconds blocks the account for BlockSeconds.</summary>
public sealed record VelocityRules
{
    public int MaxPayments { get; init; } = 5;
    public int WindowSeconds { get; init; } = 60;
    public int BlockSeconds { get; init; } = 600;
}

public static class BusinessRulesLoader
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public static BusinessRules FromJson(string json) =>
        JsonSerializer.Deserialize<BusinessRules>(json, Options)
        ?? throw new InvalidOperationException("Business rules JSON is empty");

    public static BusinessRules FromFile(string path) => FromJson(File.ReadAllText(path));
}
