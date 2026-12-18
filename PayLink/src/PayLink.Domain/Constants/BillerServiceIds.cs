namespace PayLink.Domain.Constants;

public static class BillerServiceIds
{
    public static readonly Guid ElectroCo =
        Guid.Parse("a1000000-0000-4000-8000-000000000001");

    public static readonly Guid AquaCo =
        Guid.Parse("a1000000-0000-4000-8000-000000000002");

    public static readonly Guid TopUpNet =
        Guid.Parse("a1000000-0000-4000-8000-000000000003");

    public static readonly Guid NetCo =
        Guid.Parse("a1000000-0000-4000-8000-000000000004");
    public static readonly Guid WalletFunding = Guid.Parse("a1000000-0000-4000-8000-000000000099");
}
