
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

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        ConfigureUser(modelBuilder);
        ConfigureWallet(modelBuilder);
        ConfigurePayment(modelBuilder);
        ConfigureLedgerEntry(modelBuilder);
        ConfigurePaymentRetrySchedule(modelBuilder);
        ConfigureOutboxMessage(modelBuilder);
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

        entry.Property(e => e.Amount)
            .HasPrecision(18, 2);

        entry.Property(e => e.Type)
            .HasConversion<string>()
            .HasMaxLength(20);

        entry.Property(e => e.CreatedAtUtc)
            .IsRequired();

        entry.HasOne<Payment>()
            .WithMany()
            .HasForeignKey(e => e.PaymentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
