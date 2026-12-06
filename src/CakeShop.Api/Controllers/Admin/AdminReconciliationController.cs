using CakeShop.Api.Authorization;
using CakeShop.Infrastructure.Finance;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin/reconciliation")]
public sealed class AdminReconciliationController(FinanceReportingService finance) : ControllerBase
{
    [HttpPost("imports")]
    [HasPermission("reconciliation.manage")]
    [RequestSizeLimit(20_000_000)]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> Import(IFormFile file, [FromForm] string kind, CancellationToken ct)
    {
        if (file.Length == 0) return BadRequest(new { code = "EMPTY_FILE", message = "Select a CSV file." });
        await using var stream = file.OpenReadStream();
        var result = await finance.ImportAsync(kind, file.FileName, stream, ct);
        return result.Success ? Ok(new { result.ImportId, result.Count }) : BadRequest(new { code = "INVALID_STATEMENT", message = result.Error });
    }

    [HttpGet]
    [HasAnyPermission("reconciliation.view", "finance.view")]
    public Task<CakeShop.Application.Finance.ReconciliationPage> List([FromQuery] string? kind, [FromQuery] string? status,
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default) =>
        finance.ListReconciliationAsync(kind, status, from, to, page, pageSize, ct);

    [HttpGet("{lineId:guid}/suggestions")]
    [HasAnyPermission("reconciliation.view", "finance.view")]
    public async Task<IActionResult> Suggestions(Guid lineId, CancellationToken ct) =>
        await finance.SuggestAsync(lineId, ct) is { } rows ? Ok(rows) : NotFound();

    [HttpPost("{lineId:guid}/match")]
    [HasPermission("reconciliation.manage")]
    public async Task<IActionResult> Match(Guid lineId, [FromBody] MatchRequest request, CancellationToken ct)
    {
        var result = await finance.MatchAsync(lineId, request.TargetId, ct);
        return result.Success ? NoContent() : result.Error == "NOT_FOUND" ? NotFound() : Conflict(new { code = result.Error });
    }

    [HttpDelete("{lineId:guid}/match")]
    [HasPermission("reconciliation.manage")]
    public async Task<IActionResult> Unmatch(Guid lineId, CancellationToken ct) => await finance.UnmatchAsync(lineId, ct) ? NoContent() : NotFound();

    [HttpGet("export")]
    [HasAnyPermission("reconciliation.view", "finance.view")]
    public async Task<IActionResult> Export([FromQuery] string? kind, [FromQuery] string? status, [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to, [FromQuery] string format = "csv", CancellationToken ct = default)
    {
        var excel = format.Equals("xlsx", StringComparison.OrdinalIgnoreCase);
        if (!excel && !format.Equals("csv", StringComparison.OrdinalIgnoreCase)) return BadRequest(new { code = "INVALID_FORMAT" });
        var bytes = await finance.ExportReconciliationAsync(kind, status, from, to, excel, ct);
        return File(bytes, excel ? "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" : "text/csv",
            $"reconciliation-{DateTime.UtcNow:yyyyMMdd}.{(excel ? "xlsx" : "csv")}");
    }

    public sealed record MatchRequest(Guid TargetId);
}
