using CakeShop.Api.Authorization;
using CakeShop.Application.Catalog;
using CakeShop.Application.Common;
using CakeShop.Infrastructure.Catalog;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin/products")]
[HasPermission("catalog.view")]
public sealed class ProductsController(ProductService service) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<ProductResponse>> List([FromQuery] CatalogPageQuery query, CancellationToken ct) => service.GetProductsAsync(query, ct);

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var product = await service.GetProductAsync(id, ct);
        return product is null ? NotFound() : Ok(product);
    }

    [HttpPost]
    [HasPermission("catalog.manage")]
    public async Task<IActionResult> Create(ProductRequest request, CancellationToken ct)
    {
        var result = await service.CreateProductAsync(request, ct);
        return result.IsSuccess ? CreatedAtAction(nameof(Get), new { id = result.Value!.Id }, result.Value) : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage });
    }

    [HttpPut("{id:guid}")]
    [HasPermission("catalog.manage")]
    public async Task<IActionResult> Update(Guid id, ProductRequest request, CancellationToken ct)
    {
        var result = await service.UpdateProductAsync(id, request, ct);
        return result.IsSuccess ? Ok(result.Value) : result.ErrorCode == "NOT_FOUND" ? NotFound() : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage });
    }

    [HttpPut("{id:guid}/categories")]
    [HasPermission("catalog.manage")]
    public async Task<IActionResult> UpdateCategories(Guid id, UpdateProductCategoriesRequest request, CancellationToken ct)
    {
        var result = await service.ReplaceCategoriesAsync(id, request.CategoryIds, ct);
        return result.IsSuccess ? NoContent() : result.ErrorCode is "NOT_FOUND" or "CATEGORY_NOT_FOUND" ? NotFound(new { code = result.ErrorCode, message = result.ErrorMessage }) : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage });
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
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var result = await service.DeleteProductAsync(id, ct);
        return result.IsSuccess ? NoContent() : NotFound(new { code = result.ErrorCode, message = result.ErrorMessage });
    }

    [HttpPost("{id:guid}/duplicate")]
    [HasPermission("catalog.manage")]
    public async Task<IActionResult> Duplicate(Guid id, CancellationToken ct)
    {
        var result = await service.DuplicateProductAsync(id, ct);
        return result.IsSuccess ? CreatedAtAction(nameof(Get), new { id = result.Value!.Id }, result.Value) : NotFound(new { code = result.ErrorCode, message = result.ErrorMessage });
    }

    [HttpPost("{id:guid}/images")]
    [HasPermission("catalog.manage")]
    [RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<IActionResult> UploadImage(Guid id, IFormFile file, [FromForm] string? altText,
        [FromForm] bool makePrimary, CancellationToken ct)
    {
        if (file is null || file.Length == 0 || file.Length > 10 * 1024 * 1024) return BadRequest(new { code = "INVALID_IMAGE_SIZE", message = "Image files must be between 1 byte and 10 MB." });
        await using var content = file.OpenReadStream();
        try
        {
            var result = await service.UploadImageAsync(id, content, file.FileName, altText, makePrimary, ct);
            return result.IsSuccess ? Ok(result.Value) : NotFound(new { code = result.ErrorCode, message = result.ErrorMessage });
        }
        catch (InvalidDataException exception)
        {
            return BadRequest(new { code = "INVALID_IMAGE", message = exception.Message });
        }
    }

    [HttpDelete("{id:guid}/images/{imageId:guid}")]
    [HasPermission("catalog.manage")]
    public async Task<IActionResult> DeleteImage(Guid id, Guid imageId, CancellationToken ct)
    {
        var result = await service.DeleteImageAsync(id, imageId, ct);
        return result.IsSuccess ? NoContent() : NotFound(new { code = result.ErrorCode, message = result.ErrorMessage });
    }
}
