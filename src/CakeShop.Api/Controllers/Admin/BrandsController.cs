using CakeShop.Api.Authorization;
using CakeShop.Application.BusinessSetup;
using CakeShop.Application.Common;
using CakeShop.Infrastructure.BusinessSetup;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin/brands")]
[HasPermission("branches.view")]
public sealed class BrandsController(BrandService service) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<BrandResponse>> List([FromQuery] PageQuery page, CancellationToken ct) => service.GetBrandsAsync(page, ct);
    [HttpPost]
    [HasPermission("branches.manage")]
    public async Task<IActionResult> Create(BrandRequest request, CancellationToken ct)
    { var result = await service.CreateBrandAsync(request, ct); return result.IsSuccess ? Created($"/api/v1/admin/brands/{result.Value!.Id}", result.Value) : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage }); }
    [HttpPut("{id:guid}")]
    [HasPermission("branches.manage")]
    public async Task<IActionResult> Update(Guid id, BrandRequest request, CancellationToken ct)
    { var result = await service.UpdateBrandAsync(id, request, ct); return result.IsSuccess ? Ok(result.Value) : result.ErrorCode == "NOT_FOUND" ? NotFound() : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage }); }
    [HttpDelete("{id:guid}")]
    [HasPermission("branches.manage")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) => await service.DeleteBrandAsync(id, ct) ? NoContent() : Conflict(new { code = "BRAND_HAS_CHILDREN_OR_NOT_FOUND" });
}
