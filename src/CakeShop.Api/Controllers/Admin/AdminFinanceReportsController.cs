using CakeShop.Api.Authorization;
using CakeShop.Infrastructure.Finance;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin/reports/finance")]
public sealed class AdminFinanceReportsController(FinanceReportingService finance) : ControllerBase
{
    [HttpGet("tax")]
    [HasAnyPermission("finance.reports", "finance.view", "finance.view-branch")]
    public async Task<IActionResult> Tax([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? branchId, CancellationToken ct)
    {
        if (from > to) return BadRequest(new { code = "INVALID_RANGE" });
        return Ok(await finance.TaxSummaryAsync(from, to, branchId, ct));
    }

    [HttpGet("tax/export")]
    [HasAnyPermission("finance.reports", "finance.view", "finance.view-branch")]
    public async Task<IActionResult> TaxExport([FromQuery] DateOnly from, [FromQuery] DateOnly to,
        [FromQuery] Guid? branchId, [FromQuery] string format = "csv", CancellationToken ct = default)
    {
        if (from > to) return BadRequest(new { code = "INVALID_RANGE" });
        var excel = format.Equals("xlsx", StringComparison.OrdinalIgnoreCase);
        if (!excel && !format.Equals("csv", StringComparison.OrdinalIgnoreCase)) return BadRequest(new { code = "INVALID_FORMAT" });
        var bytes = await finance.ExportTaxAsync(from, to, branchId, excel, ct);
        return File(bytes, excel ? "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" : "text/csv",
            $"tax-summary-{from:yyyyMMdd}-{to:yyyyMMdd}.{(excel ? "xlsx" : "csv")}");
    }

    [HttpGet("outstanding")]
    [HasAnyPermission("finance.reports", "finance.view", "finance.view-branch")]
    public Task<CakeShop.Application.Finance.OutstandingSummaryResponse> Outstanding([FromQuery] DateOnly? asOf,
        [FromQuery] Guid? branchId, CancellationToken ct) => finance.OutstandingAsync(asOf, branchId, ct);
}
