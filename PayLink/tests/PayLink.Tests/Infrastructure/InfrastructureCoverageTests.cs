using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using PayLink.Application.Payments;
using PayLink.Domain.Constants;
using PayLink.Domain.Entities;
using PayLink.Domain.Enums;
using PayLink.Infrastructure.Billers;
using PayLink.Infrastructure.Notifications;
using PayLink.Infrastructure.Payments;
using PayLink.Infrastructure.Persistence;
using PayLink.Infrastructure.Wallets;

namespace PayLink.Tests.Infrastructure;

public class InfrastructureCoverageTests
{
    private static PayLinkDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<PayLinkDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new PayLinkDbContext(options);
    }

    private static Payment CreatePayment(
        Guid billerServiceId,
        string reference,
        PaymentStatus finalStatus = PaymentStatus.Completed)
    {
        var payment = new Payment(
            Guid.NewGuid(),
            reference,
            Guid.NewGuid().ToString("N"),
            Guid.NewGuid(),
            billerServiceId,
            100m,
            2.50m);

        payment.TransitionTo(PaymentStatus.FundsHeld);
        payment.TransitionTo(PaymentStatus.SentToBiller);

        if (finalStatus != PaymentStatus.SentToBiller)
            payment.TransitionTo(finalStatus);

        return payment;
    }

    [Fact]
    public async Task InMemoryPaymentRepository_ShouldHandleIdempotencyAndFiltering()
    {
        var repository = new InMemoryPaymentRepository();

        var second = CreatePayment(BillerServiceIds.NetCo, "NET-B");
        var first = CreatePayment(BillerServiceIds.NetCo, "NET-A");
        var unknown = CreatePayment(
            BillerServiceIds.NetCo,
            "NET-UNKNOWN",
            PaymentStatus.Unknown);

        repository.Add(second);
        repository.Add(first);
        repository.Add(unknown);

        Assert.False(repository.TryAdd(first));

        Assert.Throws<InvalidOperationException>(
            () => repository.Add(first));

        var found = repository.FindByIdempotencyKey(
            first.WalletId,
            first.IdempotencyKey);

        Assert.Same(first, found);
        Assert.Same(first, await repository.GetByIdAsync(first.Id));
        Assert.Null(await repository.GetByIdAsync(Guid.NewGuid()));

        var completed = await repository.GetByBillerAndStatusAsync(
            BillerServiceIds.NetCo,
            PaymentStatus.Completed);

        Assert.Equal(
            new[] { "NET-A", "NET-B" },
            completed.Select(payment => payment.Reference));

        var empty = await repository.GetByBillerAndStatusAsync(
            Guid.NewGuid(),
            PaymentStatus.Completed);

        Assert.Empty(empty);

        await repository.SaveChangesAsync();
    }

    [Fact]
    public async Task EfPaymentRepository_ShouldPersistAndQueryPayments()
    {
        using var context = CreateContext();
        var repository = new EfPaymentRepository(context);

        var second = CreatePayment(BillerServiceIds.NetCo, "NET-B");
        var first = CreatePayment(BillerServiceIds.NetCo, "NET-A");
        var unknown = CreatePayment(
            BillerServiceIds.NetCo,
            "NET-UNKNOWN",
            PaymentStatus.Unknown);

        repository.Add(second);
        repository.Add(first);
        repository.Add(unknown);

        await repository.SaveChangesAsync();

        Assert.NotNull(await repository.GetByIdAsync(first.Id));

        var found = repository.FindByIdempotencyKey(
            first.WalletId,
            first.IdempotencyKey);

        Assert.NotNull(found);
        Assert.Equal(first.Id, found.Id);

        var completed = await repository.GetByBillerAndStatusAsync(
            BillerServiceIds.NetCo,
            PaymentStatus.Completed);

        Assert.Equal(
            new[] { "NET-A", "NET-B" },
            completed.Select(payment => payment.Reference));

        Assert.Empty(await repository.GetByBillerAndStatusAsync(
            Guid.NewGuid(),
            PaymentStatus.Completed));

        var additionalPayment = CreatePayment(
            BillerServiceIds.ElectroCo,
            "ELECTRO-001");

        Assert.True(repository.TryAdd(additionalPayment));
        Assert.NotNull(await repository.GetByIdAsync(additionalPayment.Id));
    }

    [Fact]
    public async Task EfPaymentRepository_ShouldPersistStatusChanges()
    {
        using var context = CreateContext();
        var repository = new EfPaymentRepository(context);

        var payment = CreatePayment(
            BillerServiceIds.NetCo,
            "NET-STATUS",
            PaymentStatus.Unknown);

        repository.Add(payment);
        await repository.SaveChangesAsync();

        var loaded = await repository.GetByIdAsync(payment.Id);
        Assert.NotNull(loaded);

        loaded.TransitionTo(PaymentStatus.Completed);
        await repository.SaveChangesAsync();

        Assert.Equal(PaymentStatus.Completed, loaded.Status);
    }

    [Fact]
    public async Task EfWalletRepository_ShouldHandleMissingWalletAndSave()
    {
        using var context = CreateContext();
        var repository = new EfWalletRepository(context);

        var result = await repository.GetByIdAsync(Guid.NewGuid());

        Assert.Null(result);
        await repository.SaveChangesAsync();
    }

    [Fact]
    public void PayLinkDbContext_ShouldConfigureTablesAndLedgerDerivedBalances()
    {
        using var context = CreateContext();

        var model = context.Model;

        var users = model.FindEntityType(typeof(User));
        var wallets = model.FindEntityType(typeof(Wallet));
        var payments = model.FindEntityType(typeof(Payment));
        var entries = model.FindEntityType(typeof(LedgerEntry));

        Assert.NotNull(users);
        Assert.NotNull(wallets);
        Assert.NotNull(payments);
        Assert.NotNull(entries);

        Assert.Equal(Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.Never, entries.FindProperty(nameof(LedgerEntry.Id))!.ValueGenerated);

        Assert.Equal("Users", users.GetTableName());
        Assert.Equal("Wallets", wallets.GetTableName());
        Assert.Equal("Payments", payments.GetTableName());
        Assert.Equal("LedgerEntries", entries.GetTableName());

        Assert.Null(wallets.FindProperty(nameof(Wallet.AvailableBalance)));
        Assert.Null(wallets.FindProperty(nameof(Wallet.HeldBalance)));
        Assert.True(wallets.FindProperty(nameof(Wallet.BalanceVersion))!.IsConcurrencyToken);
        Assert.NotNull(context.Model.FindEntityType(typeof(BillerService)));
        Assert.NotNull(context.Model.FindEntityType(typeof(AuditLog)));
        Assert.NotNull(context.Model.FindEntityType(typeof(PlatformSetting)));
        Assert.Null(payments.FindProperty(nameof(Payment.Total)));

        Assert.Equal(
            18,
            payments.FindProperty(nameof(Payment.Amount))!.GetPrecision());

        Assert.Equal(
            2,
            payments.FindProperty(nameof(Payment.Amount))!.GetScale());

        Assert.Contains(
            payments.GetIndexes(),
            index => index.IsUnique &&
                index.Properties.Any(property => property.Name == nameof(Payment.WalletId)) &&
                index.Properties.Any(property => property.Name == nameof(Payment.IdempotencyKey)));
    }

    [Fact]
    public async Task Wallet_ConcurrentLedgerUpdates_ShouldRejectTheStaleWriter()
    {
        var databaseName = Guid.NewGuid().ToString();
        var options = new DbContextOptionsBuilder<PayLinkDbContext>()
            .UseInMemoryDatabase(databaseName)
            .Options;

        var user = new User("Concurrency Customer", "01000000999");
        var walletId = Guid.NewGuid();

        using (var setup = new PayLinkDbContext(options))
        {
            setup.Users.Add(user);
            setup.Wallets.Add(new Wallet(walletId, user.Id));
            await setup.SaveChangesAsync();
        }

        using var firstContext = new PayLinkDbContext(options);
        using var secondContext = new PayLinkDbContext(options);

        var firstWallet = await firstContext.Wallets.SingleAsync(x => x.Id == walletId);
        var secondWallet = await secondContext.Wallets.SingleAsync(x => x.Id == walletId);

        var originalVersion = firstWallet.BalanceVersion;
        Assert.Equal(originalVersion, secondWallet.BalanceVersion);

        firstContext.Entry(firstWallet)
            .Property(x => x.BalanceVersion).CurrentValue = originalVersion + 1;

        secondContext.Entry(secondWallet)
            .Property(x => x.BalanceVersion).CurrentValue = originalVersion + 1;

        await firstContext.SaveChangesAsync();

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(
            () => secondContext.SaveChangesAsync());
    }

    [Fact]
    public async Task ElectroCoRestGateway_ShouldReturnSuccessForValidPayment()
    {
        var gateway = new ElectroCoRestGateway();
        var result = await gateway.SendAsync(
            CreatePayment(BillerServiceIds.ElectroCo, "ELECTRO-REST-001"));

        Assert.Equal(BillerOutcome.Success, result.Outcome);
    }

    [Fact]
    public async Task AquaCoSoapGateway_ShouldRejectAmountAboveOutstandingBill()
    {
        var gateway = new AquaCoSoapGateway();
        var payment = new Payment(
            Guid.NewGuid(),
            "AQUA-OVER-BILL-001",
            Guid.NewGuid().ToString("N"),
            Guid.NewGuid(),
            BillerServiceIds.AquaCo,
            1200m,
            2.50m);

        var result = await gateway.SendAsync(payment);

        Assert.Equal(BillerOutcome.Failed, result.Outcome);
        Assert.Contains("exceeds the outstanding bill", result.Message ?? string.Empty);
    }

    [Fact]
    public async Task AquaCoSoapGateway_ShouldReturnSuccessForValidPayment()
    {
        var gateway = new AquaCoSoapGateway();
        var result = await gateway.SendAsync(
            CreatePayment(BillerServiceIds.AquaCo, "AQUA-SOAP-001"));

        Assert.Equal(BillerOutcome.Success, result.Outcome);
    }

    [Fact]
    public async Task TopUpNetGateway_ShouldReturnUnknownForPendingAsyncPayment()
    {
        var gateway = new TopUpNetAsyncGateway();
        var result = await gateway.SendAsync(
            CreatePayment(BillerServiceIds.TopUpNet, "TOPUP-ASYNC-001"));

        Assert.Equal(BillerOutcome.Unknown, result.Outcome);
    }

    [Fact]
    public async Task NetCoGateway_ShouldReturnSuccessForValidPayment()
    {
        var gateway = new NetCoGateway();
        var result = await gateway.SendAsync(
            CreatePayment(BillerServiceIds.NetCo, "NET,\"001"));

        Assert.Equal(BillerOutcome.Success, result.Outcome);
    }

    [Fact]
    public async Task BillerGateways_ShouldRejectNullPayments()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(
            async () => await new ElectroCoRestGateway().SendAsync(null!));

        await Assert.ThrowsAsync<ArgumentNullException>(
            async () => await new AquaCoSoapGateway().SendAsync(null!));

        await Assert.ThrowsAsync<ArgumentNullException>(
            async () => await new TopUpNetAsyncGateway().SendAsync(null!));

        await Assert.ThrowsAsync<ArgumentNullException>(
            async () => await new NetCoGateway().SendAsync(null!));
    }

    [Fact]
    public void BillerGatewayResolver_ShouldResolveEveryConfiguredBiller()
    {
        var electroCo = new ElectroCoRestGateway();
        var aquaCo = new AquaCoSoapGateway();
        var topUpNet = new TopUpNetAsyncGateway();
        var netCo = new NetCoGateway();

        var resolver = new BillerGatewayResolver(
            electroCo,
            aquaCo,
            topUpNet,
            netCo);

        Assert.Same(electroCo, resolver.Resolve(BillerServiceIds.ElectroCo));
        Assert.Same(aquaCo, resolver.Resolve(BillerServiceIds.AquaCo));
        Assert.Same(topUpNet, resolver.Resolve(BillerServiceIds.TopUpNet));
        Assert.Same(netCo, resolver.Resolve(BillerServiceIds.NetCo));

        Assert.Throws<InvalidOperationException>(
            () => resolver.Resolve(Guid.NewGuid()));
    }

    [Fact]
    public void BillerGatewayResolver_ShouldReuseExistingAdapterForNewCatalogService()
    {
        using var context = CreateContext();
        var newServiceId = Guid.NewGuid();
        context.BillerServices.Add(new BillerService(
            newServiceId, "ElectroCo", "Natural Gas", "Gas", "REST/JSON"));
        context.SaveChanges();

        var electroCo = new ElectroCoRestGateway();
        var resolver = new BillerGatewayResolver(
            electroCo,
            new AquaCoSoapGateway(),
            new TopUpNetAsyncGateway(),
            new NetCoGateway(),
            context);

        Assert.Same(electroCo, resolver.Resolve(newServiceId));
    }

    [Fact]
    public async Task LoggingPaymentNotificationService_ShouldAcceptFailureNotification()
    {
        var service = new LoggingPaymentNotificationService(
            NullLogger<LoggingPaymentNotificationService>.Instance);

        await service.NotifyPaymentFailedAsync(
            Guid.NewGuid(),
            "PAY-NOTIFICATION-001",
            "Test failure notification.");
    }
}