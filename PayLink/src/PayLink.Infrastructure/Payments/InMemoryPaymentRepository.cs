using System.Collections.Concurrent;
using PayLink.Application.Payments;
using PayLink.Domain.Entities;
using PayLink.Domain.Enums;

namespace PayLink.Infrastructure.Payments;

public sealed class InMemoryPaymentRepository : IPaymentRepository
{
    private readonly ConcurrentDictionary<(Guid WalletId, string Key), Payment>
        _payments = new();

    public Payment? FindByIdempotencyKey(
        Guid walletId,
        string idempotencyKey)
    {
        _payments.TryGetValue((walletId, idempotencyKey), out var payment);
        return payment;
    }

    public Task<Payment?> GetByIdAsync(Guid paymentId)
    {
        var payment = _payments.Values
            .FirstOrDefault(item => item.Id == paymentId);

        return Task.FromResult(payment);
    }

    public bool TryAdd(Payment payment)
    {
        return _payments.TryAdd(
            (payment.WalletId, payment.IdempotencyKey),
            payment);
    }

    public void Add(Payment payment)
    {
        if (!TryAdd(payment))
        {
            throw new InvalidOperationException(
                "A payment with this idempotency key already exists.");
        }
    }

    public Task<IReadOnlyList<Payment>> GetByBillerAndStatusAsync(
        Guid billerServiceId,
        PaymentStatus status)
    {
        IReadOnlyList<Payment> payments = _payments.Values
            .Where(payment =>
                payment.BillerServiceId == billerServiceId &&
                payment.Status == status)
            .OrderBy(payment => payment.Reference)
            .ToList();

        return Task.FromResult(payments);
    }

    public Task SaveChangesAsync()
    {
        return Task.CompletedTask;
    }
}
