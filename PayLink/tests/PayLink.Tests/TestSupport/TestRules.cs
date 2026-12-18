using PayLink.Application.Configuration;

namespace PayLink.Tests.TestSupport;

public static class TestRules
{
    /// <summary>The numbers of the brief plus a December 2026 promotion on ElectroCo.</summary>
    public static BusinessRules Create()
    {
        var rules = BusinessRules.Default();
        rules.Promotion = new PromotionRule
        {
            Biller = "ELECTROCO",
            Start = new DateOnly(2026, 12, 1),
            End = new DateOnly(2026, 12, 31)
        };
        return rules;
    }
}
