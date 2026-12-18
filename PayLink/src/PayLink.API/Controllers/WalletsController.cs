using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PayLink.Domain.Constants;
using PayLink.Domain.Entities;
using PayLink.Infrastructure.Persistence;

namespace PayLink.API.Controllers;

[ApiController]
[Route("api/wallets")]
public sealed class WalletsController : ControllerBase
{
    private readonly PayLinkDbContext _db;

    public WalletsController(PayLinkDbContext db) => _db = db;

    [HttpGet("{walletId:guid}")]
    public async Task<IActionResult> GetWallet(Guid walletId, CancellationToken cancellationToken)
    {
        var wallet = await _db.Wallets.Include(x => x.Entries).AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == walletId, cancellationToken);
        if (wallet is null) return NotFound();
        return Ok(new { walletId = wallet.Id, userId = wallet.UserId, availableBalance = wallet.AvailableBalance, heldBalance = wallet.HeldBalance });
    }

    [HttpGet("{walletId:guid}/transactions")]
    public async Task<IActionResult> GetTransactions(Guid walletId, CancellationToken cancellationToken)
    {
        var exists = await _db.Wallets.AnyAsync(x => x.Id == walletId, cancellationToken);
        if (!exists) return NotFound();
        var entries = await _db.LedgerEntries.AsNoTracking().Where(x => x.WalletId == walletId)
            .OrderByDescending(x => x.CreatedAtUtc)
            .Select(x => new { x.Id, x.PaymentId, amount = x.Amount, type = x.Type.ToString(), x.CreatedAtUtc })
            .ToListAsync(cancellationToken);
        return Ok(entries);
    }

    [HttpPost("{walletId:guid}/top-ups")]
    public async Task<IActionResult> TopUp(
        Guid walletId,
        TopUpWalletRequest request,
        [FromHeader(Name = "Idempotency-Key")] string idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            return BadRequest(new { error = "Idempotency-Key header is required." });

        if (request.Amount < Payment.MinimumAmount || request.Amount > Payment.MaximumAmount)
            return BadRequest(new { error = $"Top-up amount must be between {Payment.MinimumAmount} and {Payment.MaximumAmount} EGP." });

        if (request.Method is not ("Card" or "AgentCash"))
            return BadRequest(new { error = "Method must be Card or AgentCash." });

        var key = idempotencyKey.Trim();

        var existing = await _db.Payments.AsNoTracking().SingleOrDefaultAsync(
            x => x.WalletId == walletId && x.IdempotencyKey == key,
            cancellationToken);

        if (existing is not null)
        {
            if (existing.BillerServiceId != BillerServiceIds.WalletFunding ||
                existing.Amount != request.Amount)
                return Conflict(new { error = "The idempotency key was already used with different transaction data." });

            return Ok(new
            {
                paymentId = existing.Id,
                reference = existing.Reference,
                status = existing.Status.ToString(),
                amount = existing.Amount,
                replayed = true
            });
        }

        // Keep the aggregate detached. The version update below is the
        // single atomic concurrency check for this wallet operation.
        var wallet = await _db.Wallets
            .AsNoTracking()
            .Include(x => x.Entries)
            .SingleOrDefaultAsync(x => x.Id == walletId, cancellationToken);

        if (wallet is null)
            return NotFound(new { error = "Wallet was not found." });

        var owner = await _db.Users.SingleOrDefaultAsync(
            x => x.Id == wallet.UserId, cancellationToken);

        if (owner is null)
            return NotFound(new { error = "Wallet owner was not found." });

        if (owner.UnblockIfExpired(DateTime.UtcNow))
            await _db.SaveChangesAsync(cancellationToken);

        if (owner.Blocked)
            return Conflict(new
            {
                error = "This account is blocked.",
                blockedUntilUtc = owner.BlockedUntilUtc
            });

        var payment = new Payment(
            Guid.NewGuid(),
            $"TOPUP-{Guid.NewGuid():N}",
            key,
            walletId,
            BillerServiceIds.WalletFunding,
            request.Amount,
            0m);

        payment.CompleteWalletFunding();

        var expectedVersion = wallet.BalanceVersion;
        wallet.Deposit(request.Amount, payment.Id);

        var creditEntry = wallet.Entries.Single(
            entry => entry.PaymentId == payment.Id &&
                     entry.Type == PayLink.Domain.Enums.LedgerEntryType.Credit);

        await using var transaction =
            await _db.Database.BeginTransactionAsync(cancellationToken);

        var updatedRows = await _db.Wallets
            .Where(candidate =>
                candidate.Id == walletId &&
                candidate.BalanceVersion == expectedVersion)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    candidate => candidate.BalanceVersion,
                    candidate => candidate.BalanceVersion + 1),
                cancellationToken);

        if (updatedRows != 1)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Conflict(new
            {
                error = "The wallet changed during top-up. Refresh and retry."
            });
        }

        _db.Payments.Add(payment);
        _db.LedgerEntries.Add(creditEntry);
        _db.PaymentStatusHistories.Add(
            new PaymentStatusHistory(
                payment.Id, null, payment.Status,
                $"Wallet top-up via {request.Method}."));

        _db.AuditLogs.Add(
            new AuditLog(
                owner.Id.ToString(),
                "WalletToppedUp",
                "Wallet",
                walletId.ToString(),
                $"Amount={request.Amount:0.00}; Method={request.Method}."));

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }

        return Ok(new
        {
            paymentId = payment.Id,
            reference = payment.Reference,
            status = payment.Status.ToString(),
            amount = payment.Amount,
            method = request.Method,
            replayed = false
        });
    }
}

public sealed record TopUpWalletRequest(decimal Amount, string Method);
