using PayLink.Domain.Entities;
using PayLink.Domain.Enums;

namespace PayLink.Tests.Domain;

public sealed class RefundAndCatalogTests
{
    [Fact]
    public void RefundFunds_WhenPaymentWasCaptured_CreditsWalletOnce()
    {
        var wallet = new Wallet(Guid.NewGuid(), Guid.NewGuid());
        wallet.Deposit(200m, Guid.NewGuid());
        var paymentId = Guid.NewGuid();
        wallet.HoldFunds(102.50m, paymentId);
        wallet.CaptureFunds(102.50m, paymentId);

        wallet.RefundFunds(102.50m, paymentId);

        Assert.Equal(200m, wallet.AvailableBalance);
        Assert.Equal(0m, wallet.HeldBalance);
        Assert.Throws<InvalidOperationException>(() => wallet.RefundFunds(102.50m, paymentId));
    }

    [Fact]
    public void RefundFunds_WhenCapturedAmountDoesNotMatch_LeavesBalanceUnchanged()
    {
        var wallet = new Wallet(Guid.NewGuid(), Guid.NewGuid());
        wallet.Deposit(200m, Guid.NewGuid());
        var paymentId = Guid.NewGuid();
        wallet.HoldFunds(50m, paymentId);
        wallet.CaptureFunds(50m, paymentId);

        Assert.Throws<InvalidOperationException>(() => wallet.RefundFunds(49m, paymentId));
        Assert.Equal(150m, wallet.AvailableBalance);
    }

    [Fact]
    public void CompletedPayment_CanTransitionToRefunded()
    {
        var payment = CreatePayment();
        payment.TransitionTo(PaymentStatus.FundsHeld);
        payment.TransitionTo(PaymentStatus.SentToBiller);
        payment.TransitionTo(PaymentStatus.Completed);

        payment.TransitionTo(PaymentStatus.Refunded);

        Assert.Equal(PaymentStatus.Refunded, payment.Status);
    }

    [Fact]
    public void FailedPayment_CanTransitionToRefundedButUnknownCannot()
    {
        var failed = CreatePayment();
        failed.TransitionTo(PaymentStatus.FundsHeld);
        failed.TransitionTo(PaymentStatus.SentToBiller);
        failed.TransitionTo(PaymentStatus.Failed);
        failed.TransitionTo(PaymentStatus.Refunded);
        Assert.Equal(PaymentStatus.Refunded, failed.Status);

        var unknown = CreatePayment();
        unknown.TransitionTo(PaymentStatus.FundsHeld);
        unknown.TransitionTo(PaymentStatus.SentToBiller);
        unknown.TransitionTo(PaymentStatus.Unknown);
        Assert.Throws<InvalidOperationException>(() => unknown.TransitionTo(PaymentStatus.Refunded));
    }

    [Fact]
    public void WalletFundingPayment_CanBeCompletedWithoutBillerHold()
    {
        var funding = new Payment(Guid.NewGuid(), "TOPUP-001", Guid.NewGuid().ToString(),
            Guid.NewGuid(), PayLink.Domain.Constants.BillerServiceIds.WalletFunding, 100m, 0m);

        funding.CompleteWalletFunding();

        Assert.Equal(PaymentStatus.Completed, funding.Status);
        Assert.Throws<InvalidOperationException>(() => funding.CompleteWalletFunding());
    }

    [Fact]
    public void UserTemporaryBlock_ExpiresAndCanBeCleared()
    {
        var user = new User("Demo Customer", "01000000000");
        user.TemporarilyBlock(TimeSpan.FromMinutes(10));

        Assert.True(user.Blocked);
        Assert.False(user.UnblockIfExpired(DateTime.UtcNow.AddMinutes(5)));
        Assert.True(user.UnblockIfExpired(DateTime.UtcNow.AddMinutes(11)));
        Assert.False(user.Blocked);
        Assert.Null(user.BlockedUntilUtc);
    }

    [Fact]
    public void BillerService_CanBeDisabledAndEnabled()
    {
        var service = new BillerService(Guid.NewGuid(), "Test Biller", "Water", "Water", "SOAP/XML");
        Assert.True(service.IsActive);

        service.Disable();
        Assert.False(service.IsActive);

        service.Enable();
        Assert.True(service.IsActive);
    }

    [Fact]
    public void AuditLog_StoresActorActionAndSubject()
    {
        var audit = new AuditLog("support-agent", "AccountBlocked", "User", Guid.NewGuid().ToString(), "Suspicious activity reported.");

        Assert.Equal("support-agent", audit.Actor);
        Assert.Equal("AccountBlocked", audit.Action);
        Assert.Equal("User", audit.SubjectType);
        Assert.Contains("Suspicious", audit.Details);
        Assert.NotEqual(default, audit.CreatedAtUtc);
    }

    [Fact]
    public void PaymentStatusHistory_RecordsStatusTransition()
    {
        var history = new PaymentStatusHistory(Guid.NewGuid(), PaymentStatus.SentToBiller, PaymentStatus.Unknown, "Biller timed out.");

        Assert.Equal(PaymentStatus.SentToBiller.ToString(), history.FromStatus);
        Assert.Equal(PaymentStatus.Unknown.ToString(), history.ToStatus);
        Assert.Equal("Biller timed out.", history.Note);
    }

    [Fact]
    public void PaymentStatusHistory_RequiresPaymentId()
    {
        Assert.Throws<ArgumentException>(() => new PaymentStatusHistory(Guid.Empty, null, PaymentStatus.Initiated));
    }

    [Fact]
    public void RefundRequest_CanBeRejected()
    {
        var request = new RefundRequest(Guid.NewGuid(), Guid.NewGuid(), "Incorrect bill reference.");
        request.Reject("support-agent", "Evidence was not sufficient.");

        Assert.Equal("Rejected", request.Status);
        Assert.Equal("support-agent", request.ReviewedBy);
    }

    [Fact]
    public void RefundRequest_CannotBeReviewedTwice()
    {
        var request = new RefundRequest(Guid.NewGuid(), Guid.NewGuid(), "Duplicate bill payment.");
        request.Approve("support-agent", "Verified duplicate charge.");

        Assert.Equal("Approved", request.Status);
        Assert.Throws<InvalidOperationException>(() => request.Reject("support-agent"));
    }

    private static Payment CreatePayment() => new(
        Guid.NewGuid(), "PAY-REFUND-001", Guid.NewGuid().ToString(),
        Guid.NewGuid(), Guid.NewGuid(), 100m, 2.50m);
}
