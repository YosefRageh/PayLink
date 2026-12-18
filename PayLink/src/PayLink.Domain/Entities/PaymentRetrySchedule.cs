namespace PayLink.Domain.Entities;

public sealed class PaymentRetrySchedule
{
    private PaymentRetrySchedule()
    {
    }

    public Guid Id { get; private set; }
    public Guid PaymentId { get; private set; }
    public int RetryCount { get; private set; }
    public DateTimeOffset NextRetryAtUtc { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset? LastAttemptAtUtc { get; private set; }
    public string? LastResult { get; private set; }
    public bool IsActive { get; private set; }

    public static PaymentRetrySchedule Create(
        Guid paymentId,
        DateTimeOffset firstRetryAtUtc,
        DateTimeOffset createdAtUtc)
    {
        if (paymentId == Guid.Empty)
            throw new ArgumentException("Payment ID is required.", nameof(paymentId));

        if (firstRetryAtUtc <= createdAtUtc)
            throw new ArgumentException(
                "The first retry must be scheduled in the future.",
                nameof(firstRetryAtUtc));

        return new PaymentRetrySchedule
        {
            Id = Guid.NewGuid(),
            PaymentId = paymentId,
            RetryCount = 0,
            NextRetryAtUtc = firstRetryAtUtc.ToUniversalTime(),
            CreatedAtUtc = createdAtUtc.ToUniversalTime(),
            IsActive = true
        };
    }

    public void RecordAttempt(
        DateTimeOffset attemptedAtUtc,
        string result,
        DateTimeOffset? nextRetryAtUtc)
    {
        if (!IsActive)
            throw new InvalidOperationException("This retry schedule is inactive.");

        if (string.IsNullOrWhiteSpace(result))
            throw new ArgumentException("A result is required.", nameof(result));

        if (nextRetryAtUtc.HasValue &&
            nextRetryAtUtc.Value <= attemptedAtUtc)
        {
            throw new ArgumentException(
                "The next retry must be scheduled in the future.",
                nameof(nextRetryAtUtc));
        }

        RetryCount++;
        LastAttemptAtUtc = attemptedAtUtc.ToUniversalTime();
        LastResult = result;

        if (nextRetryAtUtc.HasValue)
        {
            NextRetryAtUtc = nextRetryAtUtc.Value.ToUniversalTime();
        }
        else
        {
            IsActive = false;
        }
    }

    public void Deactivate()
    {
        IsActive = false;
    }
}
