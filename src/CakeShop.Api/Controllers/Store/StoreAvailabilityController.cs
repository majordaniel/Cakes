using CakeShop.Application.Storefront;
using CakeShop.Infrastructure.Storefront;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Store;

[ApiController]
[Route("api/v1/store/availability")]
public sealed class StoreAvailabilityController(AvailabilityService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] StoreAvailabilityQuery query, CancellationToken ct)
    {
        if (query.BranchId == Guid.Empty || string.IsNullOrWhiteSpace(query.ProductIds) ||
            !StoreQueryValidation.IsGuidList(query.ProductIds) || !StoreQueryValidation.IsGuidList(query.OptionValueIds))
            return BadRequest(new { code = "INVALID_AVAILABILITY_QUERY", message = "branchId and productIds are required; productIds and optionValueIds must be comma-separated GUIDs." });
        var result = await service.GetAvailabilityAsync(query, ct);
        return result is null ? NotFound(new { code = "BRANCH_OR_PRODUCT_NOT_FOUND" }) : Ok(result);
    }
}
