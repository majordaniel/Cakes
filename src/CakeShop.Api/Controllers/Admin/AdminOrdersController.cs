using CakeShop.Api.Authorization;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Common;
using CakeShop.Application.Storefront;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Storefront;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin/orders")]
public sealed class AdminOrdersController(OrderManagementService orders, ICurrentUser currentUser,
    IValidator<AssistedOrderRequest> assistedValidator, IValidator<TransitionOrderRequest> transitionValidator,
    IValidator<AddOrderNoteRequest> noteValidator, IValidator<AddOrderAttachmentRequest> attachmentValidator,
    IValidator<EditOrderRequest> editValidator, IValidator<AdminOrderQuery> queryValidator,
    IValidator<ReassignOrderBranchRequest> reassignValidator, IValidator<CancelOrderRequest> cancelValidator,
    IValidator<ReviewRefundRequest> refundValidator) : ControllerBase
{
    [HttpGet]
    [HasPermission("orders.view")]
    public async Task<IActionResult> List([FromQuery] AdminOrderQuery query, CancellationToken ct)
    {
        var validation = await queryValidator.ValidateAsync(query, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        return Ok(await orders.ListAsync(query, ct));
    }

    [HttpGet("{id:guid}")]
    [HasPermission("orders.view")]
    public async Task<IActionResult> Detail(Guid id, CancellationToken ct)
    {
        var result = await orders.DetailAsync(id, ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet("customer-lookup")]
    [HasPermission("orders.create")]
    public Task<IReadOnlyList<OrderCustomerLookupResult>> LookupCustomers([FromQuery] string search, CancellationToken ct) =>
        orders.LookupCustomersAsync(search, ct);

    [HttpPost("assisted")]
    [HasPermission("orders.create")]
    public async Task<IActionResult> CreateAssisted([FromBody] AssistedOrderRequest request, CancellationToken ct)
    {
        var validation = await assistedValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        if (!Guid.TryParse(currentUser.UserId, out var staffUserId)) return Unauthorized();
        var result = await orders.CreateAssistedAsync(request, staffUserId, ct);
        return result.IsSuccess ? CreatedAtAction(nameof(Detail), new { id = result.Value!.Order.Id }, result.Value) : ToError(result.ErrorCode, result.ErrorMessage);
    }

    [HttpPost("{id:guid}/transition")]
    [HasAnyPermission("orders.create", "orders.manage", "payments.confirm", "production.manage", "collection.manage",
        "collection.sign-out", "delivery.manage", "delivery.update-own", "refunds.approve")]
    public async Task<IActionResult> Transition(Guid id, [FromQuery] OrderStatus status, [FromBody] TransitionOrderRequest request, CancellationToken ct)
    {
        var validation = await transitionValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        if (!Guid.TryParse(currentUser.UserId, out var staffUserId)) return Unauthorized();
        var result = await orders.TransitionAsync(id, status, request.Reason, staffUserId, ct);
        return result switch
        {
            OrderTransitionResult.Success => Ok(await orders.DetailAsync(id, ct)),
            OrderTransitionResult.NotFound => NotFound(),
            OrderTransitionResult.Forbidden => Forbid(),
            _ => Conflict(new { code = result.ToString().ToUpperInvariant(), message = "The requested order transition is not valid." })
        };
    }

    [HttpPost("{id:guid}/notes")]
    [HasPermission("orders.manage")]
    public async Task<IActionResult> AddNote(Guid id, [FromBody] AddOrderNoteRequest request, CancellationToken ct)
    {
        var validation = await noteValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        if (!Guid.TryParse(currentUser.UserId, out var staffUserId)) return Unauthorized();
        var result = await orders.AddNoteAsync(id, request, staffUserId, ct);
        return result.IsSuccess ? Ok(result.Value) : ToError(result.ErrorCode, result.ErrorMessage);
    }

    [HttpPost("{id:guid}/attachments")]
    [HasPermission("orders.manage")]
    public async Task<IActionResult> AddAttachment(Guid id, [FromBody] AddOrderAttachmentRequest request, CancellationToken ct)
    {
        var validation = await attachmentValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        if (!Guid.TryParse(currentUser.UserId, out var staffUserId)) return Unauthorized();
        var result = await orders.AddAttachmentAsync(id, request, staffUserId, ct);
        return result.IsSuccess ? Created($"/api/v1/admin/orders/{id}/attachments/{result.Value!.Id}", result.Value) : ToError(result.ErrorCode, result.ErrorMessage);
    }

    [HttpPut("{id:guid}")]
    [HasPermission("orders.manage")]
    public async Task<IActionResult> Edit(Guid id, [FromBody] EditOrderRequest request, CancellationToken ct)
    {
        var validation = await editValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        if (!Guid.TryParse(currentUser.UserId, out var staffUserId)) return Unauthorized();
        var result = await orders.EditAsync(id, request, staffUserId, ct);
        return result.IsSuccess ? Ok(result.Value) : ToError(result.ErrorCode, result.ErrorMessage);
    }

    [HttpPost("{id:guid}/reassign-branch")]
    [HasPermission("orders.reassign-branch")]
    public async Task<IActionResult> ReassignBranch(Guid id, [FromBody] ReassignOrderBranchRequest request, CancellationToken ct)
    {
        var validation = await reassignValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        if (!Guid.TryParse(currentUser.UserId, out var staffUserId)) return Unauthorized();
        var result = await orders.ReassignBranchAsync(id, request, staffUserId, ct);
        return result.IsSuccess ? Ok(result.Value) : ToError(result.ErrorCode, result.ErrorMessage);
    }

    [HttpPost("{id:guid}/cancel")]
    [HasPermission("orders.manage")]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] CancelOrderRequest request, CancellationToken ct)
    {
        var validation = await cancelValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        if (!Guid.TryParse(currentUser.UserId, out var staffUserId)) return Unauthorized();
        var result = await orders.CancelAsync(id, request.Reason, staffUserId, ct);
        return result.IsSuccess ? Ok(result.Value) : ToError(result.ErrorCode, result.ErrorMessage);
    }

    [HttpPost("refunds/{refundId:guid}/review")]
    [HasPermission("refunds.approve")]
    public async Task<IActionResult> ReviewRefund(Guid refundId, [FromBody] ReviewRefundRequest request, CancellationToken ct)
    {
        var validation = await refundValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        if (!Guid.TryParse(currentUser.UserId, out var staffUserId)) return Unauthorized();
        var result = await orders.ReviewRefundAsync(refundId, request.Decision, request.Note, staffUserId, ct);
        return result.IsSuccess ? Ok(result.Value) : ToError(result.ErrorCode, result.ErrorMessage);
    }

    private IActionResult ToError(string? code, string? message) => code switch
    {
        "ORDER_NOT_FOUND" or "CUSTOMER_NOT_FOUND" or "REFUND_NOT_FOUND" => NotFound(new { code, message }),
        "FORBIDDEN" => Forbid(),
        _ => Conflict(new { code, message })
    };
}
