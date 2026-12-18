using System.Globalization;
using PayLink.Application.Payments;
using PayLink.Domain.Constants;

namespace PayLink.Tests.Application;

public class PaymentFeeCalculatorTests
{
    private static decimal D(string value) =>
        decimal.Parse(value, CultureInfo.InvariantCulture);

    [Theory]
    [InlineData("100", "2.50")]
    [InlineData("200", "2.50")]
    public void ElectricityAndWater_ShouldUseFixedFee(
        string amount,
        string expected)
    {
        var calculator = new PaymentFeeCalculator(new FeeConfiguration());

        Assert.Equal(
            D(expected),
            calculator.Calculate(BillerServiceIds.ElectroCo, D(amount)));

        Assert.Equal(
            D(expected),
            calculator.Calculate(BillerServiceIds.AquaCo, D(amount)));
    }

    [Theory]
    [InlineData("20", "1")]
    [InlineData("100", "1.50")]
    [InlineData("200", "3")]
    public void Mobile_ShouldUsePercentageAndMinimum(
        string amount,
        string expected)
    {
        var calculator = new PaymentFeeCalculator(new FeeConfiguration());

        Assert.Equal(
            D(expected),
            calculator.Calculate(BillerServiceIds.TopUpNet, D(amount)));
    }

    [Theory]
    [InlineData("5", "2")]
    [InlineData("200", "2")]
    [InlineData("200.01", "4")]
    [InlineData("1000", "4")]
    public void Internet_ShouldUseTieredFee(
        string amount,
        string expected)
    {
        var calculator = new PaymentFeeCalculator(new FeeConfiguration());

        Assert.Equal(
            D(expected),
            calculator.Calculate(BillerServiceIds.NetCo, D(amount)));
    }

    [Fact]
    public void ActivePromotion_ShouldMakeFeeZero()
    {
        var now = new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);
        var configuration = new FeeConfiguration();

        configuration.Promotions.Add(new FeePromotion
        {
            BillerServiceId = BillerServiceIds.ElectroCo,
            StartsAtUtc = now.AddHours(-1),
            EndsAtUtc = now.AddHours(1)
        });

        var calculator = new PaymentFeeCalculator(configuration);

        Assert.Equal(
            0m,
            calculator.Calculate(BillerServiceIds.ElectroCo, 100m, now));
    }

    [Fact]
    public void ExpiredPromotion_ShouldNotChangeFee()
    {
        var now = new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);
        var configuration = new FeeConfiguration();

        configuration.Promotions.Add(new FeePromotion
        {
            BillerServiceId = BillerServiceIds.ElectroCo,
            StartsAtUtc = now.AddDays(-2),
            EndsAtUtc = now.AddDays(-1)
        });

        var calculator = new PaymentFeeCalculator(configuration);

        Assert.Equal(
            2.50m,
            calculator.Calculate(BillerServiceIds.ElectroCo, 100m, now));
    }

    [Fact]
    public void CalculateForService_UsesMappedFeeRuleAndCatalogSpecificPromotion()
    {
        var catalogServiceId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var configuration = new FeeConfiguration
        {
            Promotions =
            {
                new FeePromotion
                {
                    BillerServiceId = catalogServiceId,
                    StartsAtUtc = now.AddMinutes(-1),
                    EndsAtUtc = now.AddMinutes(1)
                }
            }
        };
        var calculator = new PaymentFeeCalculator(configuration);

        Assert.Equal(0m, calculator.CalculateForService(
            catalogServiceId, BillerServiceIds.ElectroCo, 100m, now));
        Assert.Equal(2.50m, calculator.CalculateForService(
            catalogServiceId, BillerServiceIds.ElectroCo, 100m, now.AddMinutes(2)));
    }

    [Fact]
    public void UnsupportedBiller_ShouldThrow()
    {
        var calculator = new PaymentFeeCalculator(new FeeConfiguration());

        Assert.Throws<ArgumentException>(
            () => calculator.Calculate(Guid.NewGuid(), 100m));
    }

    [Theory]
    [InlineData("4.99")]
    [InlineData("10000.01")]
    public void InvalidAmount_ShouldThrow(string amount)
    {
        var calculator = new PaymentFeeCalculator(new FeeConfiguration());

        Assert.Throws<ArgumentOutOfRangeException>(
            () => calculator.Calculate(BillerServiceIds.ElectroCo, D(amount)));
    }
}