namespace PayLink.Domain.Entities;

public sealed class PlatformSetting
{
    public string Key { get; private set; } = string.Empty;
    public string Value { get; private set; } = string.Empty;
    public DateTime UpdatedAtUtc { get; private set; }

    private PlatformSetting() { }

    public PlatformSetting(string key, string value)
    {
        Key = NormalizeKey(key);
        Update(value);
    }

    public void Update(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("A setting value is required.", nameof(value));
        if (value.Length > 4000)
            throw new ArgumentOutOfRangeException(nameof(value), "Setting values cannot exceed 4000 characters.");

        Value = value.Trim();
        UpdatedAtUtc = DateTime.UtcNow;
    }

    private static string NormalizeKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
            throw new ArgumentException("A setting key is required.", nameof(key));
        var normalized = key.Trim();
        if (normalized.Length > 120)
            throw new ArgumentOutOfRangeException(nameof(key), "Setting keys cannot exceed 120 characters.");
        return normalized;
    }
}
