using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PayLink.Domain.Entities;
using PayLink.Domain.Enums;
using PayLink.Infrastructure.Persistence;

namespace PayLink.API.Controllers;

[ApiController]
[Route("api")]
public sealed class RefundsController : ControllerBase
{
    private readonly PayLinkDbContext _db;
    private readonly IConfiguration _configuration;

    public RefundsController(PayLinkDbContext db, IConfiguration configuration)
    {
        _db = db;
        _configuration = configuration;
    }

    [HttpPost("payments/{paymentId:guid}/refund-requests")]
    public async Task<IActionResult> RequestRefund(Guid paymentId, CreateRefundRequest request, CancellationToken cancellationToken)
    {
        var payment = await _db.Payments.AsNoTracking().SingleOrDefaultAsync(x => x.Id == paymentId, cancellationToken);
        if (payment is null) return NotFound(new { error = "Payment was not found." });
        if (payment.Status != PaymentStatus.Completed) return Conflict(new { error = "Only completed payments can be submitted for refund review." });
        var wallet = await _db.Wallets.AsNoTracking().SingleOrDefaultAsync(x => x.Id == payment.WalletId, cancellationToken);
        if (wallet is null) return NotFound(new { error = "Wallet was not found." });
        if (await _db.RefundRequests.AnyAsync(x => x.PaymentId == paymentId, cancellationToken))
            return Conflict(new { error = "A refund request already exists for this payment." });

        var refund = new RefundRequest(paymentId, wallet.UserId, request.Reason);
        _db.RefundRequests.Add(refund);
        _db.AuditLogs.Add(new AuditLog(wallet.UserId.ToString(), "RefundRequested", "Payment", paymentId.ToString(), refund.Reason));
        await _db.SaveChangesAsync(cancellationToken);
        return Created($"/api/refunds/requests/{refund.Id}", new { refund.Id, refund.PaymentId, refund.Status, refund.Reason, refund.CreatedAtUtc });
    }

    [HttpGet("refunds/requests")]
    public async Task<IActionResult> GetRefundRequests([FromHeader(Name = "X-Admin-Key")] string? adminKey,
        [FromQuery] string? status, CancellationToken cancellationToken)
    {
        if (!AdminAccess.IsAuthorized(_configuration, adminKey)) return Unauthorized();
        var query = _db.RefundRequests.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(x => x.Status == status.Trim());
        var requests = await query.OrderByDescending(x => x.CreatedAtUtc)
            .Select(x => new { x.Id, x.PaymentId, x.UserId, x.Reason, x.Status, x.CreatedAtUtc, x.ReviewedAtUtc, x.ReviewedBy, x.ReviewNote })
            .ToListAsync(cancellationToken);
        return Ok(requests);
    }

    [HttpPost("refunds/requests/{requestId:guid}/approve")]
    public Task<IActionResult> Approve(Guid requestId, ReviewRefundRequest request,
        [FromHeader(Name = "X-Admin-Key")] string? adminKey, CancellationToken cancellationToken) =>
        Review(requestId, true, request, adminKey, cancellationToken);

    [HttpPost("refunds/requests/{requestId:guid}/reject")]
    public Task<IActionResult> Reject(Guid requestId, ReviewRefundRequest request,
        [FromHeader(Name = "X-Admin-Key")] string? adminKey, CancellationToken cancellationToken) =>
        Review(requestId, false, request, adminKey, cancellationToken);

    private async Task<IActionResult> Review(Guid requestId, bool approve, ReviewRefundRequest review,
        string? adminKey, CancellationToken cancellationToken)
    {
        if (!AdminAccess.IsAuthorized(_configuration, adminKey)) return Unauthorized();
        var refund = await _db.RefundRequests.SingleOrDefaultAsync(x => x.Id == requestId, cancellationToken);
        if (refund is null) return NotFound();
        var payment = await _db.Payments.SingleOrDefaultAsync(x => x.Id == refund.PaymentId, cancellationToken);
        if (payment is null) return NotFound(new { error = "Payment was not found." });
        var wallet = await _db.Wallets.Include(x => x.Entries).SingleOrDefaultAsync(x => x.Id == payment.WalletId, cancellationToken);
        if (wallet is null) return NotFound(new { error = "Payment wallet data was not found." });

        if (approve && payment.Status != PaymentStatus.Completed)
            return Conflict(new { error = "Payment is no longer eligible for refund." });

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            if (approve)
            {
                wallet.RefundFunds(payment.Total, payment.Id);
                payment.TransitionTo(PaymentStatus.Refunded);
                refund.Approve("Admin", review.Note);
                _db.PaymentStatusHistories.Add(new PaymentStatusHistory(payment.Id, PaymentStatus.Completed, PaymentStatus.Refunded, "Refund approved."));
            }
            else
            {
                refund.Reject("Admin", review.Note);
            }

            _db.AuditLogs.Add(new AuditLog("Admin", approve ? "RefundApproved" : "RefundRejected", "Payment", payment.Id.ToString(), review.Note ?? ""));
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Ok(new
            {
                refund.Id,
                refund.PaymentId,
                refund.Status,
                paymentStatus = payment.Status.ToString(),
                availableBalance = wallet.AvailableBalance,
                heldBalance = wallet.HeldBalance
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Conflict(new { error = "The wallet changed during refund processing. Please retry." });
        }
        catch (InvalidOperationException exception)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Conflict(new { error = exception.Message });
        }
    }
}

public sealed record CreateRefundRequest(string Reason);
public sealed record ReviewRefundRequest(string? Note);
