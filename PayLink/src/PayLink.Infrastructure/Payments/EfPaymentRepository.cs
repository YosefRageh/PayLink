using Microsoft.EntityFrameworkCore;
using PayLink.Application.Payments;
using PayLink.Domain.Entities;
using PayLink.Domain.Enums;
using PayLink.Infrastructure.Persistence;

namespace PayLink.Infrastructure.Payments;

public sealed class EfPaymentRepository : IPaymentRepository
{
    private readonly PayLinkDbContext _dbContext;

    public EfPaymentRepository(PayLinkDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Payment? FindByIdempotencyKey(
        Guid walletId,
        string idempotencyKey)
    {
        return _dbContext.Payments
            .AsNoTracking()
            .SingleOrDefault(payment =>
                payment.WalletId == walletId &&
                payment.IdempotencyKey == idempotencyKey);
    }

    public async Task<Payment?> GetByIdAsync(Guid paymentId)
    {
        return await _dbContext.Payments
            .FirstOrDefaultAsync(payment => payment.Id == paymentId);
    }

    public bool TryAdd(Payment payment)
    {
        _dbContext.Payments.Add(payment);

        try
        {
            _dbContext.SaveChanges();
            return true;
        }
        catch (DbUpdateException)
        {
            _dbContext.Entry(payment).State = EntityState.Detached;

            if (FindByIdempotencyKey(
                payment.WalletId,
                payment.IdempotencyKey) is not null)
            {
                return false;
            }

            throw;
        }
    }

    public void Add(Payment payment)
    {
        _dbContext.Payments.Add(payment);
    }

    public async Task<IReadOnlyList<Payment>> GetByBillerAndStatusAsync(
        Guid billerServiceId,
        PaymentStatus status)
    {
        return await _dbContext.Payments
            .AsNoTracking()
            .Where(payment =>
                payment.BillerServiceId == billerServiceId &&
                payment.Status == status)
            .OrderBy(payment => payment.Reference)
            .ToListAsync();
    }

    public async Task SaveChangesAsync()
    {
        await _dbContext.SaveChangesAsync();
    }
}
