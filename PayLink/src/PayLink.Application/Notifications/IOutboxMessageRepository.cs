using PayLink.Domain.Entities;

namespace PayLink.Application.Notifications;

public interface IOutboxMessageRepository
{
    void Add(OutboxMessage message);

    Task<IReadOnlyList<OutboxMessage>> GetDueMessagesAsync(
        DateTimeOffset nowUtc,
        int batchSize,
        CancellationToken cancellationToken = default);

    Task SaveChangesAsync(
        CancellationToken cancellationToken = default);
}
