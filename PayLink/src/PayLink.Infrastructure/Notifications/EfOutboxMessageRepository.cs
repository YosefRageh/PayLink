using Microsoft.EntityFrameworkCore;
using PayLink.Application.Notifications;
using PayLink.Domain.Entities;
using PayLink.Infrastructure.Persistence;

namespace PayLink.Infrastructure.Notifications;

public sealed class EfOutboxMessageRepository : IOutboxMessageRepository
{
    private readonly PayLinkDbContext _dbContext;

    public EfOutboxMessageRepository(PayLinkDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public void Add(OutboxMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        _dbContext.OutboxMessages.Add(message);
    }

    public async Task<IReadOnlyList<OutboxMessage>> GetDueMessagesAsync(
        DateTimeOffset nowUtc,
        int batchSize,
        CancellationToken cancellationToken = default)
    {
        if (batchSize <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(batchSize),
                "Batch size must be greater than zero.");
        }

        return await _dbContext.OutboxMessages
            .Where(message =>
                message.ProcessedAtUtc == null &&
                message.DeadLetteredAtUtc == null &&
                message.NextAttemptAtUtc <= nowUtc)
            .OrderBy(message => message.CreatedAtUtc)
            .Take(batchSize)
            .ToListAsync(cancellationToken);
    }

    public async Task SaveChangesAsync(
        CancellationToken cancellationToken = default)
    {
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
