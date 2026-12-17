
namespace PayLink.Application.Payments;

public enum BillerOutcome
{
    Success,
    Failed,
    Unknown
}

public sealed record BillerResult(
    BillerOutcome Outcome,
    string? Message = null);
