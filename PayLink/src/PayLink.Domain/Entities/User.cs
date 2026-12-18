
namespace PayLink.Domain.Entities;

public sealed class User
{
    public Guid Id { get; private set; }

    public string Name { get; private set; }

    public string Phone { get; private set; }

    public string Role { get; private set; }

    public string VerificationLevel { get; private set; }

    public bool Blocked { get; private set; }

    public DateTime? BlockedUntilUtc { get; private set; }

    private User()
    {
        Name = string.Empty;
        Phone = string.Empty;
        Role = string.Empty;
        VerificationLevel = string.Empty;
    }

    public User(string name, string phone, string role = "Customer")
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.", nameof(name));

        if (string.IsNullOrWhiteSpace(phone))
            throw new ArgumentException("Phone is required.", nameof(phone));

        if (string.IsNullOrWhiteSpace(role))
            throw new ArgumentException("Role is required.", nameof(role));

        Id = Guid.NewGuid();
        Name = name.Trim();
        Phone = phone.Trim();
        Role = role.Trim();
        VerificationLevel = "Basic";
        Blocked = false;
    }

    public void UpgradeVerification()
    {
        VerificationLevel = "Verified";
    }

    public void BlockAccount()
    {
        Blocked = true;
        BlockedUntilUtc = null;
    }

    public void TemporarilyBlock(TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(duration), "Block duration must be positive.");

        Blocked = true;
        BlockedUntilUtc = DateTime.UtcNow.Add(duration);
    }

    public bool UnblockIfExpired(DateTime utcNow)
    {
        if (!Blocked || !BlockedUntilUtc.HasValue || BlockedUntilUtc.Value > utcNow)
            return false;

        UnblockAccount();
        return true;
    }

    public void UnblockAccount()
    {
        Blocked = false;
        BlockedUntilUtc = null;
    }
}
