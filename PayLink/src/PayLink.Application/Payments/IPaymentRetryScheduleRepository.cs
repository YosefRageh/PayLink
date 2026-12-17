using PayLink.Domain.Entities;

namespace PayLink.Application.Payments;

public interface IPaymentRetryScheduleRepository
{
    Task<PaymentRetrySchedule?> GetByPaymentIdAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PaymentRetrySchedule>> GetDueSchedulesAsync(
        DateTimeOffset nowUtc,
        int batchSize,
        CancellationToken cancellationToken = default);

    void Add(PaymentRetrySchedule schedule);

    Task SaveChangesAsync(
        CancellationToken cancellationToken = default);
}
