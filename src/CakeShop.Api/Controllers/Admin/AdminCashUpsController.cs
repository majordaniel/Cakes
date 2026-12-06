using CakeShop.Api.Authorization;
using CakeShop.Application.Finance;
using CakeShop.Infrastructure.Finance;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin/cash-ups")]
[HasAnyPermission("cash-ups.view", "finance.view", "finance.view-branch")]
public sealed class AdminCashUpsController(CashUpService cashUps) : ControllerBase
{
    [HttpGet]
    public Task<CakeShop.Application.Common.PagedResult<CashUpResponse>> List([FromQuery] Guid? branchId,
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] string? status,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default) =>
        cashUps.ListAsync(branchId, from, to, status, page, pageSize, ct);

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var item = await cashUps.GetAsync(id, ct);
        return item is null ? NotFound() : Ok(item);
    }

    [HttpGet("variance-threshold")]
    [HasPermission("cash-ups.approve")]
    public Task<CashUpVarianceThresholdResponse> VarianceThreshold(CancellationToken ct) => cashUps.GetThresholdAsync(ct);

    [HttpPut("variance-threshold")]
    [HasPermission("cash-ups.approve")]
    public Task<CashUpVarianceThresholdResponse> SetVarianceThreshold(CashUpVarianceThresholdRequest request, CancellationToken ct) =>
        cashUps.SetThresholdAsync(request.Amount, ct);

    [HttpPost]
    [HasPermission("cash-ups.close")]
    public async Task<IActionResult> Close(CashUpRequest request, CancellationToken ct)
    {
        var result = await cashUps.CloseAsync(request, ct);
        return result.IsSuccess ? CreatedAtAction(nameof(Get), new { id = result.Value!.Id }, result.Value) :
            result.ErrorCode == "NOT_FOUND" ? NotFound() : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage });
    }

    [HttpPost("{id:guid}/approve")]
    [HasPermission("cash-ups.approve")]
    public async Task<IActionResult> Approve(Guid id, CashUpDecisionRequest request, CancellationToken ct)
    {
        var result = await cashUps.ApproveAsync(id, request.Note, ct);
        return result.IsSuccess ? Ok(result.Value) : result.ErrorCode == "NOT_FOUND" ? NotFound() : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage });
    }
}
