using System.Globalization;

namespace PayLink.Domain;

/// <summary>
/// An exact amount of money in EGP. It wraps <see cref="decimal"/> (never float/double) and
/// always holds at most 2 decimal places (piasters).
/// </summary>
public readonly record struct Money : IComparable<Money>
{
    public decimal Amount { get; }

    private Money(decimal amount) => Amount = amount;

    public static Money Zero => default;

    /// <summary>Creates money from a decimal. More than 2 decimals is an error: we never round input silently.</summary>
    public static Money Of(decimal amount)
    {
        if (decimal.Round(amount, 2) != amount)
            throw new ArgumentException($"Money has at most 2 decimals: {amount}", nameof(amount));
        return new Money(amount);
    }

    /// <summary>Parses "350", "350.5", "350.50". FormatException for garbage, ArgumentException for 3+ decimals.</summary>
    public static Money Parse(string text)
    {
        if (!decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var value))
            throw new FormatException($"Not a valid amount: '{text}'");
        return Of(value);
    }

    /// <summary>Rounds a calculated value to 2 decimals, half up (0.005 becomes 0.01).</summary>
    public static Money Round(decimal value) => new(Math.Round(value, 2, MidpointRounding.AwayFromZero));

    public static Money operator +(Money a, Money b) => new(a.Amount + b.Amount);
    public static Money operator -(Money a, Money b) => new(a.Amount - b.Amount);
    public static Money operator -(Money a) => new(-a.Amount);
    public static bool operator <(Money a, Money b) => a.Amount < b.Amount;
    public static bool operator >(Money a, Money b) => a.Amount > b.Amount;
    public static bool operator <=(Money a, Money b) => a.Amount <= b.Amount;
    public static bool operator >=(Money a, Money b) => a.Amount >= b.Amount;

    public int CompareTo(Money other) => Amount.CompareTo(other.Amount);

    public override string ToString() => Amount.ToString("0.00", CultureInfo.InvariantCulture);
}
