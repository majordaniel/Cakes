using CakeShop.Api.Authorization;
using CakeShop.Application.Abstractions;
using CakeShop.Infrastructure.Finance;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin/finance-periods")]
public sealed class AdminFinancePeriodsController(FinanceReportingService finance, ICurrentUser currentUser) : ControllerBase
{
    [HttpGet]
    [HasAnyPermission("finance.period.close", "finance.period.reopen", "finance.view")]
    public Task<IReadOnlyList<CakeShop.Application.Finance.FinancePeriodResponse>> List(CancellationToken ct) => finance.ListPeriodsAsync(ct);

    [HttpPost("close")]
    [HasPermission("finance.period.close")]
    public async Task<IActionResult> Close([FromBody] CakeShop.Application.Finance.FinancePeriodRequest request, CancellationToken ct)
    {
        var result = await finance.ClosePeriodAsync(request.StartDate, request.EndDate, ct);
        if (result.Period is not null) return Ok(result.Period);
        return Conflict(new { code = result.Error, message = result.Error == "OVERLAP" ? "An existing locked period overlaps this range." : "The period date range is invalid." });
    }

    [HttpPost("{id:guid}/reopen")]
    [HasPermission("finance.period.reopen")]
    public async Task<IActionResult> Reopen(Guid id, [FromBody] CakeShop.Application.Finance.FinancePeriodReopenRequest request, CancellationToken ct)
    {
        if (!Guid.TryParse(currentUser.UserId, out _)) return Unauthorized();
        var period = await finance.ReopenPeriodAsync(id, request.Reason, ct);
        return period is null ? NotFound() : Ok(period);
    }
}
