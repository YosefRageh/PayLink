using PayLink.Domain.Entities;
using Xunit;

namespace PayLink.Tests.Domain;

public class HardCaseTests
{
    private static Payment Payment(decimal amount, decimal fee) =>
        new(Guid.NewGuid(), "PAY-HARD-001", Guid.NewGuid().ToString(),
            Guid.NewGuid(), Guid.NewGuid(), amount, fee);

    [Fact]
    public void AmountBelowMinimum_IsRejected() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Payment(4.99m, 0m));

    [Fact]
    public void AmountAboveMaximum_IsRejected() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Payment(10000.01m, 0m));

    [Fact]
    public void NegativeFee_IsRejected() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Payment(100m, -1m));

    [Fact]
    public void TotalOverflow_IsRejected() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Payment(10000m, decimal.MaxValue));

    [Fact]
    public void DuplicateDeposit_IsRejectedWithoutChangingBalance()
    {
        var wallet = new Wallet(Guid.NewGuid(), Guid.NewGuid());
        var paymentId = Guid.NewGuid();
        wallet.Deposit(100m, paymentId);

        Assert.Throws<InvalidOperationException>(() => wallet.Deposit(100m, paymentId));
        Assert.Equal(100m, wallet.AvailableBalance);
    }

    [Fact]
    public void CaptureOfWrongAmount_IsRejectedAndHoldRemains()
    {
        var wallet = new Wallet(Guid.NewGuid(), Guid.NewGuid());
        wallet.Deposit(100m, Guid.NewGuid());
        var paymentId = Guid.NewGuid();
        wallet.HoldFunds(40m, paymentId);

        Assert.Throws<InvalidOperationException>(() => wallet.CaptureFunds(30m, paymentId));
        Assert.Equal(60m, wallet.AvailableBalance);
        Assert.Equal(40m, wallet.HeldBalance);
    }

    [Fact]
    public void ReleaseOfWrongAmount_IsRejectedAndHoldRemains()
    {
        var wallet = new Wallet(Guid.NewGuid(), Guid.NewGuid());
        wallet.Deposit(100m, Guid.NewGuid());
        var paymentId = Guid.NewGuid();
        wallet.HoldFunds(40m, paymentId);

        Assert.Throws<InvalidOperationException>(() => wallet.ReleaseFunds(30m, paymentId));
        Assert.Equal(60m, wallet.AvailableBalance);
        Assert.Equal(40m, wallet.HeldBalance);
    }

    [Fact]
    public void CapturingOnePayment_DoesNotReleaseAnotherPaymentHold()
    {
        var wallet = new Wallet(Guid.NewGuid(), Guid.NewGuid());
        wallet.Deposit(100m, Guid.NewGuid());
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        wallet.HoldFunds(30m, first);
        wallet.HoldFunds(20m, second);

        wallet.CaptureFunds(30m, first);

        Assert.Equal(50m, wallet.AvailableBalance);
        Assert.Equal(20m, wallet.HeldBalance);
    }
}
