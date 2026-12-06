using CakeShop.Api.Authorization;
using CakeShop.Application.BusinessSetup;
using CakeShop.Application.Common;
using CakeShop.Infrastructure.BusinessSetup;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin/branches")]
[HasPermission("branches.view")]
public sealed class BranchesController(BranchService branches) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<BranchResponse>> List([FromQuery] PageQuery page, CancellationToken ct) => branches.GetBranchesAsync(page, ct);
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) { var item = await branches.GetBranchAsync(id, ct); return item is null ? NotFound() : Ok(item); }
    [HttpPost]
    [HasPermission("branches.manage")]
    public async Task<IActionResult> Create(BranchRequest request, CancellationToken ct)
    {
        var result = await branches.CreateBranchAsync(request, ct);
        return result.IsSuccess ? CreatedAtAction(nameof(Get), new { id = result.Value!.Id }, result.Value) : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage });
    }
    [HttpPut("{id:guid}")]
    [HasPermission("branches.manage")]
    public async Task<IActionResult> Update(Guid id, BranchRequest request, CancellationToken ct)
    {
        var result = await branches.UpdateBranchAsync(id, request, ct);
        return result.IsSuccess ? Ok(result.Value) : result.ErrorCode == "NOT_FOUND" ? NotFound() : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage });
    }
    [HttpPut("{id:guid}/active")]
    [HasPermission("branches.manage")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] bool isActive, CancellationToken ct)
    {
        var result = await branches.SetActiveAsync(id, isActive, ct);
        return result.IsSuccess ? Ok(result.Value) : result.ErrorCode == "NOT_FOUND" ? NotFound() : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage });
    }
    [HttpDelete("{id:guid}")]
    [HasPermission("branches.manage")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) => await branches.DeleteBranchAsync(id, ct) ? NoContent() : NotFound();

    [HttpGet("{branchId:guid}/opening-hours")]
    public async Task<IActionResult> OpeningHours(Guid branchId, [FromQuery] PageQuery page, CancellationToken ct)
    { var result = await branches.GetOpeningHoursAsync(branchId, page, ct); return result is null ? NotFound() : Ok(result); }
    [HttpPut("{branchId:guid}/opening-hours")]
    [HasPermission("branches.manage")]
    public async Task<IActionResult> SaveOpeningHours(Guid branchId, OpeningHoursRequest request, CancellationToken ct)
    { var item = await branches.SaveOpeningHoursAsync(branchId, request, ct); return item is null ? NotFound() : Ok(item); }
    [HttpGet("{branchId:guid}/holidays")]
    public async Task<IActionResult> Holidays(Guid branchId, [FromQuery] PageQuery page, CancellationToken ct)
    { var result = await branches.GetHolidaysAsync(branchId, page, ct); return result is null ? NotFound() : Ok(result); }
    [HttpPost("{branchId:guid}/holidays")]
    [HasPermission("branches.manage")]
    public async Task<IActionResult> CreateHoliday(Guid branchId, BranchHolidayRequest request, CancellationToken ct)
    { var item = await branches.CreateHolidayAsync(branchId, request, ct); return item is null ? NotFound() : Created($"/api/v1/admin/branches/{branchId}/holidays/{item.Id}", item); }
    [HttpDelete("{branchId:guid}/holidays/{holidayId:guid}")]
    [HasPermission("branches.manage")]
    public async Task<IActionResult> DeleteHoliday(Guid branchId, Guid holidayId, CancellationToken ct) => await branches.DeleteHolidayAsync(branchId, holidayId, ct) ? NoContent() : NotFound();
}
