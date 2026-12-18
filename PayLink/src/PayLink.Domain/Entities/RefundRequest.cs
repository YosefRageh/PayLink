namespace PayLink.Domain.Entities;

public sealed class RefundRequest
{
    public Guid Id { get; private set; }
    public Guid PaymentId { get; private set; }
    public Guid UserId { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public string Status { get; private set; } = "Pending";
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? ReviewedAtUtc { get; private set; }
    public string? ReviewedBy { get; private set; }
    public string? ReviewNote { get; private set; }

    private RefundRequest() { }

    public RefundRequest(Guid paymentId, Guid userId, string reason)
    {
        if (paymentId == Guid.Empty) throw new ArgumentException("Payment ID is required.", nameof(paymentId));
        if (userId == Guid.Empty) throw new ArgumentException("User ID is required.", nameof(userId));
        if (string.IsNullOrWhiteSpace(reason)) throw new ArgumentException("Refund reason is required.", nameof(reason));
        Id = Guid.NewGuid();
        PaymentId = paymentId;
        UserId = userId;
        Reason = reason.Trim();
        if (Reason.Length > 1000) throw new ArgumentOutOfRangeException(nameof(reason), "Reason cannot exceed 1000 characters.");
        CreatedAtUtc = DateTime.UtcNow;
    }

    public void Approve(string reviewer, string? note = null) => Review("Approved", reviewer, note);
    public void Reject(string reviewer, string? note = null) => Review("Rejected", reviewer, note);

    private void Review(string status, string reviewer, string? note)
    {
        if (Status != "Pending") throw new InvalidOperationException("Only pending refund requests can be reviewed.");
        if (string.IsNullOrWhiteSpace(reviewer)) throw new ArgumentException("Reviewer is required.", nameof(reviewer));
        Status = status;
        ReviewedBy = reviewer.Trim();
        ReviewNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (ReviewNote?.Length > 1000) ReviewNote = ReviewNote[..1000];
        ReviewedAtUtc = DateTime.UtcNow;
    }
}
