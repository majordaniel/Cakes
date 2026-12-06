using System.Security.Claims;
using CakeShop.Application.Storefront;
using CakeShop.Application.Promotions;
using CakeShop.Infrastructure.Storefront;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Store;

[ApiController]
[AllowAnonymous]
[Route("api/v1/store/cart")]
public sealed class StoreCartController(CartService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        if (!TryGetIdentity(out var customerId, out var error)) return Unauthorized(new { code = "CUSTOMER_AUTH_REQUIRED", message = error });
        return ToAction(await service.GetAsync(customerId, VisitorToken(), ct));
    }

    [HttpPost]
    public async Task<IActionResult> AddItem([FromBody] CartItemRequest request, CancellationToken ct)
    {
        if (!TryGetIdentity(out var customerId, out var error)) return Unauthorized(new { code = "CUSTOMER_AUTH_REQUIRED", message = error });
        return ToAction(await service.AddItemAsync(customerId, VisitorToken(), request, ct));
    }

    [HttpPut]
    public async Task<IActionResult> UpdateContext([FromBody] CartContextRequest request, CancellationToken ct)
    {
        if (!TryGetIdentity(out var customerId, out var error)) return Unauthorized(new { code = "CUSTOMER_AUTH_REQUIRED", message = error });
        return ToAction(await service.UpdateContextAsync(customerId, VisitorToken(), request, ct));
    }

    [HttpPut("items/{itemId:guid}")]
    public async Task<IActionResult> UpdateItem(Guid itemId, [FromBody] CartItemUpdateRequest request, CancellationToken ct)
    {
        if (!TryGetIdentity(out var customerId, out var error)) return Unauthorized(new { code = "CUSTOMER_AUTH_REQUIRED", message = error });
        return ToAction(await service.UpdateItemAsync(customerId, VisitorToken(), itemId, request, ct));
    }

    [HttpDelete("items/{itemId:guid}")]
    public async Task<IActionResult> RemoveItem(Guid itemId, CancellationToken ct)
    {
        if (!TryGetIdentity(out var customerId, out var error)) return Unauthorized(new { code = "CUSTOMER_AUTH_REQUIRED", message = error });
        return ToAction(await service.RemoveItemAsync(customerId, VisitorToken(), itemId, ct));
    }

    [HttpDelete]
    public async Task<IActionResult> Clear(CancellationToken ct)
    {
        if (!TryGetIdentity(out var customerId, out var error)) return Unauthorized(new { code = "CUSTOMER_AUTH_REQUIRED", message = error });
        return ToAction(await service.ClearAsync(customerId, VisitorToken(), ct));
    }

    [HttpPost("coupon")]
    public async Task<IActionResult> ApplyCoupon([FromBody] ApplyCouponRequest request, CancellationToken ct)
    {
        if (!TryGetIdentity(out var customerId, out var error)) return Unauthorized(new { code = "CUSTOMER_AUTH_REQUIRED", message = error });
        return ToAction(await service.ApplyCouponAsync(customerId, VisitorToken(), request.Code, ct));
    }

    [HttpDelete("coupon")]
    public async Task<IActionResult> RemoveCoupon(CancellationToken ct)
    {
        if (!TryGetIdentity(out var customerId, out var error)) return Unauthorized(new { code = "CUSTOMER_AUTH_REQUIRED", message = error });
        return ToAction(await service.RemoveCouponAsync(customerId, VisitorToken(), ct));
    }

    [HttpPost("merge")]
    public async Task<IActionResult> Merge([FromBody] CartMergeRequest? request, CancellationToken ct)
    {
        if (!TryGetIdentity(out var customerId, out var error) || !customerId.HasValue)
            return Unauthorized(new { code = "CUSTOMER_AUTH_REQUIRED", message = error ?? "Sign in before merging carts." });
        return ToAction(await service.MergeAsync(customerId.Value, VisitorToken(), request?.KeepCart, ct));
    }

    private string? VisitorToken() => Request.Headers["X-Cart-Token"].FirstOrDefault();

    private bool TryGetIdentity(out Guid? customerId, out string? error)
    {
        customerId = null;
        error = null;
        if (User.Identity?.IsAuthenticated != true) return true;
        if (!string.Equals(User.FindFirstValue("user_type"), "customer", StringComparison.OrdinalIgnoreCase))
        {
            error = "Only customer sessions can access a storefront cart.";
            return false;
        }
        if (!Guid.TryParse(User.FindFirstValue("customer_id"), out var parsed))
        {
            error = "The customer session is missing its customer identity.";
            return false;
        }
        customerId = parsed;
        return true;
    }

    private IActionResult ToAction(CartOperationResult<CartResponse> result)
    {
        if (result.Conflict is not null) return Conflict(result.Conflict);
        if (result.IsSuccess) return Ok(result.Value);
        var payload = new { code = result.ErrorCode, message = result.ErrorMessage };
        return result.ErrorCode switch
        {
            "CART_NOT_FOUND" or "CART_ITEM_NOT_FOUND" or "PRODUCT_NOT_FOUND" or "CUSTOMER_NOT_FOUND" or "VISITOR_CART_NOT_FOUND" or "VISITOR_CART_EXPIRED" => NotFound(payload),
            "CART_CONTEXT_CONFLICT" => Conflict(payload),
            "BRANCH_UNAVAILABLE" or "PRODUCT_UNAVAILABLE_AT_BRANCH" or "OPTION_UNAVAILABLE_AT_BRANCH" => Conflict(payload),
            _ => BadRequest(payload)
        };
    }
}
