using CakeShop.Infrastructure.Promotions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Store;

[ApiController]
[AllowAnonymous]
[Route("api/v1/store/promotions")]
public sealed class StorePromotionsController(PromotionService service) : ControllerBase
{
    [HttpGet("banners")]
    public async Task<IActionResult> Banners([FromQuery] decimal subtotal, [FromQuery] Guid branchId,
        [FromQuery] string fulfilmentType = "pickup", CancellationToken ct = default)
    {
        if (subtotal < 0m || branchId == Guid.Empty || fulfilmentType is not ("pickup" or "delivery")) return BadRequest();
        var result = await service.AutoApplyBannersAsync(subtotal, branchId, fulfilmentType, ct);
        return Ok(result.Select(x => new { x.Code, x.Name, x.BannerText, x.Type, x.Value, x.MinimumOrder }));
    }
}
