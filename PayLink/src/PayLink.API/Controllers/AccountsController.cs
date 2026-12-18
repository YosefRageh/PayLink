using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PayLink.Domain.Entities;
using PayLink.Infrastructure.Persistence;

namespace PayLink.API.Controllers;

[ApiController]
[Route("api/accounts")]
public sealed class AccountsController : ControllerBase
{
    private readonly PayLinkDbContext _db;
    private readonly IConfiguration _configuration;

    public AccountsController(PayLinkDbContext db, IConfiguration configuration)
    {
        _db = db;
        _configuration = configuration;
    }

    [HttpPost("register")]
    [ProducesResponseType(typeof(AccountRegistrationResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<AccountRegistrationResponse>> Register(RegisterAccountRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Phone))
            return BadRequest(new { error = "Name and phone are required." });
        if (await _db.Users.AnyAsync(x => x.Phone == request.Phone.Trim(), cancellationToken))
            return Conflict(new { error = "An account with this phone number already exists." });

        var user = new User(request.Name, request.Phone);
        var wallet = new Wallet(Guid.NewGuid(), user.Id);
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        _db.Users.Add(user);
        _db.Wallets.Add(wallet);
        _db.AuditLogs.Add(new AuditLog("Customer", "AccountRegistered", "User", user.Id.ToString(), "Customer account and wallet created."));
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Conflict(new { error = "An account with this phone number already exists." });
        }

        var response = new AccountRegistrationResponse(user.Id, user.Name, user.Phone, user.VerificationLevel, wallet.Id);
        return CreatedAtAction(nameof(GetAccount), new { accountId = user.Id }, response);
    }

    [HttpGet("{accountId:guid}")]
    public async Task<ActionResult<AccountDetailsResponse>> GetAccount(Guid accountId, CancellationToken cancellationToken)
    {
        var user = await _db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == accountId, cancellationToken);
        if (user is null) return NotFound();
        var wallet = await _db.Wallets.Include(x => x.Entries).AsNoTracking().SingleOrDefaultAsync(x => x.UserId == accountId, cancellationToken);
        if (wallet is null) return NotFound(new { error = "Wallet was not found." });
        return Ok(new AccountDetailsResponse(user.Id, user.Name, user.Phone, user.Role, user.VerificationLevel, user.Blocked,
            wallet.Id, wallet.AvailableBalance, wallet.HeldBalance));
    }

    [HttpPost("{accountId:guid}/verify")]
    public async Task<IActionResult> UpgradeVerification(Guid accountId, CancellationToken cancellationToken)
    {
        var user = await _db.Users.SingleOrDefaultAsync(x => x.Id == accountId, cancellationToken);
        if (user is null) return NotFound();
        user.UpgradeVerification();
        _db.AuditLogs.Add(new AuditLog("Customer", "VerificationUpgraded", "User", user.Id.ToString(), "Verification level set to Verified in the coursework simulation."));
        await _db.SaveChangesAsync(cancellationToken);
        return Ok(new { userId = user.Id, verificationLevel = user.VerificationLevel });
    }

    [HttpPost("{accountId:guid}/block")]
    public async Task<IActionResult> Block(Guid accountId, [FromHeader(Name = "X-Admin-Key")] string? adminKey, CancellationToken cancellationToken)
    {
        if (!AdminAccess.IsAuthorized(_configuration, adminKey)) return Unauthorized();
        var user = await _db.Users.SingleOrDefaultAsync(x => x.Id == accountId, cancellationToken);
        if (user is null) return NotFound();
        user.BlockAccount();
        _db.AuditLogs.Add(new AuditLog("Support", "AccountBlocked", "User", user.Id.ToString(), "Account blocked by support."));
        await _db.SaveChangesAsync(cancellationToken);
        return Ok(new { userId = user.Id, blocked = true });
    }

    [HttpPost("{accountId:guid}/unblock")]
    public async Task<IActionResult> Unblock(Guid accountId, [FromHeader(Name = "X-Admin-Key")] string? adminKey, CancellationToken cancellationToken)
    {
        if (!AdminAccess.IsAuthorized(_configuration, adminKey)) return Unauthorized();
        var user = await _db.Users.SingleOrDefaultAsync(x => x.Id == accountId, cancellationToken);
        if (user is null) return NotFound();
        user.UnblockAccount();
        _db.AuditLogs.Add(new AuditLog("Support", "AccountUnblocked", "User", user.Id.ToString(), "Account unblocked by support."));
        await _db.SaveChangesAsync(cancellationToken);
        return Ok(new { userId = user.Id, blocked = false });
    }
}

public sealed record RegisterAccountRequest(string Name, string Phone);
public sealed record AccountRegistrationResponse(Guid UserId, string Name, string Phone, string VerificationLevel, Guid WalletId);
public sealed record AccountDetailsResponse(Guid UserId, string Name, string Phone, string Role, string VerificationLevel, bool Blocked,
    Guid WalletId, decimal AvailableBalance, decimal HeldBalance);
