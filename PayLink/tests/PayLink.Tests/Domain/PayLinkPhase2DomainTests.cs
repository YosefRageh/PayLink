using PayLink.Domain.Constants;
using PayLink.Domain.Entities;
using PayLink.Domain.Enums;

namespace PayLink.Tests.Domain;

public sealed class PayLinkPhase2DomainTests
{
    [Fact]
    public void Wallet_RefundAfterCapture_RestoresTheCustomerBalance()
    {
        var wallet = new Wallet(Guid.NewGuid(), Guid.NewGuid());
        var openingPaymentId = Guid.NewGuid();
        var paymentId = Guid.NewGuid();
        wallet.Deposit(500m, openingPaymentId);
        wallet.HoldFunds(102.50m, paymentId);
        wallet.CaptureFunds(102.50m, paymentId);

        wallet.RefundFunds(102.50m, paymentId);

        Assert.Equal(500m, wallet.AvailableBalance);
        Assert.Equal(0m, wallet.HeldBalance);
        Assert.Contains(wallet.Entries, entry => entry.PaymentId == paymentId && entry.Type == LedgerEntryType.Refund);
    }

    [Fact]
    public void Wallet_CannotRefundTheSamePaymentTwice()
    {
        var wallet = new Wallet(Guid.NewGuid(), Guid.NewGuid());
        var paymentId = Guid.NewGuid();
        wallet.Deposit(100m, Guid.NewGuid());
        wallet.HoldFunds(50m, paymentId);
        wallet.CaptureFunds(50m, paymentId);
        wallet.RefundFunds(50m, paymentId);

        Assert.Throws<InvalidOperationException>(() => wallet.RefundFunds(50m, paymentId));
    }

    [Fact]
    public void Wallet_IncrementsBalanceVersionForEveryLedgerMutation()
    {
        var wallet = new Wallet(Guid.NewGuid(), Guid.NewGuid());
        var paymentId = Guid.NewGuid();

        wallet.Deposit(100m, Guid.NewGuid());
        Assert.Equal(1, wallet.BalanceVersion);
        wallet.HoldFunds(40m, paymentId);
        Assert.Equal(2, wallet.BalanceVersion);
        wallet.CaptureFunds(40m, paymentId);
        Assert.Equal(3, wallet.BalanceVersion);
    }

    [Fact]
    public void Payment_CompletedPaymentCanTransitionToRefunded()
    {
        var payment = CreatePayment();
        payment.TransitionTo(PaymentStatus.FundsHeld);
        payment.TransitionTo(PaymentStatus.SentToBiller);
        payment.TransitionTo(PaymentStatus.Completed);

        payment.TransitionTo(PaymentStatus.Refunded);

        Assert.Equal(PaymentStatus.Refunded, payment.Status);
    }

    [Fact]
    public void Payment_AgentAssignmentCanBeRepeatedButNotChanged()
    {
        var payment = CreatePayment();
        var agentId = Guid.NewGuid();
        payment.AssignAgent(agentId);
        payment.AssignAgent(agentId);

        Assert.Equal(agentId, payment.AgentUserId);
        Assert.Throws<InvalidOperationException>(() => payment.AssignAgent(Guid.NewGuid()));
    }

    [Fact]
    public void User_TemporaryBlockExpiresAndPermanentBlockDoesNotExpireAutomatically()
    {
        var user = new User("Test Customer", "01000000000");
        user.TemporarilyBlock(TimeSpan.FromMinutes(10));
        var blockedUntil = user.BlockedUntilUtc!.Value;

        Assert.False(user.UnblockIfExpired(blockedUntil.AddMinutes(-1)));
        Assert.True(user.UnblockIfExpired(blockedUntil.AddSeconds(1)));
        Assert.False(user.Blocked);

        user.BlockAccount();
        Assert.False(user.UnblockIfExpired(DateTime.UtcNow.AddYears(1)));
        Assert.True(user.Blocked);
        user.UnblockAccount();
        Assert.False(user.Blocked);
    }

    [Fact]
    public void BillerService_CanBeDisabledEnabledAndUpdated()
    {
        var service = new BillerService(BillerServiceIds.ElectroCo, "ElectroCo", "Electricity", "Electricity", "REST/JSON");
        service.Disable();
        Assert.False(service.IsActive);
        service.Update("ElectroCo", "Electricity Bill", "Electricity", "REST/JSON v2");
        service.Enable();

        Assert.True(service.IsActive);
        Assert.Equal("Electricity Bill", service.ServiceName);
        Assert.Equal("REST/JSON v2", service.Protocol);
    }

    [Fact]
    public void PlatformSetting_UpdatesValueAndRejectsEmptyValues()
    {
        var setting = new PlatformSetting("Fees.ElectricityWaterFixedFee", "2.50");
        setting.Update("3.00");

        Assert.Equal("3.00", setting.Value);
        Assert.Throws<ArgumentException>(() => setting.Update(" "));
    }

    [Fact]
    public void RefundRequest_CannotBeReviewedMoreThanOnce()
    {
        var request = new RefundRequest(Guid.NewGuid(), Guid.NewGuid(), "Duplicate bill payment");
        request.Approve("Support", "Verified by settlement.");

        Assert.Equal("Approved", request.Status);
        Assert.Throws<InvalidOperationException>(() => request.Reject("Support"));
    }

    private static Payment CreatePayment() => new(
        Guid.NewGuid(),
        "PAY-PHASE2-DOMAIN",
        Guid.NewGuid().ToString("N"),
        Guid.NewGuid(),
        BillerServiceIds.ElectroCo,
        100m,
        2.50m);
}
