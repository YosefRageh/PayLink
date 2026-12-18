
using Microsoft.EntityFrameworkCore;
using PayLink.Domain.Entities;

namespace PayLink.Infrastructure.Persistence;

public sealed class PayLinkDbContext : DbContext
{
    public PayLinkDbContext(DbContextOptions<PayLinkDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Wallet> Wallets => Set<Wallet>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<LedgerEntry> LedgerEntries => Set<LedgerEntry>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<PaymentRetrySchedule> PaymentRetrySchedules => Set<PaymentRetrySchedule>();
    public DbSet<BillerService> BillerServices => Set<BillerService>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<PaymentStatusHistory> PaymentStatusHistories => Set<PaymentStatusHistory>();
    public DbSet<RefundRequest> RefundRequests => Set<RefundRequest>();
    public DbSet<PlatformSetting> PlatformSettings => Set<PlatformSetting>();

    // Wallet.BalanceVersion is an application-managed concurrency token.
    // Apply its compare-and-swap update inside the same transaction as ledger writes.
    public override int SaveChanges() => SaveChanges(true);

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        var walletEntries = GetWalletEntriesWithVersionChanges();
        if (!Database.IsRelational() || walletEntries.Count == 0)
            return base.SaveChanges(acceptAllChangesOnSuccess);

        using var transaction = Database.CurrentTransaction is null
            ? Database.BeginTransaction()
            : null;

        try
        {
            ApplyWalletVersionUpdates(walletEntries);
            var result = base.SaveChanges(acceptAllChangesOnSuccess);
            transaction?.Commit();
            return result;
        }
        catch
        {
            transaction?.Rollback();
            throw;
        }
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        => SaveChangesAsync(true, cancellationToken);

    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        var walletEntries = GetWalletEntriesWithVersionChanges();
        if (!Database.IsRelational() || walletEntries.Count == 0)
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

        Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction? transaction = null;
        if (Database.CurrentTransaction is null)
            transaction = await Database.BeginTransactionAsync(cancellationToken);

        try
        {
            await ApplyWalletVersionUpdatesAsync(walletEntries, cancellationToken);
            var result = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
            if (transaction is not null)
                await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            if (transaction is not null)
                await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
        finally
        {
            if (transaction is not null)
                await transaction.DisposeAsync();
        }
    }

    private List<Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<Wallet>>
        GetWalletEntriesWithVersionChanges()
    {
        ChangeTracker.DetectChanges();
        return ChangeTracker.Entries<Wallet>()
            .Where(entry => entry.State == EntityState.Modified &&
                            entry.Property(wallet => wallet.BalanceVersion).IsModified)
            .ToList();
    }

    private void ApplyWalletVersionUpdates(
        IEnumerable<Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<Wallet>> entries)
    {
        foreach (var entry in entries)
        {
            var version = entry.Property(wallet => wallet.BalanceVersion);
            var expectedVersion = version.OriginalValue;
            var nextVersion = version.CurrentValue;

            if (expectedVersion == nextVersion)
            {
                version.IsModified = false;
                continue;
            }

            var affected = Wallets
                .Where(wallet => wallet.Id == entry.Entity.Id &&
                                 wallet.BalanceVersion == expectedVersion)
                .ExecuteUpdate(setters => setters.SetProperty(
                    wallet => wallet.BalanceVersion, nextVersion));

            if (affected != 1)
            {
                var actualVersion = Wallets.AsNoTracking()
                    .Where(wallet => wallet.Id == entry.Entity.Id)
                    .Select(wallet => (long?)wallet.BalanceVersion)
                    .SingleOrDefault();
                throw new DbUpdateConcurrencyException(
                    $"Wallet {entry.Entity.Id} version conflict. Expected {expectedVersion}; database has {actualVersion?.ToString() ?? "missing"}.");
            }

            // The SQL compare-and-swap has already persisted this property.
            // Do not let EF issue a second UPDATE for the same wallet row.
            version.OriginalValue = nextVersion;
            version.IsModified = false;
            entry.State = EntityState.Unchanged;
        }
    }

    private async Task ApplyWalletVersionUpdatesAsync(
        IEnumerable<Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<Wallet>> entries,
        CancellationToken cancellationToken)
    {
        foreach (var entry in entries)
        {
            var version = entry.Property(wallet => wallet.BalanceVersion);
            var expectedVersion = version.OriginalValue;
            var nextVersion = version.CurrentValue;

            if (expectedVersion == nextVersion)
            {
                version.IsModified = false;
                continue;
            }

            var affected = await Wallets
                .Where(wallet => wallet.Id == entry.Entity.Id &&
                                 wallet.BalanceVersion == expectedVersion)
                .ExecuteUpdateAsync(setters => setters.SetProperty(
                    wallet => wallet.BalanceVersion, nextVersion), cancellationToken);

            if (affected != 1)
            {
                var actualVersion = await Wallets.AsNoTracking()
                    .Where(wallet => wallet.Id == entry.Entity.Id)
                    .Select(wallet => (long?)wallet.BalanceVersion)
                    .SingleOrDefaultAsync(cancellationToken);
                throw new DbUpdateConcurrencyException(
                    $"Wallet {entry.Entity.Id} version conflict. Expected {expectedVersion}; database has {actualVersion?.ToString() ?? "missing"}.");
            }

            version.OriginalValue = nextVersion;
            version.IsModified = false;
            entry.State = EntityState.Unchanged;
        }
    }
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        ConfigureUser(modelBuilder);
        ConfigureWallet(modelBuilder);
        ConfigurePayment(modelBuilder);
        ConfigureLedgerEntry(modelBuilder);
        ConfigurePaymentRetrySchedule(modelBuilder);
        ConfigureOutboxMessage(modelBuilder);
        ConfigureBillerService(modelBuilder);
        ConfigureAuditLog(modelBuilder);
        ConfigurePaymentStatusHistory(modelBuilder);
        ConfigureRefundRequest(modelBuilder);
        ConfigurePlatformSetting(modelBuilder);
    }

    private static void ConfigureUser(ModelBuilder modelBuilder)
    {
        var user = modelBuilder.Entity<User>();

        user.ToTable("Users");
        user.HasKey(u => u.Id);

        user.Property(u => u.Name)
            .IsRequired()
            .HasMaxLength(200);

        user.Property(u => u.Phone)
            .IsRequired()
            .HasMaxLength(30);

        user.Property(u => u.Role)
            .IsRequired()
            .HasMaxLength(50);

        user.Property(u => u.VerificationLevel)
            .IsRequired()
            .HasMaxLength(30);

        user.Property(u => u.BlockedUntilUtc);

        user.HasIndex(u => u.Phone)
            .IsUnique();
    }

    private static void ConfigureWallet(ModelBuilder modelBuilder)
    {
        var wallet = modelBuilder.Entity<Wallet>();

        wallet.ToTable("Wallets");
        wallet.HasKey(w => w.Id);

        wallet.Ignore(w => w.AvailableBalance);
        wallet.Ignore(w => w.HeldBalance);
        wallet.Property(w => w.BalanceVersion)
            .IsConcurrencyToken()
            .HasDefaultValue(0L);

        wallet.HasOne<User>()
            .WithMany()
            .HasForeignKey(w => w.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        wallet.HasMany(w => w.Entries)
            .WithOne()
            .HasForeignKey(e => e.WalletId)
            .OnDelete(DeleteBehavior.Restrict);

        wallet.Navigation(w => w.Entries)
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigurePayment(ModelBuilder modelBuilder)
    {
        var payment = modelBuilder.Entity<Payment>();

        payment.ToTable("Payments");
        payment.HasKey(p => p.Id);

        payment.Property(p => p.Reference)
            .IsRequired()
            .HasMaxLength(200);

        payment.Property(p => p.IdempotencyKey)
            .IsRequired()
            .HasMaxLength(200);

        payment.HasIndex(p => new { p.WalletId, p.IdempotencyKey })
            .IsUnique();

        payment.Property(p => p.Amount)
            .HasPrecision(18, 2);

        payment.Property(p => p.Fee)
            .HasPrecision(18, 2);

        payment.Ignore(p => p.Total);

        payment.HasOne<Wallet>()
            .WithMany()
            .HasForeignKey(p => p.WalletId)
            .OnDelete(DeleteBehavior.Restrict);

        payment.HasOne<User>()
            .WithMany()
            .HasForeignKey(p => p.AgentUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigurePaymentRetrySchedule(ModelBuilder modelBuilder)
    {
        var schedule = modelBuilder.Entity<PaymentRetrySchedule>();

        schedule.ToTable("PaymentRetrySchedules");
        schedule.HasKey(s => s.Id);

        schedule.Property(s => s.LastResult)
            .HasMaxLength(500);

        schedule.HasIndex(s => s.PaymentId)
            .IsUnique();

        schedule.HasIndex(s => new { s.IsActive, s.NextRetryAtUtc });

        schedule.HasOne<Payment>()
            .WithOne()
            .HasForeignKey<PaymentRetrySchedule>(s => s.PaymentId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureOutboxMessage(ModelBuilder modelBuilder)
    {
        var message = modelBuilder.Entity<OutboxMessage>();

        message.ToTable("OutboxMessages");
        message.HasKey(m => m.Id);

        message.Property(m => m.EventType)
            .IsRequired()
            .HasMaxLength(150);

        message.Property(m => m.Payload)
            .IsRequired();

        message.Property(m => m.LastError)
            .HasMaxLength(500);

        message.Ignore(m => m.IsProcessed);
        message.Ignore(m => m.IsDeadLetter);

        message.HasIndex(m => new
        {
            m.ProcessedAtUtc,
            m.DeadLetteredAtUtc,
            m.NextAttemptAtUtc
        });
    }
    private static void ConfigureLedgerEntry(ModelBuilder modelBuilder)
    {
        var entry = modelBuilder.Entity<LedgerEntry>();

        entry.ToTable("LedgerEntries");
        entry.HasKey(e => e.Id);
        entry.Property(e => e.Id).ValueGeneratedNever();

        entry.Property(e => e.Amount)
            .HasPrecision(18, 2);

        entry.Property(e => e.Type)
            .HasConversion<string>()
            .HasMaxLength(20);

        entry.Property(e => e.CreatedAtUtc)
            .IsRequired();

        entry.HasIndex(e => new { e.WalletId, e.PaymentId, e.Type }).IsUnique();

        entry.HasOne<Payment>()
            .WithMany()
            .HasForeignKey(e => e.PaymentId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureBillerService(ModelBuilder modelBuilder)
    {
        var service = modelBuilder.Entity<BillerService>();
        service.ToTable("BillerServices");
        service.HasKey(x => x.Id);
        service.Property(x => x.ProviderName).IsRequired().HasMaxLength(100);
        service.Property(x => x.ServiceName).IsRequired().HasMaxLength(150);
        service.Property(x => x.Category).IsRequired().HasMaxLength(60);
        service.Property(x => x.Protocol).IsRequired().HasMaxLength(40);
        service.HasIndex(x => new { x.ProviderName, x.ServiceName }).IsUnique();
        service.HasIndex(x => new { x.Category, x.IsActive });
    }

    private static void ConfigureAuditLog(ModelBuilder modelBuilder)
    {
        var audit = modelBuilder.Entity<AuditLog>();
        audit.ToTable("AuditLogs");
        audit.HasKey(x => x.Id);
        audit.Property(x => x.Actor).IsRequired().HasMaxLength(100);
        audit.Property(x => x.Action).IsRequired().HasMaxLength(100);
        audit.Property(x => x.SubjectType).IsRequired().HasMaxLength(80);
        audit.Property(x => x.SubjectId).IsRequired().HasMaxLength(100);
        audit.Property(x => x.Details).IsRequired().HasMaxLength(2000);
        audit.HasIndex(x => x.CreatedAtUtc);
        audit.HasIndex(x => new { x.SubjectType, x.SubjectId });
    }

    private static void ConfigurePaymentStatusHistory(ModelBuilder modelBuilder)
    {
        var history = modelBuilder.Entity<PaymentStatusHistory>();
        history.ToTable("PaymentStatusHistories");
        history.HasKey(x => x.Id);
        history.Property(x => x.FromStatus).HasMaxLength(30);
        history.Property(x => x.ToStatus).IsRequired().HasMaxLength(30);
        history.Property(x => x.Note).IsRequired().HasMaxLength(500);
        history.HasIndex(x => new { x.PaymentId, x.CreatedAtUtc });
        history.HasOne<Payment>().WithMany().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureRefundRequest(ModelBuilder modelBuilder)
    {
        var request = modelBuilder.Entity<RefundRequest>();
        request.ToTable("RefundRequests");
        request.HasKey(x => x.Id);
        request.Property(x => x.Reason).IsRequired().HasMaxLength(1000);
        request.Property(x => x.Status).IsRequired().HasMaxLength(20);
        request.Property(x => x.ReviewedBy).HasMaxLength(100);
        request.Property(x => x.ReviewNote).HasMaxLength(1000);
        request.HasIndex(x => x.PaymentId).IsUnique();
        request.HasIndex(x => new { x.Status, x.CreatedAtUtc });
        request.HasOne<Payment>().WithMany().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
        request.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
    }
    private static void ConfigurePlatformSetting(ModelBuilder modelBuilder)
    {
        var setting = modelBuilder.Entity<PlatformSetting>();
        setting.ToTable("PlatformSettings");
        setting.HasKey(x => x.Key);
        setting.Property(x => x.Key).HasMaxLength(120);
        setting.Property(x => x.Value).IsRequired().HasMaxLength(4000);
        setting.Property(x => x.UpdatedAtUtc).IsRequired();
    }

}
