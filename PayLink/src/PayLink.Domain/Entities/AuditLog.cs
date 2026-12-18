namespace PayLink.Domain.Entities;

public sealed class AuditLog
{
    public Guid Id { get; private set; }
    public string Actor { get; private set; } = string.Empty;
    public string Action { get; private set; } = string.Empty;
    public string SubjectType { get; private set; } = string.Empty;
    public string SubjectId { get; private set; } = string.Empty;
    public string Details { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }

    private AuditLog() { }

    public AuditLog(string actor, string action, string subjectType, string subjectId, string details)
    {
        Id = Guid.NewGuid();
        Actor = Required(actor, nameof(actor), 100);
        Action = Required(action, nameof(action), 100);
        SubjectType = Required(subjectType, nameof(subjectType), 80);
        SubjectId = Required(subjectId, nameof(subjectId), 100);
        Details = string.IsNullOrWhiteSpace(details) ? string.Empty : details.Trim();
        if (Details.Length > 2000) Details = Details[..2000];
        CreatedAtUtc = DateTime.UtcNow;
    }

    private static string Required(string value, string parameter, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("Value is required.", parameter);
        var normalized = value.Trim();
        if (normalized.Length > maxLength) throw new ArgumentOutOfRangeException(parameter, $"Value cannot exceed {maxLength} characters.");
        return normalized;
    }
}
