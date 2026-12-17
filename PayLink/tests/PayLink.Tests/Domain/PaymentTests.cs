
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

    private static void MoveToStatus(Payment payment, PaymentStatus status)
    {
        if (status == PaymentStatus.Initiated)
            return;

        if (status == PaymentStatus.Rejected ||
            status == PaymentStatus.FundsHeld)
        {
            payment.TransitionTo(status);
            return;
        }

        payment.TransitionTo(PaymentStatus.FundsHeld);

        if (status == PaymentStatus.FundsHeld)
            return;

        payment.TransitionTo(PaymentStatus.SentToBiller);

        if (status == PaymentStatus.SentToBiller)
            return;

        if (status == PaymentStatus.Completed ||
            status == PaymentStatus.Failed ||
            status == PaymentStatus.Unknown)
        {
            payment.TransitionTo(status);
            return;
        }

        if (status == PaymentStatus.Refunded)
        {
            payment.TransitionTo(PaymentStatus.Failed);
            payment.TransitionTo(PaymentStatus.Refunded);
        }
    }

    [Fact]
    public void Constructor_ShouldInitializePaymentProperties()
    {
        var paymentId = Guid.NewGuid();
        var walletId = Guid.NewGuid();
        var billerServiceId = Guid.NewGuid();

        var payment = new Payment(
            paymentId,
            PaymentReference,
            IdempotencyKey,
            walletId,
            billerServiceId,
            PaymentAmount,
            PaymentFee
        );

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
        var payment = CreatePayment();

        Assert.Equal(ExpectedTotal, payment.Total);
    }

    [Fact]
    public void Constructor_ShouldSetInitialStatusToInitiated()
    {
        var payment = CreatePayment();

        Assert.Equal(PaymentStatus.Initiated, payment.Status);
    }

    [Theory]
    [InlineData(PaymentStatus.Initiated, PaymentStatus.FundsHeld)]
    [InlineData(PaymentStatus.Initiated, PaymentStatus.Rejected)]
    [InlineData(PaymentStatus.FundsHeld, PaymentStatus.SentToBiller)]
    [InlineData(PaymentStatus.SentToBiller, PaymentStatus.Completed)]
    [InlineData(PaymentStatus.SentToBiller, PaymentStatus.Failed)]
    [InlineData(PaymentStatus.SentToBiller, PaymentStatus.Unknown)]
    [InlineData(PaymentStatus.Unknown, PaymentStatus.Completed)]
    [InlineData(PaymentStatus.Unknown, PaymentStatus.Failed)]
    [InlineData(PaymentStatus.Failed, PaymentStatus.Refunded)]
    public void TransitionTo_ShouldAllowValidTransitions(
        PaymentStatus initialStatus,
        PaymentStatus newStatus)
    {
        var payment = CreatePayment();

        MoveToStatus(payment, initialStatus);
        payment.TransitionTo(newStatus);

        Assert.Equal(newStatus, payment.Status);
    }

    [Theory]
    [InlineData(PaymentStatus.Initiated, PaymentStatus.Completed)]
    [InlineData(PaymentStatus.FundsHeld, PaymentStatus.Failed)]
    [InlineData(PaymentStatus.SentToBiller, PaymentStatus.Refunded)]
    [InlineData(PaymentStatus.Completed, PaymentStatus.Failed)]
    [InlineData(PaymentStatus.Rejected, PaymentStatus.FundsHeld)]
    [InlineData(PaymentStatus.Refunded, PaymentStatus.Completed)]
    [InlineData(PaymentStatus.Unknown, PaymentStatus.Refunded)]
    public void TransitionTo_ShouldRejectInvalidTransitions(
        PaymentStatus initialStatus,
        PaymentStatus newStatus)
    {
        var payment = CreatePayment();

        MoveToStatus(payment, initialStatus);

        Assert.Throws<InvalidOperationException>(
            () => payment.TransitionTo(newStatus));

        Assert.Equal(initialStatus, payment.Status);
    }
}
