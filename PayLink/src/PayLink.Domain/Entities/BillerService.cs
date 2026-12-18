namespace PayLink.Domain.Entities;

public sealed class BillerService
{
    public Guid Id { get; private set; }
    public string ProviderName { get; private set; } = string.Empty;
    public string ServiceName { get; private set; } = string.Empty;
    public string Category { get; private set; } = string.Empty;
    public string Protocol { get; private set; } = string.Empty;
    public bool IsActive { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    private BillerService() { }

    public BillerService(Guid id, string providerName, string serviceName, string category, string protocol)
    {
        if (id == Guid.Empty) throw new ArgumentException("Biller service ID is required.", nameof(id));
        Id = id;
        Update(providerName, serviceName, category, protocol);
        IsActive = true;
        CreatedAtUtc = DateTime.UtcNow;
    }

    public void Update(string providerName, string serviceName, string category, string protocol)
    {
        ProviderName = Required(providerName, nameof(providerName), 100);
        ServiceName = Required(serviceName, nameof(serviceName), 150);
        Category = Required(category, nameof(category), 60);
        Protocol = Required(protocol, nameof(protocol), 40);
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void Enable() { IsActive = true; UpdatedAtUtc = DateTime.UtcNow; }
    public void Disable() { IsActive = false; UpdatedAtUtc = DateTime.UtcNow; }

    private static string Required(string value, string parameter, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("Value is required.", parameter);
        var normalized = value.Trim();
        if (normalized.Length > maxLength) throw new ArgumentOutOfRangeException(parameter, $"Value cannot exceed {maxLength} characters.");
        return normalized;
    }
}
