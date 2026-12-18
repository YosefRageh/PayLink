using PayLink.Application.Configuration;
using PayLink.Domain;

namespace PayLink.Application.Fees;

/// <summary>
/// STRATEGY pattern: one class per way of calculating a fee.
/// Problem it solves: a new fee type or biller must not mean editing one long switch.
/// </summary>
public interface IFeeStrategy
{
    /// <param name="amount">Always greater than 0 (validated by <see cref="FeeCalculator"/>).</param>
    Money Calculate(Money amount, DateOnly date);
}

public sealed class FixedFee : IFeeStrategy
{
    private readonly Money _fee;
    public FixedFee(Money fee) => _fee = fee;
    public Money Calculate(Money amount, DateOnly date) => _fee;
}

/// <summary>A percentage of the amount with a minimum, rounded half up (mobile top-up: 1.5%, minimum 1 EGP).</summary>
public sealed class PercentageFee : IFeeStrategy
{
    private readonly decimal _percent;
    private readonly Money _minimum;

    public PercentageFee(decimal percent, Money minimum)
    {
        _percent = percent;
        _minimum = minimum;
    }

    public Money Calculate(Money amount, DateOnly date)
    {
        var fee = Money.Round(amount.Amount * _percent / 100m);
        return fee < _minimum ? _minimum : fee;
    }
}

/// <summary>Tiers are checked in order: the first one whose limit is &gt;= the amount wins (null limit = the rest).</summary>
public sealed class TieredFee : IFeeStrategy
{
    private readonly IReadOnlyList<FeeTier> _tiers;
    public TieredFee(IReadOnlyList<FeeTier> tiers) => _tiers = tiers;

    public Money Calculate(Money amount, DateOnly date)
    {
        foreach (var tier in _tiers)
            if (tier.UpTo is null || amount.Amount <= tier.UpTo)
                return Money.Of(tier.Fee);
        throw new InvalidOperationException($"No fee tier matches {amount}");
    }
}

/// <summary>
/// DECORATOR: wraps any strategy and makes it free between two dates (inclusive).
/// The promotion does not need to know what kind of fee it is switching off.
/// </summary>
public sealed class PromotionFee : IFeeStrategy
{
    private readonly IFeeStrategy _inner;
    private readonly DateOnly _start;
    private readonly DateOnly _end;

    public PromotionFee(IFeeStrategy inner, DateOnly start, DateOnly end)
    {
        _inner = inner;
        _start = start;
        _end = end;
    }

    public Money Calculate(Money amount, DateOnly date) =>
        date >= _start && date <= _end ? Money.Zero : _inner.Calculate(amount, date);
}
