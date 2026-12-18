using PayLink.Application.Configuration;
using PayLink.Domain;

namespace PayLink.Application.Fees;

/// <summary>Calculates the PayLink service fee and the agent commission from <see cref="BusinessRules"/>.</summary>
public sealed class FeeCalculator
{
    private readonly object _gate = new();
    private BusinessRules _rules;

    public FeeCalculator(BusinessRules rules) => _rules = rules;

    /// <summary>Service fee for one payment. Throws ArgumentException if amount &lt;= 0, InvalidOperationException for an unknown biller.</summary>
    public Money Fee(string biller, Money amount, DateOnly date)
    {
        if (amount <= Money.Zero) throw new ArgumentException("amount must be positive", nameof(amount));
        return new FeeStrategyFactory(Current()).Create(biller).Calculate(amount, date);
    }

    /// <summary>Agent commission: a configured share of the service fee, rounded half up.</summary>
    public Money AgentCommission(Money fee) => Money.Round(fee.Amount * Current().AgentCommissionPercent / 100m);

    /// <summary>FR-24: swap in new fee values without restarting.</summary>
    public void Reload(BusinessRules rules)
    {
        lock (_gate) _rules = rules;
    }

    private BusinessRules Current()
    {
        lock (_gate) return _rules;
    }
}
