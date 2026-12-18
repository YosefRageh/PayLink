using PayLink.Application.Configuration;
using PayLink.Domain;

namespace PayLink.Application.Wallets;

/// <summary>Everything a check may need to know about the payment being attempted.</summary>
public sealed record CheckContext(
    Wallet Wallet,              // mutable on purpose: the velocity rule records attempts and blocks the account
    Money Amount,               // the bill amount
    Money PaidToday,            // already held or completed today
    DateTimeOffset Now,
    LimitRules Limits,
    VelocityRules Velocity);

/// <summary>
/// CHAIN OF RESPONSIBILITY: each check either rejects the payment or passes it on to the next one.
/// Problem it solves: a new fraud rule is one new class and one line in <see cref="PaymentChecks.BuildDefault"/>,
/// without touching the other rules or WalletService.
/// </summary>
public abstract class PaymentCheck
{
    private PaymentCheck? _next;

    /// <summary>Puts <paramref name="next"/> after this check and returns it, so calls can be chained.</summary>
    public PaymentCheck SetNext(PaymentCheck next)
    {
        _next = next;
        return next;
    }

    /// <summary>The first rejection wins. RejectReason.None means every check passed.</summary>
    public RejectReason Check(CheckContext context)
    {
        var reason = Test(context);
        if (reason != RejectReason.None) return reason;
        return _next?.Check(context) ?? RejectReason.None;
    }

    protected abstract RejectReason Test(CheckContext context);
}

public static class PaymentChecks
{
    /// <summary>blocked account, minimum, maximum, daily limit, velocity (the order matters).</summary>
    public static PaymentCheck BuildDefault()
    {
        var head = new BlockedAccountCheck();
        head.SetNext(new MinimumAmountCheck())
            .SetNext(new MaximumAmountCheck())
            .SetNext(new DailyLimitCheck())
            .SetNext(new VelocityCheck());
        return head;
    }
}

internal sealed class BlockedAccountCheck : PaymentCheck
{
    protected override RejectReason Test(CheckContext c) =>
        c.Wallet.BlockedManually || c.Now < c.Wallet.BlockedUntil ? RejectReason.AccountBlocked : RejectReason.None;
}

internal sealed class MinimumAmountCheck : PaymentCheck
{
    protected override RejectReason Test(CheckContext c) =>
        c.Amount.Amount < c.Limits.MinPayment ? RejectReason.BelowMinimum : RejectReason.None;
}

internal sealed class MaximumAmountCheck : PaymentCheck
{
    protected override RejectReason Test(CheckContext c) =>
        c.Amount.Amount > c.Limits.MaxPayment ? RejectReason.AboveMaximum : RejectReason.None;
}

internal sealed class DailyLimitCheck : PaymentCheck
{
    protected override RejectReason Test(CheckContext c) =>
        c.PaidToday.Amount + c.Amount.Amount > c.Limits.DailyFor(c.Wallet.Level)
            ? RejectReason.DailyLimitExceeded
            : RejectReason.None;
}

/// <summary>More than N payments in W seconds: the account is blocked for B seconds.</summary>
internal sealed class VelocityCheck : PaymentCheck
{
    protected override RejectReason Test(CheckContext c)
    {
        var attempts = c.Wallet.RecentAttempts;
        var window = TimeSpan.FromSeconds(c.Velocity.WindowSeconds);
        while (attempts.Count > 0 && c.Now - attempts.Peek() >= window)
            attempts.Dequeue();

        if (attempts.Count >= c.Velocity.MaxPayments)
        {
            c.Wallet.BlockedUntil = c.Now + TimeSpan.FromSeconds(c.Velocity.BlockSeconds);
            return RejectReason.TooManyPayments;
        }

        attempts.Enqueue(c.Now);
        return RejectReason.None;
    }
}
