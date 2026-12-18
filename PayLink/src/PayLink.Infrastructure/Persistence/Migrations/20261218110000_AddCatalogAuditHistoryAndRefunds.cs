using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.EntityFrameworkCore.Migrations;
using PayLink.Infrastructure.Persistence;

#nullable disable

namespace PayLink.Infrastructure.Persistence.Migrations;

[DbContext(typeof(PayLinkDbContext))]
[Migration("20261218110000_AddCatalogAuditHistoryAndRefunds")]
public sealed class AddCatalogAuditHistoryAndRefunds : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>(
            name: "BlockedUntilUtc",
            table: "Users",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "BalanceVersion",
            table: "Wallets",
            type: "bigint",
            nullable: false,
            defaultValue: 0L);

        migrationBuilder.AddColumn<Guid>(
            name: "AgentUserId",
            table: "Payments",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Payments_AgentUserId",
            table: "Payments",
            column: "AgentUserId");

        migrationBuilder.AddForeignKey(
            name: "FK_Payments_Users_AgentUserId",
            table: "Payments",
            column: "AgentUserId",
            principalTable: "Users",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.CreateIndex(
            name: "IX_LedgerEntries_WalletId_PaymentId_Type",
            table: "LedgerEntries",
            columns: new[] { "WalletId", "PaymentId", "Type" },
            unique: true);

        migrationBuilder.CreateTable(
            name: "BillerServices",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ProviderName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                ServiceName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                Category = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                Protocol = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_BillerServices", x => x.Id));

        migrationBuilder.CreateTable(
            name: "AuditLogs",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Actor = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Action = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                SubjectType = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                SubjectId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Details = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_AuditLogs", x => x.Id));

        migrationBuilder.CreateTable(
            name: "PaymentStatusHistories",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                FromStatus = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                ToStatus = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PaymentStatusHistories", x => x.Id);
                table.ForeignKey("FK_PaymentStatusHistories_Payments_PaymentId", x => x.PaymentId, "Payments", "Id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "PlatformSettings",
            columns: table => new
            {
                Key = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                Value = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_PlatformSettings", x => x.Key));

        migrationBuilder.CreateTable(
            name: "RefundRequests",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                ReviewedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                ReviewedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                ReviewNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RefundRequests", x => x.Id);
                table.ForeignKey("FK_RefundRequests_Payments_PaymentId", x => x.PaymentId, "Payments", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_RefundRequests_Users_UserId", x => x.UserId, "Users", "Id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(name: "IX_BillerServices_ProviderName_ServiceName", table: "BillerServices", columns: new[] { "ProviderName", "ServiceName" }, unique: true);
        migrationBuilder.CreateIndex(name: "IX_BillerServices_Category_IsActive", table: "BillerServices", columns: new[] { "Category", "IsActive" });
        migrationBuilder.CreateIndex(name: "IX_AuditLogs_CreatedAtUtc", table: "AuditLogs", column: "CreatedAtUtc");
        migrationBuilder.CreateIndex(name: "IX_AuditLogs_SubjectType_SubjectId", table: "AuditLogs", columns: new[] { "SubjectType", "SubjectId" });
        migrationBuilder.CreateIndex(name: "IX_PaymentStatusHistories_PaymentId_CreatedAtUtc", table: "PaymentStatusHistories", columns: new[] { "PaymentId", "CreatedAtUtc" });
        migrationBuilder.CreateIndex(name: "IX_RefundRequests_PaymentId", table: "RefundRequests", column: "PaymentId", unique: true);
        migrationBuilder.CreateIndex(name: "IX_RefundRequests_UserId", table: "RefundRequests", column: "UserId");
        migrationBuilder.CreateIndex(name: "IX_RefundRequests_Status_CreatedAtUtc", table: "RefundRequests", columns: new[] { "Status", "CreatedAtUtc" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "IX_LedgerEntries_WalletId_PaymentId_Type", table: "LedgerEntries");
        migrationBuilder.DropTable(name: "AuditLogs");
        migrationBuilder.DropTable(name: "BillerServices");
        migrationBuilder.DropTable(name: "PaymentStatusHistories");
        migrationBuilder.DropTable(name: "PlatformSettings");
        migrationBuilder.DropTable(name: "RefundRequests");
        migrationBuilder.DropForeignKey(name: "FK_Payments_Users_AgentUserId", table: "Payments");
        migrationBuilder.DropIndex(name: "IX_Payments_AgentUserId", table: "Payments");
        migrationBuilder.DropColumn(name: "AgentUserId", table: "Payments");
        migrationBuilder.DropColumn(name: "BlockedUntilUtc", table: "Users");
        migrationBuilder.DropColumn(name: "BalanceVersion", table: "Wallets");
    }

    protected override void BuildTargetModel(ModelBuilder modelBuilder)
    {
#pragma warning disable 612, 618
            modelBuilder
                .HasAnnotation("ProductVersion", "10.0.16")
                .HasAnnotation("Relational:MaxIdentifierLength", 128);

            SqlServerModelBuilderExtensions.UseIdentityColumns(modelBuilder);

            modelBuilder.Entity("PayLink.Domain.Entities.LedgerEntry", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uniqueidentifier");

                    b.Property<decimal>("Amount")
                        .HasPrecision(18, 2)
                        .HasColumnType("decimal(18,2)");

                    b.Property<DateTime>("CreatedAtUtc")
                        .HasColumnType("datetime2");

                    b.Property<Guid>("PaymentId")
                        .HasColumnType("uniqueidentifier");

                    b.Property<string>("Type")
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("nvarchar(20)");

                    b.Property<Guid>("WalletId")
                        .HasColumnType("uniqueidentifier");

                    b.HasKey("Id");

                    b.HasIndex("PaymentId");

                    b.HasIndex("WalletId");

                    b.HasIndex("WalletId", "PaymentId", "Type").IsUnique();

                    b.ToTable("LedgerEntries", (string)null);
                });

            modelBuilder.Entity("PayLink.Domain.Entities.OutboxMessage", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uniqueidentifier");

                    b.Property<int>("AttemptCount")
                        .HasColumnType("int");

                    b.Property<DateTimeOffset>("CreatedAtUtc")
                        .HasColumnType("datetimeoffset");

                    b.Property<DateTimeOffset?>("DeadLetteredAtUtc")
                        .HasColumnType("datetimeoffset");

                    b.Property<string>("EventType")
                        .IsRequired()
                        .HasMaxLength(150)
                        .HasColumnType("nvarchar(150)");

                    b.Property<string>("LastError")
                        .HasMaxLength(500)
                        .HasColumnType("nvarchar(500)");

                    b.Property<DateTimeOffset>("NextAttemptAtUtc")
                        .HasColumnType("datetimeoffset");

                    b.Property<string>("Payload")
                        .IsRequired()
                        .HasColumnType("nvarchar(max)");

                    b.Property<DateTimeOffset?>("ProcessedAtUtc")
                        .HasColumnType("datetimeoffset");

                    b.HasKey("Id");

                    b.HasIndex("ProcessedAtUtc", "DeadLetteredAtUtc", "NextAttemptAtUtc");

                    b.ToTable("OutboxMessages", (string)null);
                });

            modelBuilder.Entity("PayLink.Domain.Entities.AuditLog", b =>
                {
                    b.Property<Guid>("Id").ValueGeneratedOnAdd().HasColumnType("uniqueidentifier");
                    b.Property<string>("Actor").IsRequired().HasMaxLength(100).HasColumnType("nvarchar(100)");
                    b.Property<string>("Action").IsRequired().HasMaxLength(100).HasColumnType("nvarchar(100)");
                    b.Property<string>("SubjectType").IsRequired().HasMaxLength(80).HasColumnType("nvarchar(80)");
                    b.Property<string>("SubjectId").IsRequired().HasMaxLength(100).HasColumnType("nvarchar(100)");
                    b.Property<string>("Details").IsRequired().HasMaxLength(2000).HasColumnType("nvarchar(2000)");
                    b.Property<DateTime>("CreatedAtUtc").HasColumnType("datetime2");
                    b.HasKey("Id");
                    b.HasIndex("CreatedAtUtc");
                    b.HasIndex("SubjectType", "SubjectId");
                    b.ToTable("AuditLogs", (string)null);
                });

            modelBuilder.Entity("PayLink.Domain.Entities.BillerService", b =>
                {
                    b.Property<Guid>("Id").ValueGeneratedOnAdd().HasColumnType("uniqueidentifier");
                    b.Property<string>("ProviderName").IsRequired().HasMaxLength(100).HasColumnType("nvarchar(100)");
                    b.Property<string>("ServiceName").IsRequired().HasMaxLength(150).HasColumnType("nvarchar(150)");
                    b.Property<string>("Category").IsRequired().HasMaxLength(60).HasColumnType("nvarchar(60)");
                    b.Property<string>("Protocol").IsRequired().HasMaxLength(40).HasColumnType("nvarchar(40)");
                    b.Property<bool>("IsActive").HasColumnType("bit");
                    b.Property<DateTime>("CreatedAtUtc").HasColumnType("datetime2");
                    b.Property<DateTime>("UpdatedAtUtc").HasColumnType("datetime2");
                    b.HasKey("Id");
                    b.HasIndex("ProviderName", "ServiceName").IsUnique();
                    b.HasIndex("Category", "IsActive");
                    b.ToTable("BillerServices", (string)null);
                });

            modelBuilder.Entity("PayLink.Domain.Entities.PaymentStatusHistory", b =>
                {
                    b.Property<Guid>("Id").ValueGeneratedOnAdd().HasColumnType("uniqueidentifier");
                    b.Property<Guid>("PaymentId").HasColumnType("uniqueidentifier");
                    b.Property<string>("FromStatus").HasMaxLength(30).HasColumnType("nvarchar(30)");
                    b.Property<string>("ToStatus").IsRequired().HasMaxLength(30).HasColumnType("nvarchar(30)");
                    b.Property<string>("Note").IsRequired().HasMaxLength(500).HasColumnType("nvarchar(500)");
                    b.Property<DateTime>("CreatedAtUtc").HasColumnType("datetime2");
                    b.HasKey("Id");
                    b.HasIndex("PaymentId", "CreatedAtUtc");
                    b.ToTable("PaymentStatusHistories", (string)null);
                });

            modelBuilder.Entity("PayLink.Domain.Entities.RefundRequest", b =>
                {
                    b.Property<Guid>("Id").ValueGeneratedOnAdd().HasColumnType("uniqueidentifier");
                    b.Property<Guid>("PaymentId").HasColumnType("uniqueidentifier");
                    b.Property<Guid>("UserId").HasColumnType("uniqueidentifier");
                    b.Property<string>("Reason").IsRequired().HasMaxLength(1000).HasColumnType("nvarchar(1000)");
                    b.Property<string>("Status").IsRequired().HasMaxLength(20).HasColumnType("nvarchar(20)");
                    b.Property<DateTime>("CreatedAtUtc").HasColumnType("datetime2");
                    b.Property<DateTime?>("ReviewedAtUtc").HasColumnType("datetime2");
                    b.Property<string>("ReviewedBy").HasMaxLength(100).HasColumnType("nvarchar(100)");
                    b.Property<string>("ReviewNote").HasMaxLength(1000).HasColumnType("nvarchar(1000)");
                    b.HasKey("Id");
                    b.HasIndex("PaymentId").IsUnique();
                    b.HasIndex("UserId");
                    b.HasIndex("Status", "CreatedAtUtc");
                    b.ToTable("RefundRequests", (string)null);
                });

            modelBuilder.Entity("PayLink.Domain.Entities.Payment", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uniqueidentifier");

                    b.Property<decimal>("Amount")
                        .HasPrecision(18, 2)
                        .HasColumnType("decimal(18,2)");

                    b.Property<Guid>("BillerServiceId")
                        .HasColumnType("uniqueidentifier");

                    b.Property<Guid?>("AgentUserId")
                        .HasColumnType("uniqueidentifier");

                    b.Property<decimal>("Fee")
                        .HasPrecision(18, 2)
                        .HasColumnType("decimal(18,2)");

                    b.Property<string>("IdempotencyKey")
                        .IsRequired()
                        .HasMaxLength(200)
                        .HasColumnType("nvarchar(200)");

                    b.Property<string>("Reference")
                        .IsRequired()
                        .HasMaxLength(200)
                        .HasColumnType("nvarchar(200)");

                    b.Property<int>("Status")
                        .HasColumnType("int");

                    b.Property<Guid>("WalletId")
                        .HasColumnType("uniqueidentifier");

                    b.HasKey("Id");

                    b.HasIndex("WalletId", "IdempotencyKey")
                        .IsUnique();

                    b.ToTable("Payments", (string)null);
                });

            modelBuilder.Entity("PayLink.Domain.Entities.PaymentRetrySchedule", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uniqueidentifier");

                    b.Property<DateTimeOffset>("CreatedAtUtc")
                        .HasColumnType("datetimeoffset");

                    b.Property<bool>("IsActive")
                        .HasColumnType("bit");

                    b.Property<DateTimeOffset?>("LastAttemptAtUtc")
                        .HasColumnType("datetimeoffset");

                    b.Property<string>("LastResult")
                        .HasMaxLength(500)
                        .HasColumnType("nvarchar(500)");

                    b.Property<DateTimeOffset>("NextRetryAtUtc")
                        .HasColumnType("datetimeoffset");

                    b.Property<Guid>("PaymentId")
                        .HasColumnType("uniqueidentifier");

                    b.Property<int>("RetryCount")
                        .HasColumnType("int");

                    b.HasKey("Id");

                    b.HasIndex("PaymentId")
                        .IsUnique();

                    b.HasIndex("IsActive", "NextRetryAtUtc");

                    b.ToTable("PaymentRetrySchedules", (string)null);
                });

            modelBuilder.Entity("PayLink.Domain.Entities.User", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uniqueidentifier");

                    b.Property<bool>("Blocked")
                        .HasColumnType("bit");

                    b.Property<DateTime?>("BlockedUntilUtc")
                        .HasColumnType("datetime2");

                    b.Property<string>("Name")
                        .IsRequired()
                        .HasMaxLength(200)
                        .HasColumnType("nvarchar(200)");

                    b.Property<string>("Phone")
                        .IsRequired()
                        .HasMaxLength(30)
                        .HasColumnType("nvarchar(30)");

                    b.Property<string>("Role")
                        .IsRequired()
                        .HasMaxLength(50)
                        .HasColumnType("nvarchar(50)");

                    b.Property<string>("VerificationLevel")
                        .IsRequired()
                        .HasMaxLength(30)
                        .HasColumnType("nvarchar(30)");

                    b.HasKey("Id");

                    b.HasIndex("Phone")
                        .IsUnique();

                    b.ToTable("Users", (string)null);
                });

            modelBuilder.Entity("PayLink.Domain.Entities.Wallet", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uniqueidentifier");

                    b.Property<Guid>("UserId")
                        .HasColumnType("uniqueidentifier");

                    b.Property<long>("BalanceVersion")
                        .HasDefaultValue(0L)
                        .IsConcurrencyToken()
                        .HasColumnType("bigint");

                    b.HasKey("Id");

                    b.HasIndex("UserId");

                    b.ToTable("Wallets", (string)null);
                });

            modelBuilder.Entity("PayLink.Domain.Entities.PaymentStatusHistory", b =>
                {
                    b.HasOne("PayLink.Domain.Entities.Payment", null)
                        .WithMany()
                        .HasForeignKey("PaymentId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("PayLink.Domain.Entities.RefundRequest", b =>
                {
                    b.HasOne("PayLink.Domain.Entities.Payment", null)
                        .WithMany()
                        .HasForeignKey("PaymentId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                    b.HasOne("PayLink.Domain.Entities.User", null)
                        .WithMany()
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("PayLink.Domain.Entities.LedgerEntry", b =>
                {
                    b.HasOne("PayLink.Domain.Entities.Payment", null)
                        .WithMany()
                        .HasForeignKey("PaymentId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("PayLink.Domain.Entities.Wallet", null)
                        .WithMany("Entries")
                        .HasForeignKey("WalletId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("PayLink.Domain.Entities.AuditLog", b =>
                {
                    b.Property<Guid>("Id").ValueGeneratedOnAdd().HasColumnType("uniqueidentifier");
                    b.Property<string>("Actor").IsRequired().HasMaxLength(100).HasColumnType("nvarchar(100)");
                    b.Property<string>("Action").IsRequired().HasMaxLength(100).HasColumnType("nvarchar(100)");
                    b.Property<string>("SubjectType").IsRequired().HasMaxLength(80).HasColumnType("nvarchar(80)");
                    b.Property<string>("SubjectId").IsRequired().HasMaxLength(100).HasColumnType("nvarchar(100)");
                    b.Property<string>("Details").IsRequired().HasMaxLength(2000).HasColumnType("nvarchar(2000)");
                    b.Property<DateTime>("CreatedAtUtc").HasColumnType("datetime2");
                    b.HasKey("Id");
                    b.HasIndex("CreatedAtUtc");
                    b.HasIndex("SubjectType", "SubjectId");
                    b.ToTable("AuditLogs", (string)null);
                });

            modelBuilder.Entity("PayLink.Domain.Entities.BillerService", b =>
                {
                    b.Property<Guid>("Id").ValueGeneratedOnAdd().HasColumnType("uniqueidentifier");
                    b.Property<string>("ProviderName").IsRequired().HasMaxLength(100).HasColumnType("nvarchar(100)");
                    b.Property<string>("ServiceName").IsRequired().HasMaxLength(150).HasColumnType("nvarchar(150)");
                    b.Property<string>("Category").IsRequired().HasMaxLength(60).HasColumnType("nvarchar(60)");
                    b.Property<string>("Protocol").IsRequired().HasMaxLength(40).HasColumnType("nvarchar(40)");
                    b.Property<bool>("IsActive").HasColumnType("bit");
                    b.Property<DateTime>("CreatedAtUtc").HasColumnType("datetime2");
                    b.Property<DateTime>("UpdatedAtUtc").HasColumnType("datetime2");
                    b.HasKey("Id");
                    b.HasIndex("ProviderName", "ServiceName").IsUnique();
                    b.HasIndex("Category", "IsActive");
                    b.ToTable("BillerServices", (string)null);
                });

            modelBuilder.Entity("PayLink.Domain.Entities.PaymentStatusHistory", b =>
                {
                    b.Property<Guid>("Id").ValueGeneratedOnAdd().HasColumnType("uniqueidentifier");
                    b.Property<Guid>("PaymentId").HasColumnType("uniqueidentifier");
                    b.Property<string>("FromStatus").HasMaxLength(30).HasColumnType("nvarchar(30)");
                    b.Property<string>("ToStatus").IsRequired().HasMaxLength(30).HasColumnType("nvarchar(30)");
                    b.Property<string>("Note").IsRequired().HasMaxLength(500).HasColumnType("nvarchar(500)");
                    b.Property<DateTime>("CreatedAtUtc").HasColumnType("datetime2");
                    b.HasKey("Id");
                    b.HasIndex("PaymentId", "CreatedAtUtc");
                    b.ToTable("PaymentStatusHistories", (string)null);
                });

            modelBuilder.Entity("PayLink.Domain.Entities.RefundRequest", b =>
                {
                    b.Property<Guid>("Id").ValueGeneratedOnAdd().HasColumnType("uniqueidentifier");
                    b.Property<Guid>("PaymentId").HasColumnType("uniqueidentifier");
                    b.Property<Guid>("UserId").HasColumnType("uniqueidentifier");
                    b.Property<string>("Reason").IsRequired().HasMaxLength(1000).HasColumnType("nvarchar(1000)");
                    b.Property<string>("Status").IsRequired().HasMaxLength(20).HasColumnType("nvarchar(20)");
                    b.Property<DateTime>("CreatedAtUtc").HasColumnType("datetime2");
                    b.Property<DateTime?>("ReviewedAtUtc").HasColumnType("datetime2");
                    b.Property<string>("ReviewedBy").HasMaxLength(100).HasColumnType("nvarchar(100)");
                    b.Property<string>("ReviewNote").HasMaxLength(1000).HasColumnType("nvarchar(1000)");
                    b.HasKey("Id");
                    b.HasIndex("PaymentId").IsUnique();
                    b.HasIndex("UserId");
                    b.HasIndex("Status", "CreatedAtUtc");
                    b.ToTable("RefundRequests", (string)null);
                });

            modelBuilder.Entity("PayLink.Domain.Entities.Payment", b =>
                {
                    b.HasOne("PayLink.Domain.Entities.User", null)
                        .WithMany()
                        .HasForeignKey("AgentUserId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("PayLink.Domain.Entities.Wallet", null)
                        .WithMany()
                        .HasForeignKey("WalletId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("PayLink.Domain.Entities.PaymentRetrySchedule", b =>
                {
                    b.HasOne("PayLink.Domain.Entities.Payment", null)
                        .WithOne()
                        .HasForeignKey("PayLink.Domain.Entities.PaymentRetrySchedule", "PaymentId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("PayLink.Domain.Entities.PlatformSetting", b =>
                {
                    b.Property<string>("Key").HasMaxLength(120).HasColumnType("nvarchar(120)");
                    b.Property<DateTime>("UpdatedAtUtc").HasColumnType("datetime2");
                    b.Property<string>("Value").IsRequired().HasMaxLength(4000).HasColumnType("nvarchar(4000)");
                    b.HasKey("Key");
                    b.ToTable("PlatformSettings", (string)null);
                });

            modelBuilder.Entity("PayLink.Domain.Entities.Wallet", b =>
                {
                    b.HasOne("PayLink.Domain.Entities.User", null)
                        .WithMany()
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("PayLink.Domain.Entities.Wallet", b =>
                {
                    b.Navigation("Entries");
                });
#pragma warning restore 612, 618

    }
}
