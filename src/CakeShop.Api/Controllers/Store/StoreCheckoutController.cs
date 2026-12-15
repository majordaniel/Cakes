using System.Security.Claims;
using CakeShop.Application.Storefront;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Storefront;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CakeShop.Api.Controllers.Store;

[ApiController]
[AllowAnonymous]
[Route("api/v1/store/checkout")]
public sealed class StoreCheckoutController(OrderService orders) : ControllerBase
{
    [HttpPost]
    [EnableRateLimiting("checkout")]
    public async Task<IActionResult> Checkout([FromBody] CheckoutRequest request, CancellationToken ct)
    {
        if (!TryCustomer(out var customerId, out var error)) return Unauthorized(new { code = "LOGIN_REQUIRED", message = error });
        var key = Request.Headers["Idempotency-Key"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(key)) return BadRequest(new { code = "IDEMPOTENCY_KEY_REQUIRED", message = "Idempotency-Key header is required." });
        var result = await orders.CheckoutAsync(customerId, Request.Headers["X-Cart-Token"].FirstOrDefault(), key, request, ct);
        if (result.IsSuccess) return StatusCode(StatusCodes.Status201Created, result.Value);
        var payload = new { code = result.ErrorCode, message = result.ErrorMessage };
        return result.ErrorCode switch
        {
            "LOGIN_REQUIRED" => Unauthorized(new { code = "LOGIN_REQUIRED", message = result.ErrorMessage }),
            "CART_NOT_FOUND" or "PRODUCT_NOT_FOUND" => NotFound(payload),
            "IDEMPOTENCY_CONFLICT" or "CAPACITY_UNAVAILABLE" or "BRANCH_UNAVAILABLE" or "TIME_SLOT_UNAVAILABLE" or "DELIVERY_ZONE_UNAVAILABLE" => Conflict(payload),
            _ => BadRequest(payload)
        };
    }

    private bool TryCustomer(out Guid? customerId, out string? error)
    {
        customerId = null; error = null;
        if (User.Identity?.IsAuthenticated != true) return true;
        if (!string.Equals(User.FindFirstValue("user_type"), "customer", StringComparison.OrdinalIgnoreCase) ||
            !Guid.TryParse(User.FindFirstValue("customer_id"), out var parsed) || !Guid.TryParse(User.FindFirstValue("tenant_id"), out _))
        { error = "Only a valid customer session can place a signed-in order."; return false; }
        customerId = parsed; return true;
    }
}
