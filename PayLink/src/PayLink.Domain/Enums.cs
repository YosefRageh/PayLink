namespace PayLink.Domain;

public enum OwnerType { Customer, Agent, System }

public enum VerificationLevel { Basic, Verified }

/// <summary>A wallet has two buckets: money the customer can spend, and money held for an unconfirmed payment.</summary>
public enum Bucket { Available, Held }

public enum EntryType { TopUp, Hold, Release, Charge, FeeIncome, Commission, Refund }

/// <summary>What the wallet module knows about a payment's money (the full life cycle is in Payment Processing).</summary>
public enum PaymentStatus { Held, Released, Charged, Refunded }

public enum RejectReason
{
    None,
    AccountBlocked,
    BelowMinimum,
    AboveMaximum,
    DailyLimitExceeded,
    TooManyPayments,
    InsufficientFunds
}

public static class RejectReasonExtensions
{
    public static string Describe(this RejectReason reason) => reason switch
    {
        RejectReason.None => "",
        RejectReason.AccountBlocked => "Account is blocked",
        RejectReason.BelowMinimum => "Amount is below the minimum payment",
        RejectReason.AboveMaximum => "Amount is above the maximum payment",
        RejectReason.DailyLimitExceeded => "Daily payment limit exceeded",
        RejectReason.TooManyPayments => "Too many payments in a short time",
        RejectReason.InsufficientFunds => "Insufficient funds",
        _ => reason.ToString()
    };
}
