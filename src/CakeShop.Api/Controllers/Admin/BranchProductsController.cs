using CakeShop.Api.Authorization;
using CakeShop.Application.Catalog;
using CakeShop.Infrastructure.Catalog;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin/branches/{branchId:guid}/products")]
[HasPermission("catalog.view")]
public sealed class BranchProductsController(BranchProductService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(Guid branchId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    { var result = await service.ListAsync(branchId, page, pageSize, ct); return result is null ? Forbid() : Ok(result); }
    [HttpPut("{productId:guid}")]
    [HasPermission("catalog.manage-branch")]
    public async Task<IActionResult> Upsert(Guid branchId, Guid productId, BranchProductRequest request, CancellationToken ct)
    { var result = await service.UpsertAsync(branchId, productId, request, ct); return result.IsSuccess ? Ok(result.Value) : result.ErrorCode == "NOT_FOUND" ? NotFound() : Forbid(); }
    [HttpDelete("{productId:guid}")]
    [HasPermission("catalog.manage-branch")]
    public async Task<IActionResult> Delete(Guid branchId, Guid productId, CancellationToken ct) => await service.DeleteAsync(branchId, productId, ct) ? NoContent() : NotFound();
}

[ApiController]
[Route("api/v1/admin/products/{productId:guid}/pricing-preview")]
[HasPermission("catalog.view")]
public sealed class PricingPreviewController(PricingService service) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Preview(Guid productId, PricingPreviewRequest request, CancellationToken ct)
    { var result = await service.CalculateAsync(productId, request, ct); return result.IsSuccess ? Ok(result.Value) : result.ErrorCode is "PRODUCT_NOT_FOUND" or "BRANCH_NOT_FOUND" ? NotFound(new { code = result.ErrorCode, message = result.ErrorMessage }) : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage }); }
}
