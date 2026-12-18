using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PayLink.Domain.Constants;
using PayLink.Domain.Entities;
using PayLink.Infrastructure.Persistence;

namespace PayLink.API.Controllers;

[ApiController]
[Route("api/billers")]
public sealed class BillersController : ControllerBase
{
    private readonly PayLinkDbContext _db;
    private readonly IConfiguration _configuration;

    public BillersController(PayLinkDbContext db, IConfiguration configuration)
    {
        _db = db;
        _configuration = configuration;
    }

    [HttpGet]
    public async Task<IActionResult> GetBillers(CancellationToken cancellationToken)
    {
        var billers = await _db.BillerServices.AsNoTracking().Where(x => x.IsActive)
            .GroupBy(x => x.ProviderName)
            .Select(x => new { name = x.Key, serviceCount = x.Count() })
            .OrderBy(x => x.name).ToListAsync(cancellationToken);
        return Ok(billers);
    }

    [HttpGet("services")]
    public async Task<IActionResult> GetServices([FromQuery] string? category, CancellationToken cancellationToken)
    {
        var query = _db.BillerServices.AsNoTracking().Where(x => x.IsActive);
        if (!string.IsNullOrWhiteSpace(category)) query = query.Where(x => x.Category == category.Trim());
        var services = await query.OrderBy(x => x.ProviderName).ThenBy(x => x.ServiceName)
            .Select(x => new BillerServiceResponse(x.Id, x.ProviderName, x.ServiceName, x.Category, x.Protocol, x.IsActive))
            .ToListAsync(cancellationToken);
        return Ok(services);
    }

    [HttpGet("{serviceId:guid}")]
    public async Task<IActionResult> GetService(Guid serviceId, CancellationToken cancellationToken)
    {
        var service = await _db.BillerServices.AsNoTracking().SingleOrDefaultAsync(x => x.Id == serviceId, cancellationToken);
        return service is null ? NotFound() : Ok(ToResponse(service));
    }

    [HttpGet("providers/{providerName}/services")]
    public async Task<IActionResult> GetProviderServices(string providerName, CancellationToken cancellationToken)
    {
        var services = await _db.BillerServices.AsNoTracking()
            .Where(x => x.IsActive && x.ProviderName == providerName)
            .Select(x => new BillerServiceResponse(x.Id, x.ProviderName, x.ServiceName, x.Category, x.Protocol, x.IsActive))
            .ToListAsync(cancellationToken);
        return Ok(services);
    }

    [HttpPost("services")]
    public async Task<IActionResult> CreateService(CreateBillerServiceRequest request,
        [FromHeader(Name = "X-Admin-Key")] string? adminKey, CancellationToken cancellationToken)
    {
        if (!AdminAccess.IsAuthorized(_configuration, adminKey)) return Unauthorized();
        var service = new BillerService(Guid.NewGuid(), request.ProviderName, request.ServiceName, request.Category, request.Protocol);
        _db.BillerServices.Add(service);
        _db.AuditLogs.Add(new AuditLog("Admin", "BillerServiceCreated", "BillerService", service.Id.ToString(), service.ServiceName));
        try { await _db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException) { return Conflict(new { error = "A service with this provider and name already exists." }); }
        return CreatedAtAction(nameof(GetService), new { serviceId = service.Id }, ToResponse(service));
    }

    [HttpPut("services/{serviceId:guid}")]
    public async Task<IActionResult> UpdateService(Guid serviceId, UpdateBillerServiceRequest request,
        [FromHeader(Name = "X-Admin-Key")] string? adminKey, CancellationToken cancellationToken)
    {
        if (!AdminAccess.IsAuthorized(_configuration, adminKey)) return Unauthorized();
        var service = await _db.BillerServices.SingleOrDefaultAsync(x => x.Id == serviceId, cancellationToken);
        if (service is null) return NotFound();
        service.Update(request.ProviderName, request.ServiceName, request.Category, request.Protocol);
        _db.AuditLogs.Add(new AuditLog("Admin", "BillerServiceUpdated", "BillerService", service.Id.ToString(), service.ServiceName));
        try { await _db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException) { return Conflict(new { error = "A service with this provider and name already exists." }); }
        return Ok(ToResponse(service));
    }

    [HttpPost("services/{serviceId:guid}/disable")]
    public Task<IActionResult> DisableService(Guid serviceId, [FromHeader(Name = "X-Admin-Key")] string? adminKey, CancellationToken cancellationToken) =>
        SetServiceActive(serviceId, false, adminKey, cancellationToken);

    [HttpPost("services/{serviceId:guid}/enable")]
    public Task<IActionResult> EnableService(Guid serviceId, [FromHeader(Name = "X-Admin-Key")] string? adminKey, CancellationToken cancellationToken) =>
        SetServiceActive(serviceId, true, adminKey, cancellationToken);

    private async Task<IActionResult> SetServiceActive(Guid serviceId, bool active, string? adminKey, CancellationToken cancellationToken)
    {
        if (!AdminAccess.IsAuthorized(_configuration, adminKey)) return Unauthorized();
        var service = await _db.BillerServices.SingleOrDefaultAsync(x => x.Id == serviceId, cancellationToken);
        if (service is null) return NotFound();
        if (active) service.Enable(); else service.Disable();
        _db.AuditLogs.Add(new AuditLog("Admin", active ? "BillerServiceEnabled" : "BillerServiceDisabled",
            "BillerService", service.Id.ToString(), service.ServiceName));
        await _db.SaveChangesAsync(cancellationToken);
        return Ok(ToResponse(service));
    }

    private static BillerServiceResponse ToResponse(BillerService service) =>
        new(service.Id, service.ProviderName, service.ServiceName, service.Category, service.Protocol, service.IsActive);
}

public sealed record CreateBillerServiceRequest(string ProviderName, string ServiceName, string Category, string Protocol);
public sealed record UpdateBillerServiceRequest(string ProviderName, string ServiceName, string Category, string Protocol);
public sealed record BillerServiceResponse(Guid BillerServiceId, string ProviderName, string ServiceName, string Category, string Protocol, bool IsActive);
