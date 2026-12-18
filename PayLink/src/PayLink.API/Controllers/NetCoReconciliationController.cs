using Microsoft.AspNetCore.Mvc;
using PayLink.Application.Payments;

namespace PayLink.API.Controllers;

[ApiController]
[Route("api/reconciliation/netco")]
public sealed class NetCoReconciliationController : ControllerBase
{
    private const long MaxFileSize = 5_000_000;

    private readonly NetCoSettlementReconciliationService _reconciliationService;

    public NetCoReconciliationController(
        NetCoSettlementReconciliationService reconciliationService)
    {
        _reconciliationService = reconciliationService;
    }

    [HttpPost("reconcile")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxFileSize)]
    public async Task<ActionResult<SettlementReconciliationResult>> Reconcile(
        [FromForm] IFormFile? settlementFile,
        CancellationToken cancellationToken)
    {
        if (settlementFile is null || settlementFile.Length == 0)
            return BadRequest("A settlement CSV file is required.");

        if (settlementFile.Length > MaxFileSize)
            return BadRequest("Settlement file exceeds the 5 MB limit.");

        await using var stream = settlementFile.OpenReadStream();

        try
        {
            var result = await _reconciliationService.ReconcileAsync(
                stream,
                cancellationToken);

            return Ok(result);
        }
        catch (FormatException exception)
        {
            return BadRequest(new { error = exception.Message });
        }
    }
}
