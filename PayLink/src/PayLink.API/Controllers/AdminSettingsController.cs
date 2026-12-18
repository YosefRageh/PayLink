using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PayLink.Application.Payments;
using PayLink.Domain.Entities;
using PayLink.Infrastructure.Persistence;

namespace PayLink.API.Controllers;

[ApiController]
[Route("api/admin/settings")]
public sealed class AdminSettingsController : ControllerBase
{
    private static readonly IReadOnlyDictionary<string, (decimal Minimum, decimal Maximum)> NumericSettings =
        new Dictionary<string, (decimal Minimum, decimal Maximum)>(StringComparer.OrdinalIgnoreCase)
        {
            ["Fees.ElectricityWaterFixedFee"] = (0m, 100m),
            ["Fees.MobilePercentage"] = (0m, 1m),
            ["Fees.MobileMinimumFee"] = (0m, 100m),
            ["Fees.InternetThreshold"] = (0m, 10000m),
            ["Fees.InternetLowFee"] = (0m, 100m),
            ["Fees.InternetHighFee"] = (0m, 100m),
            ["Limits.BasicDaily"] = (5m, 1000000m),
            ["Limits.VerifiedDaily"] = (5m, 1000000m),
            ["Agents.CommissionRate"] = (0m, 1m)
        };

    private readonly PayLinkDbContext _db;
    private readonly IConfiguration _configuration;

    public AdminSettingsController(PayLinkDbContext db, IConfiguration configuration)
    {
        _db = db;
        _configuration = configuration;
    }

    [HttpGet]
    public async Task<IActionResult> GetSettings(
        [FromHeader(Name = "X-Admin-Key")] string? adminKey,
        CancellationToken cancellationToken)
    {
        if (!AdminAccess.IsAuthorized(_configuration, adminKey)) return Unauthorized();
        var settings = await _db.PlatformSettings.AsNoTracking()
            .OrderBy(x => x.Key)
            .Select(x => new { x.Key, x.Value, x.UpdatedAtUtc })
            .ToListAsync(cancellationToken);
        return Ok(settings);
    }

    [HttpPut("{key}")]
    public async Task<IActionResult> UpdateSetting(
        string key,
        UpdatePlatformSettingRequest request,
        [FromHeader(Name = "X-Admin-Key")] string? adminKey,
        CancellationToken cancellationToken)
    {
        if (!AdminAccess.IsAuthorized(_configuration, adminKey)) return Unauthorized();
        if (!NumericSettings.TryGetValue(key, out var range))
            return BadRequest(new { error = "This setting key cannot be edited through the API." });

        if (!decimal.TryParse(request.Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var value) ||
            value < range.Minimum || value > range.Maximum)
        {
            return BadRequest(new { error = $"Value must be a number between {range.Minimum} and {range.Maximum}." });
        }

        var normalizedValue = value.ToString(CultureInfo.InvariantCulture);
        var setting = await _db.PlatformSettings.SingleOrDefaultAsync(x => x.Key == key, cancellationToken);
        if (setting is null) _db.PlatformSettings.Add(new PlatformSetting(key, normalizedValue));
        else setting.Update(normalizedValue);

        _db.AuditLogs.Add(new AuditLog("Admin", "PlatformSettingUpdated", "PlatformSetting", key,
            $"Value changed to {normalizedValue}."));
        await _db.SaveChangesAsync(cancellationToken);
        return Ok(new { key, value = normalizedValue });
    }

    [HttpPut("promotions")]
    public async Task<IActionResult> UpdatePromotions(
        UpdatePromotionsRequest request,
        [FromHeader(Name = "X-Admin-Key")] string? adminKey,
        CancellationToken cancellationToken)
    {
        if (!AdminAccess.IsAuthorized(_configuration, adminKey)) return Unauthorized();
        if (request.Promotions is null || request.Promotions.Count > 100)
            return BadRequest(new { error = "Provide between zero and one hundred promotions." });

        foreach (var promotion in request.Promotions)
        {
            if (promotion.BillerServiceId == Guid.Empty || promotion.EndsAtUtc < promotion.StartsAtUtc)
                return BadRequest(new { error = "Each promotion needs a biller service and a valid UTC date range." });
            if (!await _db.BillerServices.AnyAsync(x => x.Id == promotion.BillerServiceId, cancellationToken))
                return BadRequest(new { error = $"Biller service {promotion.BillerServiceId} was not found." });
        }

        var json = JsonSerializer.Serialize(request.Promotions);
        var setting = await _db.PlatformSettings.SingleOrDefaultAsync(x => x.Key == "Fees.Promotions", cancellationToken);
        if (setting is null) _db.PlatformSettings.Add(new PlatformSetting("Fees.Promotions", json));
        else setting.Update(json);

        _db.AuditLogs.Add(new AuditLog("Admin", "FeePromotionsUpdated", "PlatformSetting", "Fees.Promotions",
            $"Configured {request.Promotions.Count} fee promotion(s)."));
        await _db.SaveChangesAsync(cancellationToken);
        return Ok(new { promotionCount = request.Promotions.Count });
    }
}

public sealed record UpdatePlatformSettingRequest(string Value);
public sealed record FeePromotionRequest(Guid BillerServiceId, DateTimeOffset StartsAtUtc, DateTimeOffset EndsAtUtc);
public sealed record UpdatePromotionsRequest(List<FeePromotionRequest> Promotions);
