using Microsoft.EntityFrameworkCore;
using PayLink.Application.Payments;
using PayLink.Domain.Entities;
using PayLink.Infrastructure.Persistence;

namespace PayLink.Infrastructure.Payments;

public sealed class EfPaymentRetryScheduleRepository
    : IPaymentRetryScheduleRepository
{
    private readonly PayLinkDbContext _dbContext;

    public EfPaymentRetryScheduleRepository(PayLinkDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PaymentRetrySchedule?> GetByPaymentIdAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.PaymentRetrySchedules
            .SingleOrDefaultAsync(
                schedule => schedule.PaymentId == paymentId,
                cancellationToken);
    }

    public async Task<IReadOnlyList<PaymentRetrySchedule>> GetDueSchedulesAsync(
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

        return await _dbContext.PaymentRetrySchedules
            .Where(schedule =>
                schedule.IsActive &&
                schedule.NextRetryAtUtc <= nowUtc)
            .OrderBy(schedule => schedule.NextRetryAtUtc)
            .Take(batchSize)
            .ToListAsync(cancellationToken);
    }

    public void Add(PaymentRetrySchedule schedule)
    {
        ArgumentNullException.ThrowIfNull(schedule);

        _dbContext.PaymentRetrySchedules.Add(schedule);
    }

    public async Task SaveChangesAsync(
        CancellationToken cancellationToken = default)
    {
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
