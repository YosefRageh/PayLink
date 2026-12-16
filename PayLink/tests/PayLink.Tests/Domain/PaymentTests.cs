
using System;
using PayLink.Domain.Entities;
using PayLink.Domain.Enums;
using Xunit;

namespace PayLink.Tests.Domain;

public class PaymentTests
{
    private const string PaymentReference = "PAY-2026-0001";
    private const string IdempotencyKey = "IDEMPOTENCY-001";

    private const decimal PaymentAmount = 350.00m;
    private const decimal PaymentFee = 2.50m;
    private const decimal ExpectedTotal = 352.50m;

    private static Payment CreatePayment()
    {
        return new Payment(
            Guid.NewGuid(),
            PaymentReference,
            IdempotencyKey,
            Guid.NewGuid(),
            Guid.NewGuid(),
            PaymentAmount,
            PaymentFee
        );
    }

    [Fact]
    public void Constructor_ShouldInitializePaymentProperties()
    {
        // Arrange
        var paymentId = Guid.NewGuid();
        var walletId = Guid.NewGuid();
        var billerServiceId = Guid.NewGuid();

        // Act
        var payment = new Payment(
            paymentId,
            PaymentReference,
            IdempotencyKey,
            walletId,
            billerServiceId,
            PaymentAmount,
            PaymentFee
        );

        // Assert
        Assert.Equal(paymentId, payment.Id);
        Assert.Equal(PaymentReference, payment.Reference);
        Assert.Equal(IdempotencyKey, payment.IdempotencyKey);
        Assert.Equal(walletId, payment.WalletId);
        Assert.Equal(billerServiceId, payment.BillerServiceId);
        Assert.Equal(PaymentAmount, payment.Amount);
        Assert.Equal(PaymentFee, payment.Fee);
    }

    [Fact]
    public void Constructor_ShouldCalculateTotalCorrectly()
    {
        // Arrange & Act
        var payment = CreatePayment();

        // Assert
        Assert.Equal(ExpectedTotal, payment.Total);
    }

    [Fact]
    public void Constructor_ShouldSetInitialStatusToInitiated()
    {
        // Arrange & Act
        var payment = CreatePayment();

        // Assert
        Assert.Equal(PaymentStatus.Initiated, payment.Status);
    }
}
