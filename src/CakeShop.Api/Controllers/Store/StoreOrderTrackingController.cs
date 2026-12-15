using CakeShop.Application.Storefront;
using CakeShop.Infrastructure.Storefront;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CakeShop.Api.Controllers.Store;

[ApiController]
[AllowAnonymous]
[Route("api/v1/store/orders")]
public sealed class StoreOrderTrackingController(CustomerOrderService orders) : ControllerBase
{
    [HttpGet("track")]
    [EnableRateLimiting("tracking")]
    public async Task<IActionResult> Track([FromQuery] string orderNumber, [FromQuery] string contact, CancellationToken ct)
    {
        var result = await orders.TrackAsync(new(orderNumber, contact), ct);
        return result.IsSuccess ? Ok(result.Value) : NotFound(new { code = result.ErrorCode, message = result.ErrorMessage });
    }
}
