using CakeShop.Api.Authorization;
using CakeShop.Application.Reports;
using CakeShop.Infrastructure.Reports;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin/reports")]
[HasAnyPermission("reports.view", "reports.view-branch", "reports.view-limited", "reports.view-production", "reports.view-delivery", "reports.view-stock", "reports.view-marketing", "finance.reports")]
public sealed class AdminReportsController(ReportService reports, SavedReportService savedReports) : ControllerBase
{
    [HttpGet("{type}")]
    public async Task<IActionResult> Get(string type, [FromQuery] DateOnly from, [FromQuery] DateOnly to,
        [FromQuery] Guid? branchId, [FromQuery] int page = 1, [FromQuery] int pageSize = 50,
        [FromQuery] string? groupBy = null, [FromQuery] string? metric = null, CancellationToken ct = default)
    {
        if (from > to) return BadRequest(new { code = "INVALID_RANGE" });
        if (page < 1 || pageSize is < 1 or > 200) return BadRequest(new { code = "INVALID_PAGE" });
        var result = await reports.GetAsync(type, new(from, to, branchId, page, pageSize, groupBy, metric), ct);
        if (result is null) return Forbid();
        return Ok(result);
    }

    [HttpGet("{type}/export")]
    public async Task<IActionResult> Export(string type, [FromQuery] DateOnly from, [FromQuery] DateOnly to,
        [FromQuery] Guid? branchId, [FromQuery] string format = "csv", [FromQuery] string? groupBy = null,
        [FromQuery] string? metric = null, CancellationToken ct = default)
    {
        if (from > to) return BadRequest(new { code = "INVALID_RANGE" });
        if (format is not ("csv" or "xlsx" or "pdf")) return BadRequest(new { code = "INVALID_FORMAT" });
        var first = await reports.GetAsync(type, new(from, to, branchId, 1, 200, groupBy, metric), ct);
        if (first is null) return Forbid();
        var all = first.Items.ToList();
        for (var p = 2; all.Count < first.TotalCount; p++)
        {
            var next = await reports.GetAsync(type, new(from, to, branchId, p, 200, groupBy, metric), ct);
            if (next is null) return Forbid();
            all.AddRange(next.Items);
        }
        var bytes = ReportExport.Build(first with { Items = all, Page = 1, PageSize = all.Count }, format);
        var content = format switch { "xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "pdf" => "application/pdf", _ => "text/csv; charset=utf-8" };
        return File(bytes, content, $"{type}-{from:yyyyMMdd}-{to:yyyyMMdd}.{format}");
    }

    [HttpGet("saved")]
    public async Task<IActionResult> ListSaved(CancellationToken ct) => Ok(await savedReports.ListAsync(ct));

    [HttpPost("saved")]
    public async Task<IActionResult> Schedule([FromBody] SavedReportRequest request, CancellationToken ct)
    {
        var (report, error) = await savedReports.ScheduleAsync(request, ct);
        if (error == "FORBIDDEN") return Forbid();
        if (error == "BRANCH_NOT_FOUND") return NotFound();
        if (error is not null) return BadRequest(new { code = error });
        return CreatedAtAction(nameof(ListSaved), new { id = report!.Id }, report);
    }

    [HttpDelete("saved/{id:guid}")]
    public async Task<IActionResult> CancelSaved(Guid id, CancellationToken ct)
    {
        var result = await savedReports.CancelAsync(id, ct);
        return result.Success ? NoContent() : NotFound();
    }
}
