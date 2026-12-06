using CakeShop.Api.Authorization;
using CakeShop.Application.BusinessSetup;
using CakeShop.Infrastructure.BusinessSetup;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin/branches/{branchId:guid}")]
[HasPermission("branches.view")]
public sealed class CapacityController(CapacityService service) : ControllerBase
{
    [HttpGet("capacity")]
    public async Task<IActionResult> ListCapacity(Guid branchId, [FromQuery] PageQuery page, CancellationToken ct)
    { var result = await service.GetCapacitiesAsync(branchId, page, ct); return result is null ? NotFound() : Ok(result); }
    [HttpPost("capacity")]
    [HasPermission("branches.manage")]
    public async Task<IActionResult> CreateCapacity(Guid branchId, BranchCapacityRequest request, CancellationToken ct)
    { var item = await service.SaveCapacityAsync(branchId, null, request, ct); return item is null ? Conflict(new { code = "CAPACITY_CONFLICT" }) : Ok(item); }
    [HttpPut("capacity/{id:guid}")]
    [HasPermission("branches.manage")]
    public async Task<IActionResult> UpdateCapacity(Guid branchId, Guid id, BranchCapacityRequest request, CancellationToken ct)
    { var item = await service.SaveCapacityAsync(branchId, id, request, ct); return item is null ? Conflict(new { code = "CAPACITY_CONFLICT_OR_NOT_FOUND" }) : Ok(item); }
    [HttpDelete("capacity/{id:guid}")]
    [HasPermission("branches.manage")]
    public async Task<IActionResult> DeleteCapacity(Guid branchId, Guid id, CancellationToken ct) => await service.DeleteCapacityAsync(branchId, id, ct) ? NoContent() : NotFound();

    [HttpGet("time-slots")]
    public async Task<IActionResult> ListTimeSlots(Guid branchId, [FromQuery] PageQuery page, CancellationToken ct)
    { var result = await service.GetTimeSlotsAsync(branchId, page, ct); return result is null ? NotFound() : Ok(result); }
    [HttpPost("time-slots")]
    [HasPermission("branches.manage")]
    public async Task<IActionResult> CreateTimeSlot(Guid branchId, TimeSlotRequest request, CancellationToken ct)
    { var item = await service.SaveTimeSlotAsync(branchId, null, request, ct); return item is null ? Conflict(new { code = "TIME_SLOT_CONFLICT" }) : Ok(item); }
    [HttpPut("time-slots/{id:guid}")]
    [HasPermission("branches.manage")]
    public async Task<IActionResult> UpdateTimeSlot(Guid branchId, Guid id, TimeSlotRequest request, CancellationToken ct)
    { var item = await service.SaveTimeSlotAsync(branchId, id, request, ct); return item is null ? Conflict(new { code = "TIME_SLOT_CONFLICT_OR_NOT_FOUND" }) : Ok(item); }
    [HttpDelete("time-slots/{id:guid}")]
    [HasPermission("branches.manage")]
    public async Task<IActionResult> DeleteTimeSlot(Guid branchId, Guid id, CancellationToken ct) => await service.DeleteTimeSlotAsync(branchId, id, ct) ? NoContent() : NotFound();
}
