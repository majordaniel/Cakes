using CakeShop.Api.Authorization;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Storefront;
using CakeShop.Infrastructure.Storefront;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin/logistics")]
public sealed class AdminLogisticsController(LogisticsService logistics, ICurrentUser currentUser,
    IValidator<LogisticsOrdersQuery> queryValidator, IValidator<DeliveryAssignmentRequest> assignmentValidator,
    IValidator<DeliveryBatchAssignmentRequest> batchValidator, IValidator<DeliveryRescheduleRequest> rescheduleValidator) : ControllerBase
{
    [HttpGet("orders")]
    [HasAnyPermission("delivery.view", "delivery.manage")]
    public async Task<IActionResult> Orders([FromQuery] LogisticsOrdersQuery query, CancellationToken ct)
    {
        var validation = await queryValidator.ValidateAsync(query, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        var result = await logistics.GetOrdersAsync(query, ct);
        return result is null ? Forbid() : Ok(result);
    }

    [HttpGet("riders")]
    [HasPermission("delivery.manage")]
    public async Task<IActionResult> Riders([FromQuery] Guid branchId, CancellationToken ct)
    {
        var result = await logistics.GetRidersAsync(branchId, ct);
        return result is null ? Forbid() : Ok(result);
    }

    [HttpGet("orders/{orderId:guid}/status")]
    [HasAnyPermission("delivery.view", "delivery.manage")]
    public async Task<IActionResult> Status(Guid orderId, CancellationToken ct)
    {
        var result = await logistics.GetStatusCheckAsync(orderId, ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("deliveries/assign")]
    [HasPermission("delivery.manage")]
    public async Task<IActionResult> Assign([FromBody] DeliveryAssignmentRequest request, CancellationToken ct)
    {
        var validation = await assignmentValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        if (!Guid.TryParse(currentUser.UserId, out var userId)) return Unauthorized();
        var result = await logistics.AssignAsync(request, userId, ct);
        return result.IsSuccess ? Ok(result.Value) : ToError(result.ErrorCode, result.ErrorMessage);
    }

    [HttpPost("deliveries/assign/by-zone")]
    [HasPermission("delivery.manage")]
    public async Task<IActionResult> AssignByZone([FromBody] DeliveryBatchAssignmentRequest request, CancellationToken ct)
    {
        var validation = await batchValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        if (!Guid.TryParse(currentUser.UserId, out var userId)) return Unauthorized();
        var result = await logistics.AssignZoneBatchAsync(request, userId, ct);
        return result.IsSuccess ? Ok(result.Value) : ToError(result.ErrorCode, result.ErrorMessage);
    }

    [HttpPost("deliveries/{deliveryId:guid}/reschedule")]
    [HasPermission("delivery.manage")]
    public async Task<IActionResult> Reschedule(Guid deliveryId, [FromBody] DeliveryRescheduleRequest request, CancellationToken ct)
    {
        var validation = await rescheduleValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        if (!Guid.TryParse(currentUser.UserId, out var userId)) return Unauthorized();
        var result = await logistics.RescheduleAsync(deliveryId, request, userId, ct);
        return result.IsSuccess ? Ok(result.Value) : ToError(result.ErrorCode, result.ErrorMessage);
    }

    private IActionResult ToError(string? code, string? message) => code switch
    {
        "ORDER_NOT_FOUND" or "DELIVERY_NOT_FOUND" => NotFound(new { code, message }),
        "FORBIDDEN" => Forbid(),
        _ => Conflict(new { code, message })
    };
}
