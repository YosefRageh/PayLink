using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PayLink.Domain.Constants;
using PayLink.Infrastructure.Persistence;

namespace PayLink.API.Controllers;

[ApiController]
[Route("api/admin")]
public sealed class AdminController : ControllerBase
{
    private readonly PayLinkDbContext _db;
    private readonly IConfiguration _configuration;

    public AdminController(PayLinkDbContext db, IConfiguration configuration)
    {
        _db = db;
        _configuration = configuration;
    }

    [HttpGet("audit-logs")]
    public async Task<IActionResult> GetAuditLogs([FromHeader(Name = "X-Admin-Key")] string? adminKey,
        [FromQuery] int take = 100, CancellationToken cancellationToken = default)
    {
        if (!AdminAccess.IsAuthorized(_configuration, adminKey)) return Unauthorized();
        take = Math.Clamp(take, 1, 500);
        var entries = await _db.AuditLogs.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).Take(take)
            .Select(x => new { x.Id, x.Actor, x.Action, x.SubjectType, x.SubjectId, x.Details, x.CreatedAtUtc })
            .ToListAsync(cancellationToken);
        return Ok(entries);
    }

    [HttpGet("reports/daily")]
    public async Task<IActionResult> GetDailyReport([FromHeader(Name = "X-Admin-Key")] string? adminKey,
        [FromQuery] DateOnly? date, CancellationToken cancellationToken)
    {
        if (!AdminAccess.IsAuthorized(_configuration, adminKey)) return Unauthorized();
        var day = date ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var start = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var end = start.AddDays(1);
        var paymentIds = await _db.LedgerEntries.AsNoTracking()
            .Where(x => x.CreatedAtUtc >= start && x.CreatedAtUtc < end)
            .Select(x => x.PaymentId).Distinct().ToListAsync(cancellationToken);
        var payments = await _db.Payments.AsNoTracking().Where(x => paymentIds.Contains(x.Id) && x.BillerServiceId != BillerServiceIds.WalletFunding)
            .ToListAsync(cancellationToken);
        var commissionRows = await (from entry in _db.LedgerEntries.AsNoTracking()
                                    join payment in _db.Payments.AsNoTracking() on entry.PaymentId equals payment.Id
                                    join wallet in _db.Wallets.AsNoTracking() on entry.WalletId equals wallet.Id
                                    join user in _db.Users.AsNoTracking() on wallet.UserId equals user.Id
                                    where paymentIds.Contains(payment.Id)
                                          && user.Role == "Agent"
                                          && payment.AgentUserId == user.Id
                                          && entry.Type == PayLink.Domain.Enums.LedgerEntryType.Credit
                                    select new { payment.BillerServiceId, entry.Amount }).ToListAsync(cancellationToken);

        var report = payments.GroupBy(x => x.BillerServiceId).Select(group => new
        {
            billerServiceId = group.Key,
            paymentCount = group.Count(),
            completedCount = group.Count(x => x.Status == PayLink.Domain.Enums.PaymentStatus.Completed),
            failedCount = group.Count(x => x.Status == PayLink.Domain.Enums.PaymentStatus.Failed),
            unknownCount = group.Count(x => x.Status == PayLink.Domain.Enums.PaymentStatus.Unknown),
            totalAmount = group.Sum(x => x.Amount),
            totalFees = group.Where(x => x.Status == PayLink.Domain.Enums.PaymentStatus.Completed).Sum(x => x.Fee),
            agentCommissionPaid = commissionRows.Where(x => x.BillerServiceId == group.Key).Sum(x => x.Amount)
        }).ToList();
        var totalFees = payments.Where(x => x.Status == PayLink.Domain.Enums.PaymentStatus.Completed).Sum(x => x.Fee);
        var totalCommission = commissionRows.Sum(x => x.Amount);
        return Ok(new
        {
            date = day.ToString("yyyy-MM-dd"),
            totalPayments = payments.Count,
            totalFees,
            totalAgentCommissionPaid = totalCommission,
            byBiller = report
        });
    }
}
