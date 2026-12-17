
using PayLink.Domain.Entities;
using Xunit;

namespace PayLink.Tests.Domain;

public class WalletTests
{
    private static readonly Guid UserId =
        Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static readonly Guid PaymentId =
        Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static Wallet CreateFundedWallet()
    {
        var wallet = new Wallet(Guid.NewGuid(), UserId);
        wallet.Deposit(100m, PaymentId);
        return wallet;
    }

    [Fact]
    public void Constructor_ShouldAssignUserId()
    {
        var wallet = new Wallet(Guid.NewGuid(), UserId);

        Assert.Equal(UserId, wallet.UserId);
    }

    [Fact]
    public void Constructor_WithEmptyUserId_ShouldThrowException()
    {
        Assert.Throws<ArgumentException>(
            () => new Wallet(Guid.NewGuid(), Guid.Empty));
    }

    [Fact]
    public void Deposit_ShouldIncreaseAvailableBalance()
    {
        var wallet = CreateFundedWallet();

        Assert.Equal(100m, wallet.AvailableBalance);
        Assert.Equal(0m, wallet.HeldBalance);
    }

    [Fact]
    public void HoldFunds_ShouldMoveAmountToHeldBalance()
    {
        var wallet = CreateFundedWallet();

        wallet.HoldFunds(30m, PaymentId);

        Assert.Equal(70m, wallet.AvailableBalance);
        Assert.Equal(30m, wallet.HeldBalance);
    }

    [Fact]
    public void HoldFunds_WithInsufficientBalance_ShouldThrowException()
    {
        var wallet = CreateFundedWallet();

        Assert.Throws<InvalidOperationException>(
            () => wallet.HoldFunds(150m, PaymentId));
    }

    [Fact]
    public void CaptureFunds_ShouldRemoveAmountFromHeldBalance()
    {
        var wallet = CreateFundedWallet();

        wallet.HoldFunds(30m, PaymentId);
        wallet.CaptureFunds(30m, PaymentId);

        Assert.Equal(70m, wallet.AvailableBalance);
        Assert.Equal(0m, wallet.HeldBalance);
    }

    [Fact]
    public void ReleaseFunds_ShouldReturnAmountToAvailableBalance()
    {
        var wallet = CreateFundedWallet();

        wallet.HoldFunds(30m, PaymentId);
        wallet.ReleaseFunds(30m, PaymentId);

        Assert.Equal(100m, wallet.AvailableBalance);
        Assert.Equal(0m, wallet.HeldBalance);
    }

    [Fact]
    public void CaptureFunds_WithInsufficientHeldBalance_ShouldThrowException()
    {
        var wallet = CreateFundedWallet();

        wallet.HoldFunds(20m, PaymentId);

        Assert.Throws<InvalidOperationException>(
            () => wallet.CaptureFunds(30m, PaymentId));
    }

    [Fact]
    public void ReleaseFunds_WithInsufficientHeldBalance_ShouldThrowException()
    {
        var wallet = CreateFundedWallet();

        wallet.HoldFunds(20m, PaymentId);

        Assert.Throws<InvalidOperationException>(
            () => wallet.ReleaseFunds(30m, PaymentId));
    }

    [Fact]
    public void HoldFunds_WithZeroAmount_ShouldThrowException()
    {
        var wallet = CreateFundedWallet();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => wallet.HoldFunds(0m, PaymentId));
    }

    [Fact]
    public void HoldFunds_TwiceForSamePayment_ShouldThrowException()
    {
        var wallet = CreateFundedWallet();

        wallet.HoldFunds(30m, PaymentId);

        Assert.Throws<InvalidOperationException>(
            () => wallet.HoldFunds(30m, PaymentId));
    }

    [Fact]
    public void CaptureFunds_TwiceForSamePayment_ShouldThrowException()
    {
        var wallet = CreateFundedWallet();

        wallet.HoldFunds(30m, PaymentId);
        wallet.CaptureFunds(30m, PaymentId);

        Assert.Throws<InvalidOperationException>(
            () => wallet.CaptureFunds(30m, PaymentId));
    }

    [Fact]
    public void ReleaseFunds_TwiceForSamePayment_ShouldThrowException()
    {
        var wallet = CreateFundedWallet();

        wallet.HoldFunds(30m, PaymentId);
        wallet.ReleaseFunds(30m, PaymentId);

        Assert.Throws<InvalidOperationException>(
            () => wallet.ReleaseFunds(30m, PaymentId));
    }
}
