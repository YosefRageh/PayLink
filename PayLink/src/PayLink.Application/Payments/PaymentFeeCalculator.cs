using PayLink.Domain.Constants;
using PayLink.Domain.Entities;

namespace PayLink.Application.Payments;

public sealed class FeeConfiguration
{
    public decimal ElectricityWaterFixedFee { get; set; } = 2.50m;
    public decimal MobilePercentage { get; set; } = 0.015m;
    public decimal MobileMinimumFee { get; set; } = 1m;
    public decimal InternetThreshold { get; set; } = 200m;
    public decimal InternetLowFee { get; set; } = 2m;
    public decimal InternetHighFee { get; set; } = 4m;

    public List<FeePromotion> Promotions { get; set; } = new();
}

public sealed class FeePromotion
{
    public Guid BillerServiceId { get; set; }
    public DateTimeOffset StartsAtUtc { get; set; }
    public DateTimeOffset EndsAtUtc { get; set; }
}

public sealed class PaymentFeeCalculator
{
    private readonly FeeConfiguration _configuration;

    public PaymentFeeCalculator(FeeConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        if (_configurationHasInvalidValues(configuration))
            throw new ArgumentException("Fee configuration contains invalid values.");

        _configuration = configuration;
    }

    private static bool _configurationHasInvalidValues(FeeConfiguration configuration)
    {
        return configuration.ElectricityWaterFixedFee < 0 ||
               configuration.MobilePercentage < 0 ||
               configuration.MobileMinimumFee < 0 ||
               configuration.InternetThreshold < 0 ||
               configuration.InternetLowFee < 0 ||
               configuration.InternetHighFee < 0;
    }

    public decimal Calculate(
        Guid billerServiceId,
        decimal amount,
        DateTimeOffset? atUtc = null) =>
        CalculateForService(billerServiceId, billerServiceId, amount, atUtc);

    public decimal CalculateForService(
        Guid billerServiceId,
        Guid feeRuleServiceId,
        decimal amount,
        DateTimeOffset? atUtc = null)
    {
        if (billerServiceId == Guid.Empty || feeRuleServiceId == Guid.Empty)
            throw new ArgumentException("Biller service IDs are required.");

        if (amount < Payment.MinimumAmount ||
            amount > Payment.MaximumAmount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(amount),
                $"Amount must be between {Payment.MinimumAmount} and {Payment.MaximumAmount} EGP.");
        }

        var now = (atUtc ?? DateTimeOffset.UtcNow).ToUniversalTime();

        if (_configuration.Promotions.Any(promotion =>
                (promotion.BillerServiceId == billerServiceId ||
                 promotion.BillerServiceId == feeRuleServiceId) &&
                promotion.StartsAtUtc <= promotion.EndsAtUtc &&
                now >= promotion.StartsAtUtc &&
                now <= promotion.EndsAtUtc))
        {
            return 0m;
        }

        return feeRuleServiceId switch
        {
            var id when id == BillerServiceIds.ElectroCo ||
                        id == BillerServiceIds.AquaCo =>
                _configuration.ElectricityWaterFixedFee,

            var id when id == BillerServiceIds.TopUpNet =>
                Math.Max(
                    _configuration.MobileMinimumFee,
                    amount * _configuration.MobilePercentage),

            var id when id == BillerServiceIds.NetCo =>
                amount <= _configuration.InternetThreshold
                    ? _configuration.InternetLowFee
                    : _configuration.InternetHighFee,

            _ => throw new ArgumentException(
                "No fee rule is configured for this biller.",
                nameof(billerServiceId))
        };
    }
}