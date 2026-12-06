using CakeShop.Api.Authorization;
using CakeShop.Application.Catalog;
using CakeShop.Infrastructure.Catalog;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin/products/{productId:guid}/option-groups")]
[HasPermission("catalog.view")]
public sealed class ProductOptionsController(ProductOptionService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Groups(Guid productId, CancellationToken ct)
    { var result = await service.GetGroupsAsync(productId, ct); return result is null ? NotFound() : Ok(result); }
    [HttpPost]
    [HasPermission("catalog.manage")]
    public async Task<IActionResult> CreateGroup(Guid productId, OptionGroupRequest request, CancellationToken ct)
    { var result = await service.CreateGroupAsync(productId, request, ct); return result.IsSuccess ? Ok(result.Value) : result.ErrorCode == "PRODUCT_NOT_FOUND" ? NotFound() : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage }); }
    [HttpPut("{groupId:guid}")]
    [HasPermission("catalog.manage")]
    public async Task<IActionResult> UpdateGroup(Guid productId, Guid groupId, OptionGroupRequest request, CancellationToken ct)
    { var result = await service.UpdateGroupAsync(productId, groupId, request, ct); return result.IsSuccess ? Ok(result.Value) : result.ErrorCode == "OPTION_GROUP_NOT_FOUND" ? NotFound() : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage }); }
    [HttpDelete("{groupId:guid}")]
    [HasPermission("catalog.manage")]
    public async Task<IActionResult> DeleteGroup(Guid productId, Guid groupId, CancellationToken ct) => await service.DeleteGroupAsync(productId, groupId, ct) ? NoContent() : NotFound();
    [HttpPut("reorder")]
    [HasPermission("catalog.manage")]
    public async Task<IActionResult> ReorderGroups(Guid productId, ReorderOptionGroupsRequest request, CancellationToken ct)
    { var result = await service.ReorderGroupsAsync(productId, request.Ids, ct); return result.IsSuccess ? NoContent() : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage }); }
    [HttpGet("{groupId:guid}/values")]
    public async Task<IActionResult> Values(Guid productId, Guid groupId, CancellationToken ct)
    { var result = await service.GetValuesAsync(productId, groupId, ct); return result is null ? NotFound() : Ok(result); }
    [HttpPost("{groupId:guid}/values")]
    [HasPermission("catalog.manage")]
    public async Task<IActionResult> CreateValue(Guid productId, Guid groupId, OptionValueRequest request, CancellationToken ct)
    { var result = await service.CreateValueAsync(productId, groupId, request, ct); return result.IsSuccess ? Ok(result.Value) : result.ErrorCode == "OPTION_GROUP_NOT_FOUND" ? NotFound() : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage }); }
    [HttpPut("{groupId:guid}/values/{valueId:guid}")]
    [HasPermission("catalog.manage")]
    public async Task<IActionResult> UpdateValue(Guid productId, Guid groupId, Guid valueId, OptionValueRequest request, CancellationToken ct)
    { var result = await service.UpdateValueAsync(productId, groupId, valueId, request, ct); return result.IsSuccess ? Ok(result.Value) : result.ErrorCode == "OPTION_VALUE_NOT_FOUND" ? NotFound() : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage }); }
    [HttpDelete("{groupId:guid}/values/{valueId:guid}")]
    [HasPermission("catalog.manage")]
    public async Task<IActionResult> DeleteValue(Guid productId, Guid groupId, Guid valueId, CancellationToken ct) => await service.DeleteValueAsync(productId, groupId, valueId, ct) ? NoContent() : NotFound();
    [HttpPut("{groupId:guid}/values/reorder")]
    [HasPermission("catalog.manage")]
    public async Task<IActionResult> ReorderValues(Guid productId, Guid groupId, ReorderOptionValuesRequest request, CancellationToken ct)
    { var result = await service.ReorderValuesAsync(productId, groupId, request.Ids, ct); return result.IsSuccess ? NoContent() : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage }); }
}
