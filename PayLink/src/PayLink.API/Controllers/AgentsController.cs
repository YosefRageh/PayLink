using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PayLink.Domain.Entities;
using PayLink.Infrastructure.Persistence;

namespace PayLink.API.Controllers;

[ApiController]
[Route("api/admin/agents")]
public sealed class AgentsController : ControllerBase
{
    private readonly PayLinkDbContext _db;
    private readonly IConfiguration _configuration;

    public AgentsController(PayLinkDbContext db, IConfiguration configuration)
    {
        _db = db;
        _configuration = configuration;
    }

    [HttpGet]
    public async Task<IActionResult> GetAgents(
        [FromHeader(Name = "X-Admin-Key")] string? adminKey,
        CancellationToken cancellationToken)
    {
        if (!AdminAccess.IsAuthorized(_configuration, adminKey)) return Unauthorized();

        var agents = await (from user in _db.Users.AsNoTracking()
                            join wallet in _db.Wallets.AsNoTracking() on user.Id equals wallet.UserId
                            where user.Role == "Agent"
                            orderby user.Name
                            select new
                            {
                                user.Id,
                                user.Name,
                                user.Phone,
                                user.Blocked,
                                walletId = wallet.Id
                            }).ToListAsync(cancellationToken);
        return Ok(agents);
    }

    [HttpPost]
    public async Task<IActionResult> CreateAgent(
        CreateAgentRequest request,
        [FromHeader(Name = "X-Admin-Key")] string? adminKey,
        CancellationToken cancellationToken)
    {
        if (!AdminAccess.IsAuthorized(_configuration, adminKey)) return Unauthorized();
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Phone))
            return BadRequest(new { error = "Agent name and phone are required." });

        var phone = request.Phone.Trim();
        if (await _db.Users.AnyAsync(x => x.Phone == phone, cancellationToken))
            return Conflict(new { error = "An account with this phone number already exists." });

        var agent = new User(request.Name, phone, "Agent");
        var wallet = new Wallet(Guid.NewGuid(), agent.Id);
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        _db.Users.Add(agent);
        _db.Wallets.Add(wallet);
        _db.AuditLogs.Add(new AuditLog("Admin", "AgentCreated", "User", agent.Id.ToString(), "Agent account and commission wallet created."));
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

        return Created($"/api/admin/agents/{agent.Id}", new
        {
            agentId = agent.Id,
            agent.Name,
            agent.Phone,
            role = agent.Role,
            walletId = wallet.Id
        });
    }
}

public sealed record CreateAgentRequest(string Name, string Phone);
