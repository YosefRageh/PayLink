using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using PayLink.Application.Payments;
using PayLink.Domain.Entities;
using PayLink.Domain.Enums;
using PayLink.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace PayLink.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class PaymentsController : ControllerBase
{
    private readonly PaymentProcessingService _paymentProcessingService;
    private readonly TopUpNetCallbackService _callbackService;
    private readonly IConfiguration _configuration;
    private readonly PayLinkDbContext _db;

    public PaymentsController(
        PaymentProcessingService paymentProcessingService,
        TopUpNetCallbackService callbackService,
        IConfiguration configuration,
        PayLinkDbContext db)
    {
        _paymentProcessingService = paymentProcessingService;
        _callbackService = callbackService;
        _configuration = configuration;
        _db = db;
    }

    [HttpPost("quote")]
    [ProducesResponseType(typeof(PaymentQuoteResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PaymentQuoteResponse>> QuotePayment(
        [FromBody] PaymentQuoteRequest request,
        CancellationToken cancellationToken)
    {
        var feeRuleServiceId = await ResolveFeeRuleServiceIdAsync(request.BillerServiceId, cancellationToken);
        if (!feeRuleServiceId.HasValue)
            return BadRequest(new { error = "The selected biller service is not active or has no configured fee rule." });

        try
        {
            var calculator = await BuildFeeCalculatorAsync(cancellationToken);
            var fee = calculator.CalculateForService(request.BillerServiceId, feeRuleServiceId.Value, request.Amount);

            return Ok(new PaymentQuoteResponse(
                request.Amount,
                fee,
                request.Amount + fee));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { error = exception.Message });
        }
    }

    [HttpPost]
    [ProducesResponseType(typeof(PaymentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PaymentResponse>> CreatePayment(
        [FromBody] CreatePaymentRequest request,
        [FromHeader(Name = "Idempotency-Key")] string idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            return BadRequest("Idempotency-Key header is required.");

        try
        {
            var normalizedKey = idempotencyKey.Trim();
            var existingPayment = await _db.Payments.SingleOrDefaultAsync(
                x => x.WalletId == request.WalletId && x.IdempotencyKey == normalizedKey,
                cancellationToken);
            if (existingPayment is not null)
            {
                if (existingPayment.BillerServiceId != request.BillerServiceId ||
                    existingPayment.Amount != request.Amount ||
                    (existingPayment.AgentUserId.HasValue && existingPayment.AgentUserId != request.AgentUserId))
                {
                    return Conflict(new { error = "The idempotency key has already been used with different payment data." });
                }

                if (request.AgentUserId.HasValue && !existingPayment.AgentUserId.HasValue)
                {
                    var agentValidation = await ValidateAgentAsync(request.AgentUserId.Value, cancellationToken);
                    if (agentValidation is not null) return BadRequest(new { error = agentValidation });
                    existingPayment.AssignAgent(request.AgentUserId.Value);
                }

                await ApplyAgentCommissionIfCompletedAsync(existingPayment, cancellationToken);
                await _db.SaveChangesAsync(cancellationToken);
                return Ok(ToResponse(existingPayment));
            }

            if (request.AgentUserId.HasValue)
            {
                var agentValidation = await ValidateAgentAsync(request.AgentUserId.Value, cancellationToken);
                if (agentValidation is not null) return BadRequest(new { error = agentValidation });
            }

            var feeRuleServiceId = await ResolveFeeRuleServiceIdAsync(request.BillerServiceId, cancellationToken);
            if (!feeRuleServiceId.HasValue)
                return BadRequest(new { error = "The selected biller service is not active or has no configured fee rule." });

            var walletOwner = await (from wallet in _db.Wallets
                                     join user in _db.Users on wallet.UserId equals user.Id
                                     where wallet.Id == request.WalletId
                                     select user).SingleOrDefaultAsync(cancellationToken);
            if (walletOwner is null) return NotFound(new { error = "Wallet was not found." });

            if (walletOwner.UnblockIfExpired(DateTime.UtcNow))
                await _db.SaveChangesAsync(cancellationToken);
            if (walletOwner.Blocked)
                return Conflict(new { error = "This account is blocked.", blockedUntilUtc = walletOwner.BlockedUntilUtc });

            var nowUtc = DateTime.UtcNow;
            var recentPaymentCount = await (
                from entry in _db.LedgerEntries
                join wallet in _db.Wallets on entry.WalletId equals wallet.Id
                where wallet.UserId == walletOwner.Id
                      && entry.Type == LedgerEntryType.Hold
                      && entry.CreatedAtUtc >= nowUtc.AddSeconds(-60)
                select entry.PaymentId).Distinct().CountAsync(cancellationToken);

            if (recentPaymentCount >= 5)
            {
                walletOwner.TemporarilyBlock(TimeSpan.FromMinutes(10));
                _db.AuditLogs.Add(new AuditLog("RiskControl", "VelocityBlock", "User", walletOwner.Id.ToString(),
                    "More than five payment attempts were detected within sixty seconds."));
                await _db.SaveChangesAsync(cancellationToken);
                return Conflict(new
                {
                    error = "Payment velocity limit exceeded. Account blocked for ten minutes.",
                    blockedUntilUtc = walletOwner.BlockedUntilUtc
                });
            }

            var startOfDayUtc = nowUtc.Date;
            var dailyPaymentIds = await (
                from entry in _db.LedgerEntries
                join wallet in _db.Wallets on entry.WalletId equals wallet.Id
                where wallet.UserId == walletOwner.Id
                      && entry.Type == LedgerEntryType.Hold
                      && entry.CreatedAtUtc >= startOfDayUtc
                      && entry.CreatedAtUtc < startOfDayUtc.AddDays(1)
                select entry.PaymentId).Distinct().ToListAsync(cancellationToken);
            var dailyAmount = dailyPaymentIds.Count == 0
                ? 0m
                : await _db.Payments.Where(x => dailyPaymentIds.Contains(x.Id)
                    && x.BillerServiceId != PayLink.Domain.Constants.BillerServiceIds.WalletFunding
                    && x.Status != PaymentStatus.Failed
                    && x.Status != PaymentStatus.Rejected
                    && x.Status != PaymentStatus.Refunded)
                    .SumAsync(x => x.Amount, cancellationToken);
            var dailyLimit = walletOwner.VerificationLevel == "Verified"
                ? await GetDecimalSettingAsync("Limits.VerifiedDaily", 30_000m, cancellationToken)
                : await GetDecimalSettingAsync("Limits.BasicDaily", 5_000m, cancellationToken);
            if (dailyAmount + request.Amount > dailyLimit)
                return Conflict(new { error = $"Daily payment limit exceeded. Your limit is EGP {dailyLimit:0.00}; used EGP {dailyAmount:0.00}." });

            // The server calculates the fee. A caller-supplied fee is ignored.
            var calculator = await BuildFeeCalculatorAsync(cancellationToken);
            var fee = calculator.CalculateForService(request.BillerServiceId, feeRuleServiceId.Value, request.Amount);

            var command = new CreatePaymentCommand(
                Guid.NewGuid(),
                $"PAY-{Guid.NewGuid():N}",
                idempotencyKey,
                request.WalletId,
                request.BillerServiceId,
                request.Amount,
                fee);

            var payment = await _paymentProcessingService.ProcessAsync(command);
            if (request.AgentUserId.HasValue && !payment.AgentUserId.HasValue)
                payment.AssignAgent(request.AgentUserId.Value);

            await ApplyAgentCommissionIfCompletedAsync(payment, cancellationToken);
            await RecordPaymentHistoryAsync(payment, cancellationToken);
            return Ok(ToResponse(payment));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { error = exception.Message });
        }
        catch (DbUpdateConcurrencyException exception)
        {
            var detail = exception.GetBaseException().Message;
            var affected = string.Join("; ", exception.Entries.Select(entry =>
            {
                if (entry.Entity is Wallet wallet)
                {
                    var version = entry.Property(nameof(Wallet.BalanceVersion));
                    return $"Wallet {wallet.Id}: original={version.OriginalValue}, current={version.CurrentValue}, state={entry.State}";
                }
                return $"{entry.Metadata.ClrType.Name}: state={entry.State}";
            }));
            return Conflict(new
            {
                error = $"The wallet concurrency check failed. No funds were taken. Diagnostic: {detail}. Tracked entries: {affected}"
            });
        }
        catch (InvalidOperationException exception)
            when (exception.Message == "Wallet was not found.")
        {
            return NotFound(new { error = exception.Message });
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { error = exception.Message });
        }
    }

    [HttpPost("topupnet/callback")]
    [ProducesResponseType(typeof(PaymentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PaymentResponse>> TopUpNetCallback(
        [FromBody] TopUpNetCallbackRequest request,
        [FromHeader(Name = "X-TopUpNet-Secret")] string? callbackSecret)
    {
        var configuredSecret = _configuration[
            "Billers:TopUpNet:CallbackSecret"];

        if (string.IsNullOrWhiteSpace(configuredSecret) ||
            string.IsNullOrEmpty(callbackSecret))
        {
            return Unauthorized();
        }

        var expectedBytes = Encoding.UTF8.GetBytes(configuredSecret);
        var suppliedBytes = Encoding.UTF8.GetBytes(callbackSecret);

        if (expectedBytes.Length != suppliedBytes.Length ||
            !CryptographicOperations.FixedTimeEquals(
                expectedBytes, suppliedBytes))
        {
            return Unauthorized();
        }

        try
        {
            var payment = await _callbackService.HandleAsync(
                request.PaymentId,
                request.Succeeded,
                request.Message);

            await ApplyAgentCommissionIfCompletedAsync(payment, HttpContext.RequestAborted);

            if (!await _db.PaymentStatusHistories.AnyAsync(
                    x => x.PaymentId == payment.Id && x.ToStatus == payment.Status.ToString(), HttpContext.RequestAborted))
            {
                _db.PaymentStatusHistories.Add(new PaymentStatusHistory(
                    payment.Id, null, payment.Status, request.Message ?? "TopUpNet callback processed."));
                _db.AuditLogs.Add(new AuditLog("TopUpNet", "CallbackProcessed", "Payment", payment.Id.ToString(), payment.Status.ToString()));
                await _db.SaveChangesAsync(HttpContext.RequestAborted);
            }
            else
            {
                await _db.SaveChangesAsync(HttpContext.RequestAborted);
            }

            return Ok(ToResponse(payment));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { error = exception.Message });
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { error = "The wallet changed while processing the callback. Please retry the callback." });
        }
        catch (InvalidOperationException exception)
            when (exception.Message == "Payment was not found." ||
                  exception.Message == "Wallet was not found.")
        {
            return NotFound(new { error = exception.Message });
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { error = exception.Message });
        }
    }

    private async Task<Guid?> ResolveFeeRuleServiceIdAsync(Guid billerServiceId, CancellationToken cancellationToken)
    {
        var service = await _db.BillerServices.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == billerServiceId && x.IsActive, cancellationToken);
        if (service is null) return null;

        var category = service.Category.Replace(" ", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal)
            .ToLowerInvariant();

        return category switch
        {
            "electricity" or "water" or "utilities" =>
                string.Equals(service.ProviderName, "AquaCo", StringComparison.OrdinalIgnoreCase)
                    ? PayLink.Domain.Constants.BillerServiceIds.AquaCo
                    : PayLink.Domain.Constants.BillerServiceIds.ElectroCo,
            "mobile" or "mobiletopup" or "topup" => PayLink.Domain.Constants.BillerServiceIds.TopUpNet,
            "internet" => PayLink.Domain.Constants.BillerServiceIds.NetCo,
            _ => service.ProviderName.Trim().ToLowerInvariant() switch
            {
                "electroco" => PayLink.Domain.Constants.BillerServiceIds.ElectroCo,
                "aquaco" => PayLink.Domain.Constants.BillerServiceIds.AquaCo,
                "topupnet" => PayLink.Domain.Constants.BillerServiceIds.TopUpNet,
                "netco" => PayLink.Domain.Constants.BillerServiceIds.NetCo,
                _ => null
            }
        };
    }

    private async Task<PaymentFeeCalculator> BuildFeeCalculatorAsync(CancellationToken cancellationToken)
    {
        var feeConfiguration = _configuration.GetSection("Fees").Get<FeeConfiguration>() ?? new FeeConfiguration();
        var values = await _db.PlatformSettings.AsNoTracking()
            .ToDictionaryAsync(x => x.Key, x => x.Value, cancellationToken);

        ApplyDecimal(values, "Fees.ElectricityWaterFixedFee", value => feeConfiguration.ElectricityWaterFixedFee = value);
        ApplyDecimal(values, "Fees.MobilePercentage", value => feeConfiguration.MobilePercentage = value);
        ApplyDecimal(values, "Fees.MobileMinimumFee", value => feeConfiguration.MobileMinimumFee = value);
        ApplyDecimal(values, "Fees.InternetThreshold", value => feeConfiguration.InternetThreshold = value);
        ApplyDecimal(values, "Fees.InternetLowFee", value => feeConfiguration.InternetLowFee = value);
        ApplyDecimal(values, "Fees.InternetHighFee", value => feeConfiguration.InternetHighFee = value);

        if (values.TryGetValue("Fees.Promotions", out var promotionsJson))
        {
            try
            {
                feeConfiguration.Promotions = JsonSerializer.Deserialize<List<FeePromotion>>(promotionsJson,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new List<FeePromotion>();
            }
            catch (JsonException)
            {
                throw new InvalidOperationException("Stored fee promotion configuration is invalid JSON.");
            }
        }

        return new PaymentFeeCalculator(feeConfiguration);
    }

    private async Task<decimal> GetDecimalSettingAsync(string key, decimal fallback, CancellationToken cancellationToken)
    {
        var value = await _db.PlatformSettings.AsNoTracking()
            .Where(x => x.Key == key).Select(x => x.Value).SingleOrDefaultAsync(cancellationToken);
        return decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : fallback;
    }

    private static void ApplyDecimal(
        IReadOnlyDictionary<string, string> values,
        string key,
        Action<decimal> apply)
    {
        if (values.TryGetValue(key, out var raw) &&
            decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed))
        {
            apply(parsed);
        }
    }

    private async Task<string?> ValidateAgentAsync(Guid agentUserId, CancellationToken cancellationToken)
    {
        var agent = await _db.Users.SingleOrDefaultAsync(x => x.Id == agentUserId, cancellationToken);
        if (agent is null || !string.Equals(agent.Role, "Agent", StringComparison.OrdinalIgnoreCase))
            return "The selected agent account was not found.";

        if (agent.UnblockIfExpired(DateTime.UtcNow))
            await _db.SaveChangesAsync(cancellationToken);
        if (agent.Blocked)
            return "The selected agent account is blocked.";

        var hasWallet = await _db.Wallets.AnyAsync(x => x.UserId == agentUserId, cancellationToken);
        return hasWallet ? null : "The selected agent does not have a commission wallet.";
    }

    private async Task ApplyAgentCommissionIfCompletedAsync(
        PayLink.Domain.Entities.Payment payment,
        CancellationToken cancellationToken)
    {
        if (payment.Status != PaymentStatus.Completed || !payment.AgentUserId.HasValue || payment.Fee <= 0m)
            return;

        var agentWallet = await _db.Wallets.Include(x => x.Entries)
            .SingleOrDefaultAsync(x => x.UserId == payment.AgentUserId.Value, cancellationToken);
        if (agentWallet is null)
            throw new InvalidOperationException("The agent commission wallet was not found.");

        var alreadyCredited = await _db.LedgerEntries.AnyAsync(
            x => x.WalletId == agentWallet.Id && x.PaymentId == payment.Id && x.Type == LedgerEntryType.Credit,
            cancellationToken);
        if (alreadyCredited) return;

        var commissionRate = await GetDecimalSettingAsync("Agents.CommissionRate", 0.40m, cancellationToken);
        var commission = Math.Round(payment.Fee * commissionRate, 2, MidpointRounding.AwayFromZero);
        if (commission <= 0m) return;

        agentWallet.Deposit(commission, payment.Id);
        _db.AuditLogs.Add(new AuditLog(
            "PaymentProcessor", "AgentCommissionCredited", "Payment", payment.Id.ToString(),
            $"AgentUserId={payment.AgentUserId.Value}; Commission={commission:0.00}; Rate={commissionRate:P0} of service fee."));
    }

    private async Task RecordPaymentHistoryAsync(
        PayLink.Domain.Entities.Payment payment,
        CancellationToken cancellationToken)
    {
        if (await _db.PaymentStatusHistories.AnyAsync(x => x.PaymentId == payment.Id, cancellationToken))
            return;

        var statuses = new List<PaymentStatus> { PaymentStatus.Initiated };
        if (payment.Status != PaymentStatus.Rejected)
        {
            statuses.Add(PaymentStatus.FundsHeld);
            statuses.Add(PaymentStatus.SentToBiller);
        }
        if (payment.Status != PaymentStatus.Initiated && payment.Status != PaymentStatus.FundsHeld && payment.Status != PaymentStatus.SentToBiller)
            statuses.Add(payment.Status);

        PaymentStatus? previous = null;
        foreach (var status in statuses)
        {
            _db.PaymentStatusHistories.Add(new PaymentStatusHistory(payment.Id, previous, status,
                status == payment.Status ? "Observed payment result." : "Payment processing step."));
            previous = status;
        }

        _db.AuditLogs.Add(new AuditLog("PaymentProcessor", "PaymentProcessed", "Payment", payment.Id.ToString(),
            $"Reference={payment.Reference}; Status={payment.Status}; Amount={payment.Amount:0.00}; Fee={payment.Fee:0.00}."));
        await _db.SaveChangesAsync(cancellationToken);
    }

    private static PaymentResponse ToResponse(
        PayLink.Domain.Entities.Payment payment)
    {
        return new PaymentResponse(
            payment.Id,
            payment.Reference,
            payment.Status.ToString(),
            payment.Amount,
            payment.Fee,
            payment.Total);
    }
}

public sealed record PaymentQuoteRequest(
    Guid BillerServiceId,
    decimal Amount);

public sealed record PaymentQuoteResponse(
    decimal Amount,
    decimal Fee,
    decimal Total);

public sealed record CreatePaymentRequest(
    Guid WalletId,
    Guid BillerServiceId,
    decimal Amount,
    decimal? Fee = null,
    Guid? AgentUserId = null);

public sealed record TopUpNetCallbackRequest(
    Guid PaymentId,
    bool Succeeded,
    string? Message);

public sealed record PaymentResponse(
    Guid PaymentId,
    string Reference,
    string Status,
    decimal Amount,
    decimal Fee,
    decimal Total);