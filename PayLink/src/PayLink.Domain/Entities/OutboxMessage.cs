namespace PayLink.Domain.Entities;

public sealed class OutboxMessage
{
    private OutboxMessage()
    {
    }

    public Guid Id { get; private set; }
    public string EventType { get; private set; } = string.Empty;
    public string Payload { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset NextAttemptAtUtc { get; private set; }
    public int AttemptCount { get; private set; }
    public DateTimeOffset? ProcessedAtUtc { get; private set; }
    public DateTimeOffset? DeadLetteredAtUtc { get; private set; }
    public string? LastError { get; private set; }

    public bool IsProcessed => ProcessedAtUtc.HasValue;
    public bool IsDeadLetter => DeadLetteredAtUtc.HasValue;

    public static OutboxMessage Create(
        string eventType,
        string payload,
        DateTimeOffset createdAtUtc)
    {
        if (string.IsNullOrWhiteSpace(eventType))
            throw new ArgumentException("Event type is required.", nameof(eventType));

        if (string.IsNullOrWhiteSpace(payload))
            throw new ArgumentException("Payload is required.", nameof(payload));

        return new OutboxMessage
        {
            Id = Guid.NewGuid(),
            EventType = eventType.Trim(),
            Payload = payload,
            CreatedAtUtc = createdAtUtc.ToUniversalTime(),
            NextAttemptAtUtc = createdAtUtc.ToUniversalTime(),
            AttemptCount = 0
        };
    }

    public void MarkProcessed(DateTimeOffset processedAtUtc)
    {
        if (IsDeadLetter)
            throw new InvalidOperationException(
                "A dead-letter message cannot be marked as processed.");

        ProcessedAtUtc = processedAtUtc.ToUniversalTime();
        LastError = null;
    }

    public void RecordFailure(
        string error,
        DateTimeOffset failedAtUtc,
        int maxAttempts,
        TimeSpan retryDelay)
    {
        if (IsProcessed || IsDeadLetter)
            throw new InvalidOperationException(
                "A completed message cannot be retried.");

        if (string.IsNullOrWhiteSpace(error))
            throw new ArgumentException("Error is required.", nameof(error));

        if (maxAttempts <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxAttempts));

        if (retryDelay <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(retryDelay));

        AttemptCount++;
        LastError = error.Length > 500
            ? error[..500]
            : error;

        if (AttemptCount >= maxAttempts)
        {
            DeadLetteredAtUtc = failedAtUtc.ToUniversalTime();
            return;
        }

        NextAttemptAtUtc =
            failedAtUtc.ToUniversalTime().Add(retryDelay);
    }
}
