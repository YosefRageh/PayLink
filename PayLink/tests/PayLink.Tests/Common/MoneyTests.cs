using PayLink.Domain;
using Xunit;

namespace PayLink.Tests.Common;

public class MoneyTests
{
    [Fact]
    public void ParsesWholeAndDecimalAmounts()
    {
        Assert.Equal(350m, Money.Parse("350").Amount);
        Assert.Equal(350.5m, Money.Parse("350.5").Amount);
        Assert.Equal(2.50m, Money.Parse("2.50").Amount);
        Assert.Equal(0.05m, Money.Parse("0.05").Amount);
    }

    [Fact]
    public void RejectsMoreThanTwoDecimalsInsteadOfRounding()
    {
        Assert.Throws<ArgumentException>(() => Money.Parse("1.005"));
        Assert.Throws<ArgumentException>(() => Money.Of(1.005m));
    }

    [Fact]
    public void RejectsGarbage()
    {
        Assert.Throws<FormatException>(() => Money.Parse(""));
        Assert.Throws<FormatException>(() => Money.Parse("abc"));
        Assert.Throws<FormatException>(() => Money.Parse("1.2.3"));
        Assert.Throws<FormatException>(() => Money.Parse("-"));
    }

    [Fact]
    public void FormatsWithTwoDecimals()
    {
        Assert.Equal("352.50", Money.Parse("352.5").ToString());
        Assert.Equal("0.05", Money.Parse("0.05").ToString());
        Assert.Equal("-1.50", Money.Parse("-1.5").ToString());
        Assert.Equal("0.00", Money.Zero.ToString());
    }

    [Fact]
    public void ArithmeticIsExact()
    {
        // 0.10 + 0.20 is the classic floating point bug; with decimal it is exactly 0.30.
        Assert.Equal(Money.Parse("0.30"), Money.Parse("0.10") + Money.Parse("0.20"));
        Assert.Equal(Money.Parse("352.50"), Money.Parse("350.00") + Money.Parse("2.50"));
        Assert.Equal(Money.Parse("-2.50"), Money.Parse("5.00") - Money.Parse("7.50"));
        Assert.Equal(Money.Parse("-2.50"), -Money.Parse("2.50"));
    }

    [Fact]
    public void EqualityIgnoresTrailingZeros()
    {
        Assert.Equal(Money.Parse("2.5"), Money.Parse("2.50"));
        Assert.Equal(Money.Zero, Money.Parse("0.00"));
    }

    [Fact]
    public void Comparisons()
    {
        Assert.True(Money.Parse("4.99") < Money.Parse("5.00"));
        Assert.True(Money.Parse("10000.01") > Money.Parse("10000"));
        Assert.True(Money.Parse("5.00") <= Money.Parse("5"));
        Assert.True(Money.Parse("5.00") >= Money.Parse("5"));
    }

    [Fact]
    public void RoundingIsHalfUp()
    {
        Assert.Equal(Money.Parse("2.26"), Money.Round(2.2575m));
        Assert.Equal(Money.Parse("1.01"), Money.Round(1.005m));   // exactly half goes up
        Assert.Equal(Money.Parse("15.00"), Money.Round(15.0015m));
        Assert.Equal(Money.Zero, Money.Round(0.004m));
    }
}
