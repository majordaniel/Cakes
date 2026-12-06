using CakeShop.Api.Authorization;
using CakeShop.Infrastructure.Finance;
using Microsoft.AspNetCore.Mvc;
using Hangfire;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin/ledger")]
public sealed class AdminLedgerController(LedgerService ledger, IBackgroundJobClient jobs) : ControllerBase
{
    [HttpGet]
    [HasAnyPermission("ledger.view", "finance.view", "finance.view-branch")]
    public Task<CakeShop.Application.Finance.LedgerPage> List([FromQuery] Guid? branchId, [FromQuery] Guid? accountId,
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] string? source,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default) =>
        ledger.ListAsync(branchId, accountId, from, to, source, page, pageSize, ct);

    [HttpGet("accounts")]
    [HasAnyPermission("ledger.view", "finance.view", "finance.view-branch")]
    public Task<IReadOnlyList<CakeShop.Application.Finance.LedgerAccountResponse>> Accounts(CancellationToken ct) => ledger.ListAccountsAsync(ct);

    [HttpPost("backfill")]
    [HasPermission("ledger.manage")]
    public IActionResult Backfill()
    {
        var jobId = jobs.Enqueue<LedgerBackfillJob>(job => job.BackfillAllTenantsAsync(CancellationToken.None));
        return Accepted(new { jobId });
    }

    [HttpPost("entries/{entryId:guid}/reverse")]
    [HasPermission("ledger.manage")]
    public async Task<IActionResult> Reverse(Guid entryId, [FromBody] ReverseLedgerRequest request, CancellationToken ct)
    {
        var result = await ledger.ReverseAsync(entryId, request.Reason, ct);
        return result.IsSuccess ? NoContent() : result.ErrorCode switch
        {
            "LEDGER_ENTRY_NOT_FOUND" => NotFound(new { code = result.ErrorCode, message = result.ErrorMessage }),
            "ALREADY_REVERSED" => Conflict(new { code = result.ErrorCode, message = result.ErrorMessage }),
            _ => BadRequest(new { code = result.ErrorCode, message = result.ErrorMessage })
        };
    }

    public sealed record ReverseLedgerRequest(string Reason);
}
