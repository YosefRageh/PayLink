using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PayLink.Domain.Entities;
using PayLink.Infrastructure.Persistence;

namespace PayLink.API.Controllers;

[ApiController]
[Route("api/payments")]
public sealed class PaymentQueriesController : ControllerBase
{
    private readonly PayLinkDbContext _db;
    private readonly IConfiguration _configuration;

    public PaymentQueriesController(PayLinkDbContext db, IConfiguration configuration)
    {
        _db = db;
        _configuration = configuration;
    }

    [HttpGet("{paymentId:guid}")]
    public async Task<IActionResult> GetById(Guid paymentId, CancellationToken cancellationToken)
    {
        var payment = await _db.Payments.AsNoTracking().SingleOrDefaultAsync(x => x.Id == paymentId, cancellationToken);
        if (payment is null) return NotFound();
        return Ok(new
        {
            payment.Id,
            payment.Reference,
            payment.WalletId,
            payment.BillerServiceId,
            payment.Amount,
            payment.Fee,
            total = payment.Amount + payment.Fee,
            status = payment.Status.ToString()
        });
    }

    [HttpGet("by-reference/{reference}")]
    public async Task<IActionResult> GetByReference(string reference, [FromHeader(Name = "X-Admin-Key")] string? adminKey, CancellationToken cancellationToken)
    {
        if (!AdminAccess.IsAuthorized(_configuration, adminKey)) return Unauthorized();
        var payment = await _db.Payments.AsNoTracking().SingleOrDefaultAsync(x => x.Reference == reference, cancellationToken);
        if (payment is null) return NotFound();
        var history = await _db.PaymentStatusHistories.AsNoTracking().Where(x => x.PaymentId == payment.Id)
            .OrderBy(x => x.CreatedAtUtc).ToListAsync(cancellationToken);
        return Ok(new
        {
            payment.Id,
            payment.Reference,
            payment.WalletId,
            payment.BillerServiceId,
            payment.Amount,
            payment.Fee,
            total = payment.Amount + payment.Fee,
            status = payment.Status.ToString(),
            history
        });
    }

    [HttpGet("wallet/{walletId:guid}")]
    public async Task<IActionResult> GetWalletPayments(Guid walletId, CancellationToken cancellationToken)
    {
        var walletExists = await _db.Wallets.AnyAsync(x => x.Id == walletId, cancellationToken);
        if (!walletExists) return NotFound();
        var payments = await _db.Payments.AsNoTracking().Where(x => x.WalletId == walletId)
            .OrderByDescending(x => x.Id).Select(x => new { x.Id, x.Reference, x.BillerServiceId, x.Amount, x.Fee, total = x.Amount + x.Fee, status = x.Status.ToString() })
            .Take(100).ToListAsync(cancellationToken);
        return Ok(payments);
    }

    [HttpGet("{paymentId:guid}/history")]
    public async Task<IActionResult> GetHistory(Guid paymentId, CancellationToken cancellationToken)
    {
        if (!await _db.Payments.AnyAsync(x => x.Id == paymentId, cancellationToken)) return NotFound();
        var history = await _db.PaymentStatusHistories.AsNoTracking().Where(x => x.PaymentId == paymentId)
            .OrderBy(x => x.CreatedAtUtc).Select(x => new { x.FromStatus, x.ToStatus, x.Note, x.CreatedAtUtc }).ToListAsync(cancellationToken);
        return Ok(history);
    }
}
