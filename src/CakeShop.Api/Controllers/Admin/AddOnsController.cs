using CakeShop.Api.Authorization;
using CakeShop.Application.Catalog;
using CakeShop.Infrastructure.Catalog;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin/add-ons")]
[HasPermission("catalog.view")]
public sealed class AddOnsController(AddOnService service) : ControllerBase
{
    [HttpGet]
    public Task<CakeShop.Application.Common.PagedResult<AddOnResponse>> List([FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] string? search = null, CancellationToken ct = default) => service.ListAsync(page, pageSize, search, ct);
    [HttpPost]
    [HasPermission("catalog.manage")]
    public async Task<IActionResult> Create(AddOnRequest request, CancellationToken ct)
    { var result = await service.SaveAsync(null, request, ct); return result.IsSuccess ? Created($"/api/v1/admin/add-ons/{result.Value!.Id}", result.Value) : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage }); }
    [HttpPut("{id:guid}")]
    [HasPermission("catalog.manage")]
    public async Task<IActionResult> Update(Guid id, AddOnRequest request, CancellationToken ct)
    { var result = await service.SaveAsync(id, request, ct); return result.IsSuccess ? Ok(result.Value) : result.ErrorCode == "NOT_FOUND" ? NotFound() : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage }); }
    [HttpDelete("{id:guid}")]
    [HasPermission("catalog.manage")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) => await service.DeleteAsync(id, ct) ? NoContent() : NotFound();
}

[ApiController]
[Route("api/v1/admin/products/{productId:guid}/add-ons")]
[HasPermission("catalog.view")]
public sealed class ProductAddOnsController(AddOnService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(Guid productId, CancellationToken ct)
    { var result = await service.ListForProductAsync(productId, ct); return result is null ? NotFound() : Ok(result); }
    [HttpPut]
    [HasPermission("catalog.manage")]
    public async Task<IActionResult> Save(Guid productId, ProductAddOnRequest request, CancellationToken ct)
    { var result = await service.SaveProductMappingAsync(productId, request, ct); return result.IsSuccess ? Ok(result.Value) : NotFound(new { code = result.ErrorCode, message = result.ErrorMessage }); }
    [HttpDelete("{addOnId:guid}")]
    [HasPermission("catalog.manage")]
    public async Task<IActionResult> Delete(Guid productId, Guid addOnId, CancellationToken ct) => await service.RemoveProductMappingAsync(productId, addOnId, ct) ? NoContent() : NotFound();
}
