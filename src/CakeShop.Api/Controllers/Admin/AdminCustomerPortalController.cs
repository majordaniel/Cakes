using CakeShop.Api.Authorization;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Storefront;
using CakeShop.Infrastructure.Storefront;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin")]
public sealed class AdminCustomerPortalController(CustomerPortalService portal, ICurrentUser currentUser) : ControllerBase
{
    [HttpGet("reviews")]
    [HasPermission("reviews.view")]
    public async Task<IActionResult> Reviews([FromQuery] string? status, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 30, CancellationToken ct = default) =>
        Ok(await portal.ListReviewsForModerationAsync(status, page, pageSize, ct));

    [HttpPost("reviews/{reviewId:guid}/moderate")]
    [HasPermission("reviews.manage")]
    public async Task<IActionResult> ModerateReview(Guid reviewId, ReviewModerationRequest request, CancellationToken ct)
    {
        if (!Guid.TryParse(currentUser.UserId, out var staffId)) return Unauthorized();
        var result = await portal.ModerateReviewAsync(reviewId, request.Decision.Trim().ToLowerInvariant(), request.StaffResponse, staffId, ct);
        return result.IsSuccess ? Ok(result.Value) : result.ErrorCode == "REVIEW_NOT_FOUND"
            ? NotFound(new { code = result.ErrorCode, message = result.ErrorMessage })
            : BadRequest(new { code = result.ErrorCode, message = result.ErrorMessage });
    }

    [HttpGet("support-tickets")]
    [HasPermission("customers.view")]
    public async Task<IActionResult> SupportTickets([FromQuery] string? status, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 30, CancellationToken ct = default) =>
        Ok(await portal.ListSupportQueueAsync(status, page, pageSize, ct));

    [HttpGet("support-tickets/assignees")]
    [HasPermission("customers.manage")]
    public async Task<IActionResult> SupportAssignees(CancellationToken ct) => Ok(await portal.ListSupportAssigneesAsync(ct));

    [HttpGet("support-tickets/{ticketId:guid}")]
    [HasPermission("customers.view")]
    public async Task<IActionResult> SupportTicket(Guid ticketId, CancellationToken ct)
    {
        var result = await portal.GetSupportTicketForStaffAsync(ticketId, ct);
        return result.IsSuccess ? Ok(result.Value) : NotFound(new { code = result.ErrorCode, message = result.ErrorMessage });
    }

    [HttpPost("support-tickets/{ticketId:guid}/messages")]
    [HasPermission("customers.manage")]
    public async Task<IActionResult> Reply(Guid ticketId, CustomerSupportMessageRequest request, CancellationToken ct)
    {
        if (!Guid.TryParse(currentUser.UserId, out var staffId)) return Unauthorized();
        if (string.IsNullOrWhiteSpace(request.Message) || request.Message.Length > 8000)
            return BadRequest(new { code = "INVALID_MESSAGE" });
        var result = await portal.StaffReplyAsync(ticketId, request.Message, staffId, false, ct);
        return result.IsSuccess ? Ok(result.Value) : NotFound(new { code = result.ErrorCode, message = result.ErrorMessage });
    }

    [HttpPost("support-tickets/{ticketId:guid}/notes")]
    [HasPermission("customers.manage")]
    public async Task<IActionResult> InternalNote(Guid ticketId, CustomerSupportInternalNoteRequest request, CancellationToken ct)
    {
        if (!Guid.TryParse(currentUser.UserId, out var staffId)) return Unauthorized();
        if (string.IsNullOrWhiteSpace(request.Message) || request.Message.Length > 8000)
            return BadRequest(new { code = "INVALID_MESSAGE" });
        var result = await portal.StaffReplyAsync(ticketId, request.Message, staffId, true, ct);
        return result.IsSuccess ? Ok(result.Value) : NotFound(new { code = result.ErrorCode, message = result.ErrorMessage });
    }

    [HttpPatch("support-tickets/{ticketId:guid}")]
    [HasPermission("customers.manage")]
    public async Task<IActionResult> UpdateSupportTicket(Guid ticketId, CustomerSupportTicketUpdateRequest request, CancellationToken ct)
    {
        if (!Guid.TryParse(currentUser.UserId, out var staffId)) return Unauthorized();
        var result = await portal.UpdateSupportTicketAsync(ticketId, request, staffId, ct);
        return result.IsSuccess ? Ok(result.Value) : result.ErrorCode == "TICKET_NOT_FOUND"
            ? NotFound(new { code = result.ErrorCode, message = result.ErrorMessage })
            : BadRequest(new { code = result.ErrorCode, message = result.ErrorMessage });
    }

    [HttpPost("support-tickets/{ticketId:guid}/resolve")]
    [HasPermission("customers.manage")]
    public async Task<IActionResult> ResolveSupportTicket(Guid ticketId, CustomerSupportResolutionRequest request,
        [FromHeader(Name = "Idempotency-Key")] string idempotencyKey, CancellationToken ct)
    {
        if (!Guid.TryParse(currentUser.UserId, out var staffId)) return Unauthorized();
        var result = await portal.ResolveSupportTicketAsync(ticketId, request, idempotencyKey, staffId, ct);
        return result.IsSuccess ? Ok(result.Value) : result.ErrorCode == "TICKET_NOT_FOUND"
            ? NotFound(new { code = result.ErrorCode, message = result.ErrorMessage })
            : result.ErrorCode is "TICKET_ALREADY_RESOLVED" or "IDEMPOTENCY_KEY_REQUIRED"
                ? Conflict(new { code = result.ErrorCode, message = result.ErrorMessage })
                : BadRequest(new { code = result.ErrorCode, message = result.ErrorMessage });
    }
}
