using CakeShop.Api.Authorization;
using CakeShop.Application.Catalog;
using CakeShop.Application.Common;
using CakeShop.Infrastructure.Catalog;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin/categories")]
[HasPermission("catalog.view")]
public sealed class CategoriesController(CategoryService service) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<CategoryResponse>> List([FromQuery] CategoryListQuery query, CancellationToken ct) => service.GetCategoriesAsync(query, ct);

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var category = await service.GetCategoryAsync(id, ct);
        return category is null ? NotFound() : Ok(category);
    }

    [HttpPost]
    [HasPermission("catalog.manage")]
    public async Task<IActionResult> Create(CategoryRequest request, CancellationToken ct)
    {
        var result = await service.CreateCategoryAsync(request, ct);
        return result.IsSuccess ? CreatedAtAction(nameof(Get), new { id = result.Value!.Id }, result.Value) : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage });
    }

    [HttpPut("{id:guid}")]
    [HasPermission("catalog.manage")]
    public async Task<IActionResult> Update(Guid id, CategoryRequest request, CancellationToken ct)
    {
        var result = await service.UpdateCategoryAsync(id, request, ct);
        return result.IsSuccess ? Ok(result.Value) : result.ErrorCode == "NOT_FOUND" ? NotFound() : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage });
    }

    [HttpPut("reorder")]
    [HasPermission("catalog.manage")]
    public async Task<IActionResult> Reorder(ReorderCategoriesRequest request, CancellationToken ct)
    {
        var result = await service.ReorderAsync(request, ct);
        return result.IsSuccess ? NoContent() : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage });
    }

    [HttpPut("{id:guid}/active")]
    [HasPermission("catalog.manage")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] bool isActive, CancellationToken ct)
    {
        var result = await service.SetActiveAsync(id, isActive, ct);
        return result.IsSuccess ? NoContent() : NotFound(new { code = result.ErrorCode, message = result.ErrorMessage });
    }

    [HttpDelete("{id:guid}")]
    [HasPermission("catalog.manage")]
    public async Task<IActionResult> Delete(Guid id, [FromQuery] Guid? reassignProductsToCategoryId, CancellationToken ct)
    {
        var result = await service.DeleteCategoryAsync(id, reassignProductsToCategoryId, ct);
        return result.IsSuccess ? NoContent() : result.ErrorCode == "NOT_FOUND" ? NotFound(new { code = result.ErrorCode, message = result.ErrorMessage }) : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage });
    }

    [HttpPost("{id:guid}/image")]
    [HasPermission("catalog.manage")]
    [RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<IActionResult> UploadImage(Guid id, IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0 || file.Length > 10 * 1024 * 1024) return BadRequest(new { code = "INVALID_IMAGE_SIZE", message = "Image files must be between 1 byte and 10 MB." });
        await using var content = file.OpenReadStream();
        try
        {
            var result = await service.UploadImageAsync(id, content, file.FileName, ct);
            return result.IsSuccess ? Ok(result.Value) : NotFound(new { code = result.ErrorCode, message = result.ErrorMessage });
        }
        catch (InvalidDataException exception)
        {
            return BadRequest(new { code = "INVALID_IMAGE", message = exception.Message });
        }
    }

    [HttpPost("{id:guid}/products")]
    [HasPermission("catalog.manage")]
    public async Task<IActionResult> MapProducts(Guid id, BulkCategoryMappingRequest request, CancellationToken ct)
    {
        var result = await service.MapProductsAsync(id, request.ProductIds, true, ct);
        return result.IsSuccess ? Ok(new { mapped = result.Value }) : result.ErrorCode is "NOT_FOUND" or "PRODUCT_NOT_FOUND" ? NotFound(new { code = result.ErrorCode, message = result.ErrorMessage }) : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage });
    }

    [HttpDelete("{id:guid}/products")]
    [HasPermission("catalog.manage")]
    public async Task<IActionResult> UnmapProducts(Guid id, BulkCategoryMappingRequest request, CancellationToken ct)
    {
        var result = await service.MapProductsAsync(id, request.ProductIds, false, ct);
        return result.IsSuccess ? Ok(new { unmapped = result.Value }) : result.ErrorCode is "NOT_FOUND" or "PRODUCT_NOT_FOUND" ? NotFound(new { code = result.ErrorCode, message = result.ErrorMessage }) : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage });
    }
}
