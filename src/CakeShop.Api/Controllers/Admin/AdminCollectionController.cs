using CakeShop.Api.Authorization;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Storefront;
using CakeShop.Infrastructure.Storefront;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin/collection")]
public sealed class AdminCollectionController(CollectionService collection, ICurrentUser currentUser,
    IValidator<CollectionQueueQuery> queryValidator, IValidator<CollectionCheckRequest> checkValidator,
    IValidator<PickupReleaseRequest> pickupValidator) : ControllerBase
{
    [HttpGet("queue")]
    [HasAnyPermission("collection.view", "collection.manage")]
    public async Task<IActionResult> Queue([FromQuery] CollectionQueueQuery query, CancellationToken ct)
    {
        var validation = await queryValidator.ValidateAsync(query, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        var result = await collection.GetQueueAsync(query, ct);
        return result is null ? Forbid() : Ok(result);
    }

    [HttpGet("orders/{orderId:guid}/checklist")]
    [HasAnyPermission("collection.view", "collection.manage")]
    public async Task<IActionResult> Checklist(Guid orderId, CancellationToken ct)
    {
        var result = await collection.GetChecklistAsync(orderId, ct);
        return result.IsSuccess ? Ok(result.Value) : ToError(result.ErrorCode, result.ErrorMessage);
    }

    [HttpPost("orders/{orderId:guid}/check")]
    [HasPermission("collection.manage")]
    public async Task<IActionResult> Check(Guid orderId, [FromBody] CollectionCheckRequest request, CancellationToken ct)
    {
        var validation = await checkValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        if (!Guid.TryParse(currentUser.UserId, out var staffUserId)) return Unauthorized();
        var result = await collection.RecordCheckAsync(orderId, request, staffUserId, ct);
        return result.IsSuccess ? Ok(result.Value) : ToError(result.ErrorCode, result.ErrorMessage);
    }

    [HttpPost("orders/{orderId:guid}/slip/print")]
    [HasPermission("collection.manage")]
    public async Task<IActionResult> PrintSlip(Guid orderId, [FromQuery] string format = "A5", CancellationToken ct = default)
    {
        if (!Guid.TryParse(currentUser.UserId, out var staffUserId)) return Unauthorized();
        var result = await collection.PrintSlipAsync(orderId, format, staffUserId, ct);
        return result.IsSuccess ? Ok(result.Value) : ToError(result.ErrorCode, result.ErrorMessage);
    }

    [HttpPost("orders/{orderId:guid}/sign-out")]
    [HasPermission("collection.sign-out")]
    public async Task<IActionResult> SignOut(Guid orderId, CancellationToken ct)
    {
        if (!Guid.TryParse(currentUser.UserId, out var staffUserId)) return Unauthorized();
        var result = await collection.SignOutAsync(orderId, staffUserId, ct);
        return result.IsSuccess ? Ok(result.Value) : ToError(result.ErrorCode, result.ErrorMessage);
    }

    [HttpPost("orders/{orderId:guid}/pickup-release")]
    [HasPermission("collection.sign-out")]
    public async Task<IActionResult> ReleasePickup(Guid orderId, [FromBody] PickupReleaseRequest request, CancellationToken ct)
    {
        var validation = await pickupValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        if (!Guid.TryParse(currentUser.UserId, out var staffUserId)) return Unauthorized();
        var result = await collection.ReleasePickupAsync(orderId, request, staffUserId, ct);
        return result.IsSuccess ? Ok(result.Value) : ToError(result.ErrorCode, result.ErrorMessage);
    }

    private IActionResult ToError(string? code, string? message) => code switch
    {
        "ORDER_NOT_FOUND" => NotFound(new { code, message }),
        "FORBIDDEN" => Forbid(),
        _ => Conflict(new { code, message })
    };
}
