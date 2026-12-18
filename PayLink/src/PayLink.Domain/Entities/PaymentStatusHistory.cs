using PayLink.Domain.Enums;

namespace PayLink.Domain.Entities;

public sealed class PaymentStatusHistory
{
    public Guid Id { get; private set; }
    public Guid PaymentId { get; private set; }
    public string? FromStatus { get; private set; }
    public string ToStatus { get; private set; } = string.Empty;
    public string Note { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }

    private PaymentStatusHistory() { }

    public PaymentStatusHistory(Guid paymentId, PaymentStatus? fromStatus, PaymentStatus toStatus, string? note = null)
    {
        if (paymentId == Guid.Empty) throw new ArgumentException("Payment ID is required.", nameof(paymentId));
        Id = Guid.NewGuid();
        PaymentId = paymentId;
        FromStatus = fromStatus?.ToString();
        ToStatus = toStatus.ToString();
        Note = string.IsNullOrWhiteSpace(note) ? string.Empty : note.Trim();
        if (Note.Length > 500) Note = Note[..500];
        CreatedAtUtc = DateTime.UtcNow;
    }
}
