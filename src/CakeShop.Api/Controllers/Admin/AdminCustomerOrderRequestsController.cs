using CakeShop.Api.Authorization;
using CakeShop.Application.Abstractions;
using CakeShop.Application.BusinessSetup;
using CakeShop.Application.Common;
using CakeShop.Application.Storefront;
using CakeShop.Infrastructure.Storefront;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin/order-requests")]
public sealed class AdminCustomerOrderRequestsController(CustomerOrderActionService requests, ICurrentUser currentUser,
    IValidator<CustomerOrderRequestDecision> decisionValidator) : ControllerBase
{
    [HttpGet("cancellations")]
    [HasPermission("orders.manage")]
    public async Task<IActionResult> CancellationRequests([FromQuery] string? status, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        Ok(await requests.ListCancellationRequestsAsync(status, new PageQuery(page, pageSize), ct));

    [HttpGet("changes")]
    [HasPermission("orders.manage")]
    public async Task<IActionResult> ChangeRequests([FromQuery] string? status, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        Ok(await requests.ListChangeRequestsAsync(status, new PageQuery(page, pageSize), ct));

    [HttpPost("cancellations/{requestId:guid}/decision")]
    [HasPermission("orders.manage")]
    public async Task<IActionResult> DecideCancellation(Guid requestId, [FromBody] CustomerOrderRequestDecision request,
        [FromHeader(Name = "Idempotency-Key")] string idempotencyKey, CancellationToken ct)
    {
        var validation = await decisionValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        if (!Guid.TryParse(currentUser.UserId, out var staffUserId)) return Unauthorized();
        var result = await requests.DecideCancellationAsync(requestId, request, idempotencyKey, staffUserId, ct);
        return ToAction(result);
    }

    [HttpPost("changes/{requestId:guid}/decision")]
    [HasPermission("orders.manage")]
    public async Task<IActionResult> DecideChange(Guid requestId, [FromBody] CustomerOrderRequestDecision request,
        [FromHeader(Name = "Idempotency-Key")] string idempotencyKey, CancellationToken ct)
    {
        var validation = await decisionValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        if (!Guid.TryParse(currentUser.UserId, out var staffUserId)) return Unauthorized();
        var result = await requests.DecideChangeAsync(requestId, request, idempotencyKey, staffUserId, ct);
        return ToAction(result);
    }

    private IActionResult ToAction(OrderManagementResult<CustomerOrderRequestQueueItem> result) => result.IsSuccess
        ? Ok(result.Value)
        : result.ErrorCode is "REQUEST_NOT_FOUND" ? NotFound(new { code = result.ErrorCode, message = result.ErrorMessage })
        : result.ErrorCode == "FORBIDDEN" ? Forbid()
        : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage });
}
