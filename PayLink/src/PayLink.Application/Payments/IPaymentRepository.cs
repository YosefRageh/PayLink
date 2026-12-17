using PayLink.Domain.Entities;

namespace PayLink.Application.Payments;

public interface IPaymentRepository
{
    Payment? FindByIdempotencyKey(Guid walletId, string idempotencyKey);

    Task<Payment?> GetByIdAsync(Guid paymentId);

    bool TryAdd(Payment payment);

    void Add(Payment payment);

    Task SaveChangesAsync();

    Task<IReadOnlyList<Payment>> GetByBillerAndStatusAsync(Guid billerServiceId, PayLink.Domain.Enums.PaymentStatus status);
}
