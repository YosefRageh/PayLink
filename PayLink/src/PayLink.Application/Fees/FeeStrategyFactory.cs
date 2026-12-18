using PayLink.Application.Configuration;
using PayLink.Domain;

namespace PayLink.Application.Fees;

/// <summary>FACTORY: reads the business rules and builds the right strategy for a biller.</summary>
public sealed class FeeStrategyFactory
{
    private readonly BusinessRules _rules;

    public FeeStrategyFactory(BusinessRules rules) => _rules = rules;

    public IFeeStrategy Create(string biller)
    {
        if (!_rules.Fees.TryGetValue(biller, out var rule))
            throw new InvalidOperationException($"Unknown biller: {biller}");

        IFeeStrategy strategy = rule.Type.ToLowerInvariant() switch
        {
            "fixed" => new FixedFee(Money.Of(rule.Amount)),
            "percentage" => new PercentageFee(rule.Percent, Money.Of(rule.Min)),
            "tiered" => new TieredFee(rule.Tiers),
            _ => throw new InvalidOperationException($"Unknown fee type '{rule.Type}' for {biller}")
        };

        // the promotion only applies to the one chosen biller
        if (_rules.Promotion is { } promo && promo.Biller == biller)
            strategy = new PromotionFee(strategy, promo.Start, promo.End);

        return strategy;
    }
}
