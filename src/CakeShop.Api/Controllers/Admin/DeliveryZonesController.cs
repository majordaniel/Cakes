using CakeShop.Api.Authorization;
using CakeShop.Application.BusinessSetup;
using CakeShop.Application.Common;
using CakeShop.Infrastructure.BusinessSetup;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin/delivery-zones")]
[HasPermission("branches.view")]
public sealed class DeliveryZonesController(DeliveryZoneService service) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<DeliveryZoneResponse>> List([FromQuery] PageQuery page, CancellationToken ct) => service.GetZonesAsync(page, ct);
    [HttpPost]
    [HasPermission("branches.manage")]
    public async Task<IActionResult> Create(DeliveryZoneRequest request, CancellationToken ct)
    { var result = await service.CreateZoneAsync(request, ct); return result.IsSuccess ? Created($"/api/v1/admin/delivery-zones/{result.Value!.Id}", result.Value) : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage }); }
    [HttpPut("{id:guid}")]
    [HasPermission("branches.manage")]
    public async Task<IActionResult> Update(Guid id, DeliveryZoneRequest request, CancellationToken ct)
    { var result = await service.UpdateZoneAsync(id, request, ct); return result.IsSuccess ? Ok(result.Value) : result.ErrorCode == "NOT_FOUND" ? NotFound() : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage }); }
    [HttpDelete("{id:guid}")]
    [HasPermission("branches.manage")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) => await service.DeleteZoneAsync(id, ct) ? NoContent() : NotFound();

    [HttpGet("/api/v1/admin/branches/{branchId:guid}/delivery-zones")]
    public async Task<IActionResult> GetBranchZones(Guid branchId, [FromQuery] PageQuery page, CancellationToken ct)
    { var result = await service.GetBranchZonesAsync(branchId, page, ct); return result is null ? NotFound() : Ok(result); }
    [HttpPost("/api/v1/admin/branches/{branchId:guid}/delivery-zones")]
    [HasPermission("branches.manage")]
    public async Task<IActionResult> MapToBranch(Guid branchId, BranchDeliveryZoneRequest request, CancellationToken ct)
    { return await service.MapZoneToBranchAsync(branchId, request.DeliveryZoneId, ct) ? NoContent() : NotFound(); }
    [HttpDelete("/api/v1/admin/branches/{branchId:guid}/delivery-zones/{zoneId:guid}")]
    [HasPermission("branches.manage")]
    public async Task<IActionResult> UnmapFromBranch(Guid branchId, Guid zoneId, CancellationToken ct) =>
        await service.UnmapZoneFromBranchAsync(branchId, zoneId, ct) ? NoContent() : NotFound();
}
