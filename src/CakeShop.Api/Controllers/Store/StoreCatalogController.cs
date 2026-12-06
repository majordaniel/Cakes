using CakeShop.Application.Storefront;
using CakeShop.Infrastructure.Storefront;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;

namespace CakeShop.Api.Controllers.Store;

[ApiController]
[Route("api/v1/store/categories")]
public sealed class StoreCategoriesController(StorefrontCatalogService service) : ControllerBase
{
    [HttpGet]
    [OutputCache(PolicyName = "StoreCatalog")]
    public async Task<IActionResult> Get(CancellationToken ct) => Ok(await service.GetCategoriesAsync(ct));
}

[ApiController]
[Route("api/v1/store/products")]
public sealed class StoreProductsController(StorefrontCatalogService service) : ControllerBase
{
    [HttpGet]
    [OutputCache(PolicyName = "StoreCatalog")]
    public async Task<IActionResult> Get([FromQuery] StoreProductQuery query, CancellationToken ct)
    {
        if (!StoreQueryValidation.IsGuidList(query.Categories))
            return BadRequest(new { code = "INVALID_CATEGORY_FILTER", message = "categories must be a comma-separated list of category ids." });
        if (query.MinPrice < 0 || query.MaxPrice < 0 ||
            (query.MinPrice.HasValue && query.MaxPrice.HasValue && query.MinPrice > query.MaxPrice))
            return BadRequest(new { code = "INVALID_PRICE_RANGE", message = "Price filters must be non-negative and minPrice cannot exceed maxPrice." });
        return Ok(await service.GetProductsAsync(query, ct));
    }

    [HttpGet("{slug}")]
    [OutputCache(PolicyName = "StoreCatalog")]
    public async Task<IActionResult> GetBySlug(string slug, CancellationToken ct)
    {
        var product = await service.GetProductAsync(slug, ct);
        return product is null ? NotFound(new { code = "PRODUCT_NOT_FOUND" }) : Ok(product);
    }

    [HttpPost("{slug}/price-quote")]
    public async Task<IActionResult> Quote(string slug, [FromBody] StorePriceQuoteRequest request, CancellationToken ct)
    {
        var result = await service.QuoteAsync(slug, request, ct);
        return result.IsSuccess ? Ok(result.Value) : result.ErrorCode switch
        {
            "PRODUCT_NOT_FOUND" => NotFound(new { code = result.ErrorCode, message = result.ErrorMessage }),
            "PRODUCT_UNAVAILABLE_AT_BRANCH" or "OPTION_UNAVAILABLE_AT_BRANCH" => Conflict(new { code = result.ErrorCode, message = result.ErrorMessage }),
            _ => BadRequest(new { code = result.ErrorCode, message = result.ErrorMessage })
        };
    }
}

[ApiController]
[Route("api/v1/store/branches")]
public sealed class StoreBranchesController(StorefrontBranchService service) : ControllerBase
{
    [HttpGet("options")]
    public async Task<IActionResult> Options([FromQuery] StoreBranchOptionsQuery query, CancellationToken ct)
    {
        if (!StoreQueryValidation.IsGuidList(query.ProductIds))
            return BadRequest(new { code = "INVALID_PRODUCT_FILTER", message = "productIds must be a comma-separated list of product ids." });
        if (!string.Equals(query.FulfilmentType, "pickup", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(query.FulfilmentType, "delivery", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { code = "INVALID_FULFILMENT_TYPE", message = "Fulfilment type must be pickup or delivery." });
        return Ok(await service.GetOptionsAsync(query, ct));
    }
}

internal static class StoreQueryValidation
{
    public static bool IsGuidList(string? values) => string.IsNullOrWhiteSpace(values) ||
        values.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).All(value => Guid.TryParse(value, out _));
}

[ApiController]
[Route("api/v1/store/delivery")]
public sealed class StoreDeliveryController(StorefrontDeliveryService service) : ControllerBase
{
    [HttpPost("quote")]
    public async Task<IActionResult> Quote([FromBody] StoreDeliveryQuoteRequest request, CancellationToken ct)
    {
        var result = await service.QuoteAsync(request, ct);
        return result.IsSuccess ? Ok(result.Value) : NotFound(new { code = result.ErrorCode, message = result.ErrorMessage });
    }
}
