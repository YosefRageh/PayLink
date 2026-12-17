using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace PayLink.Infrastructure.Persistence;

public sealed class PayLinkDbContextFactory
    : IDesignTimeDbContextFactory<PayLinkDbContext>
{
    public PayLinkDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("PAYLINK_MIGRATION_CONNECTION");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "PAYLINK_MIGRATION_CONNECTION is required for database migrations.");
        }

        var options = new DbContextOptionsBuilder<PayLinkDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        return new PayLinkDbContext(options);
    }
}
