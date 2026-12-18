using PayLink.Application.Configuration;
using PayLink.Application.Fees;
using PayLink.Domain;

namespace PayLink.Application.Wallets;

/// <summary>
/// Accounts and Wallet module: the public interface other modules use.
/// Every public method takes one lock, so two payments at the same moment run one after the other (Hard Case #4).
/// </summary>
public sealed class WalletService
{
    public const long PayLinkWalletId = 1;     // PayLink's own fee income
    public const long BillersWalletId = 2;     // money owed to billers

    private readonly FeeCalculator _fees;
    private readonly IClock _clock;
    private readonly object _gate = new();
    private readonly Ledger _ledger = new();
    private readonly AuditLog _audit = new();
    private readonly PaymentCheck _checks = PaymentChecks.BuildDefault();   // chain of responsibility
    private readonly Dictionary<long, Wallet> _wallets = new();
    private readonly Dictionary<string, PaymentRecord> _payments = new();
    private readonly Dictionary<string, HoldResult> _holdResults = new();   // idempotency key -> first answer
    private LimitRules _limits;
    private VelocityRules _velocity;
    private long _nextWalletId = 3;

    public WalletService(BusinessRules rules, FeeCalculator fees, IClock clock)
    {
        _fees = fees;
        _clock = clock;
        _limits = rules.Limits;
        _velocity = rules.Velocity;
        _wallets[PayLinkWalletId] = new Wallet { Id = PayLinkWalletId, Name = "PayLink fee income", Owner = OwnerType.System };
        _wallets[BillersWalletId] = new Wallet { Id = BillersWalletId, Name = "Money owed to billers", Owner = OwnerType.System };
    }

    public long RegisterCustomer(string name, string actor = "system")
    {
        lock (_gate) return RegisterWallet(name, OwnerType.Customer, actor);
    }

    public long RegisterAgent(string name, string actor = "system")
    {
        lock (_gate) return RegisterWallet(name, OwnerType.Agent, actor);
    }

    /// <summary>Throws KeyNotFoundException if the wallet does not exist.</summary>
    public WalletInfo GetWallet(long walletId)
    {
        lock (_gate) return FindWallet(walletId).ToInfo();
    }

    /// <summary>Returns false (and does nothing) if the same idempotency key was already used.</summary>
    public bool TopUp(long walletId, Money amount, string idempotencyKey, string actor = "system")
    {
        lock (_gate)
        {
            FindWallet(walletId);
            if (amount <= Money.Zero) throw new ArgumentException("top-up must be positive", nameof(amount));
            if (_ledger.HasKey(idempotencyKey)) return false;   // idempotent: already applied

            Post(walletId, Bucket.Available, amount, EntryType.TopUp, "", idempotencyKey);
            RecordAudit(actor, "TOPUP", "wallet top-up", walletId, "", amount);
            return true;
        }
    }

    /// <summary>
    /// Step 5 of a payment: check the rules, then move amount + fee from AVAILABLE to HELD.
    /// The same idempotency key twice returns the first result and does nothing again (FR-10).
    /// </summary>
    public HoldResult Hold(long walletId, string paymentRef, Money amount, Money fee, string idempotencyKey,
        long agentId = 0, string actor = "system")
    {
        lock (_gate)
        {
            // Hard Case #1: the same request again gets the first answer, nothing is applied twice.
            if (_holdResults.TryGetValue(idempotencyKey, out var earlier)) return earlier;

            var wallet = FindWallet(walletId);
            if (amount <= Money.Zero) throw new ArgumentException("amount must be positive", nameof(amount));
            if (fee < Money.Zero) throw new ArgumentException("fee cannot be negative", nameof(fee));
            if (_payments.ContainsKey(paymentRef)) throw new ArgumentException("payment reference already used", nameof(paymentRef));
            if (agentId != 0 && FindWallet(agentId).Owner != OwnerType.Agent)
                throw new ArgumentException("agent wallet is not an agent", nameof(agentId));

            var now = _clock.UtcNow;
            var today = _clock.Today;
            var total = amount + fee;
            var context = new CheckContext(wallet, amount, PaidToday(walletId, today), now, _limits, _velocity);
            var reason = _checks.Check(context);
            if (reason == RejectReason.None && _ledger.Balance(walletId, Bucket.Available) < total)
                reason = RejectReason.InsufficientFunds;

            var result = new HoldResult(reason == RejectReason.None, reason, paymentRef);
            if (result.Held)
            {
                _payments[paymentRef] = new PaymentRecord(paymentRef, walletId, agentId, amount, fee,
                    Money.Zero, PaymentStatus.Held, today);
                Post(walletId, Bucket.Available, -total, EntryType.Hold, paymentRef, idempotencyKey + ":available");
                Post(walletId, Bucket.Held, total, EntryType.Hold, paymentRef, idempotencyKey + ":held");
                RecordAudit(actor, "HOLD", "funds held for payment", walletId, paymentRef, total);
            }
            else
            {
                RecordAudit(actor, "HOLD_REJECTED", reason.Describe(), walletId, paymentRef, total);
            }

            _holdResults[idempotencyKey] = result;
            return result;
        }
    }

    /// <summary>The payment failed: HELD goes back to AVAILABLE. False if the payment is not in Held state.</summary>
    public bool Release(string paymentRef, string actor = "system")
    {
        lock (_gate)
        {
            var payment = _payments[paymentRef];   // KeyNotFoundException if unknown
            if (payment.Status != PaymentStatus.Held) return false;

            var total = payment.Amount + payment.Fee;
            Post(payment.WalletId, Bucket.Held, -total, EntryType.Release, paymentRef, $"release:{paymentRef}:held");
            Post(payment.WalletId, Bucket.Available, total, EntryType.Release, paymentRef, $"release:{paymentRef}:available");
            _payments[paymentRef] = payment with { Status = PaymentStatus.Released };
            RecordAudit(actor, "RELEASE", "payment failed, hold released", payment.WalletId, paymentRef, total);
            return true;
        }
    }

    /// <summary>
    /// The payment completed: the held money is spent. The amount goes to the billers, the fee to PayLink,
    /// and the agent's commission (if any) from PayLink to the agent.
    /// </summary>
    public bool Charge(string paymentRef, string actor = "system")
    {
        lock (_gate)
        {
            var payment = _payments[paymentRef];
            if (payment.Status != PaymentStatus.Held) return false;

            var total = payment.Amount + payment.Fee;
            var key = $"charge:{paymentRef}:";
            Post(payment.WalletId, Bucket.Held, -total, EntryType.Charge, paymentRef, key + "held");
            Post(BillersWalletId, Bucket.Available, payment.Amount, EntryType.Charge, paymentRef, key + "biller");
            if (payment.Fee > Money.Zero)
                Post(PayLinkWalletId, Bucket.Available, payment.Fee, EntryType.FeeIncome, paymentRef, key + "fee");

            var commission = Money.Zero;
            if (payment.AgentId != 0 && payment.Fee > Money.Zero)
            {
                commission = _fees.AgentCommission(payment.Fee);
                if (commission > Money.Zero)
                {
                    Post(PayLinkWalletId, Bucket.Available, -commission, EntryType.Commission, paymentRef, key + "comm-paylink");
                    Post(payment.AgentId, Bucket.Available, commission, EntryType.Commission, paymentRef, key + "comm-agent");
                }
            }

            _payments[paymentRef] = payment with { Status = PaymentStatus.Charged, Commission = commission };
            RecordAudit(actor, "CHARGE", "payment completed", payment.WalletId, paymentRef, total);
            return true;
        }
    }

    /// <summary>Throws KeyNotFoundException for an unknown reference.</summary>
    public PaymentRecord GetPayment(string paymentRef)
    {
        lock (_gate) return _payments[paymentRef];
    }

    /// <summary>
    /// FR-27: a completed payment is refunded after support approves it. The customer gets amount + fee back;
    /// PayLink's fee and the agent's commission are reversed.
    /// </summary>
    public RefundResult Refund(string paymentRef, string actor, string reason = "approved by support")
    {
        lock (_gate)
        {
            var payment = _payments[paymentRef];
            if (payment.Status != PaymentStatus.Charged)
                return new RefundResult(false, "only completed payments can be refunded");

            // the agent may have spent the commission already: never push a balance below zero
            if (payment.Commission > Money.Zero && _ledger.Balance(payment.AgentId, Bucket.Available) < payment.Commission)
                return new RefundResult(false, "agent balance is too low to take the commission back");

            var total = payment.Amount + payment.Fee;
            var key = $"refund:{paymentRef}:";
            Post(payment.WalletId, Bucket.Available, total, EntryType.Refund, paymentRef, key + "customer");
            Post(BillersWalletId, Bucket.Available, -payment.Amount, EntryType.Refund, paymentRef, key + "biller");
            if (payment.Fee > Money.Zero)
                Post(PayLinkWalletId, Bucket.Available, -payment.Fee, EntryType.Refund, paymentRef, key + "fee");
            if (payment.Commission > Money.Zero)
            {
                Post(payment.AgentId, Bucket.Available, -payment.Commission, EntryType.Refund, paymentRef, key + "comm-agent");
                Post(PayLinkWalletId, Bucket.Available, payment.Commission, EntryType.Refund, paymentRef, key + "comm-paylink");
            }

            _payments[paymentRef] = payment with { Status = PaymentStatus.Refunded };
            RecordAudit(actor, "REFUND", reason, payment.WalletId, paymentRef, total);
            return new RefundResult(true, "");
        }
    }

    /// <summary>FR-2: a verified account has higher limits.</summary>
    public void UpgradeToVerified(long walletId, string actor)
    {
        lock (_gate)
        {
            var wallet = FindWallet(walletId);
            if (wallet.Owner == OwnerType.System) throw new ArgumentException("system wallets cannot be upgraded", nameof(walletId));
            wallet.Level = VerificationLevel.Verified;
            RecordAudit(actor, "UPGRADE", "verification level raised to VERIFIED", walletId);
        }
    }

    /// <summary>FR-21: support blocks an account.</summary>
    public void BlockWallet(long walletId, string actor, string reason)
    {
        lock (_gate)
        {
            FindWallet(walletId).BlockedManually = true;
            RecordAudit(actor, "BLOCK", reason, walletId);
        }
    }

    /// <summary>FR-21: support unblocks an account (this also ends a velocity block).</summary>
    public void UnblockWallet(long walletId, string actor, string reason)
    {
        lock (_gate)
        {
            var wallet = FindWallet(walletId);
            wallet.BlockedManually = false;
            wallet.BlockedUntil = DateTimeOffset.MinValue;
            wallet.RecentAttempts.Clear();
            RecordAudit(actor, "UNBLOCK", reason, walletId);
        }
    }

    /// <summary>FR-24: an admin changes the limits without redeploying. Applies to the next payment.</summary>
    public void UpdateLimits(LimitRules limits, string actor)
    {
        lock (_gate)
        {
            _limits = limits;
            RecordAudit(actor, "UPDATE_LIMITS", "payment limits changed by admin", 0);
        }
    }

    public Balance GetBalance(long walletId)
    {
        lock (_gate)
        {
            FindWallet(walletId);
            return new Balance(_ledger.Balance(walletId, Bucket.Available), _ledger.Balance(walletId, Bucket.Held));
        }
    }

    public IReadOnlyList<LedgerEntry> History(long walletId)
    {
        lock (_gate)
        {
            FindWallet(walletId);
            return _ledger.EntriesFor(walletId);
        }
    }

    public IReadOnlyList<LedgerEntry> LedgerEntries
    {
        get { lock (_gate) return _ledger.All.ToList(); }
    }

    public IReadOnlyList<AuditEntry> AuditEntries
    {
        get { lock (_gate) return _audit.Entries.ToList(); }
    }

    // ---------- helpers: callers already hold _gate ----------

    private Wallet FindWallet(long walletId) => _wallets[walletId];   // KeyNotFoundException if unknown

    private long RegisterWallet(string name, OwnerType owner, string actor)
    {
        var wallet = new Wallet { Id = _nextWalletId++, Name = name, Owner = owner };
        _wallets[wallet.Id] = wallet;
        var kind = owner == OwnerType.Agent ? "agent" : "customer";
        RecordAudit(actor, "REGISTER", $"new {kind} {name}", wallet.Id);
        return wallet.Id;
    }

    /// <summary>Bill amounts already held or completed today (failed payments do not count).</summary>
    private Money PaidToday(long walletId, DateOnly today)
    {
        var used = Money.Zero;
        foreach (var payment in _payments.Values)
            if (payment.WalletId == walletId && payment.Date == today &&
                payment.Status is PaymentStatus.Held or PaymentStatus.Charged)
                used += payment.Amount;
        return used;
    }

    /// <summary>The only place that writes to the ledger.</summary>
    private void Post(long walletId, Bucket bucket, Money amount, EntryType type, string paymentRef, string key) =>
        _ledger.Append(new LedgerEntry(0, walletId, bucket, amount, type, paymentRef, key, _clock.UtcNow, _clock.Today));

    private void RecordAudit(string actor, string action, string reason, long walletId,
        string paymentRef = "", Money amount = default) =>
        _audit.Record(new AuditEntry(0, _clock.UtcNow, actor, action, reason, walletId, paymentRef, amount));
}
