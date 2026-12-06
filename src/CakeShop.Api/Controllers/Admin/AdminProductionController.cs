using CakeShop.Api.Authorization;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Storefront;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Storefront;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin/production")]
public sealed class AdminProductionController(ProductionService production, ICurrentUser currentUser,
    IValidator<ProductionTicketQuery> queryValidator, IValidator<ProductionStatusRequest> statusValidator) : ControllerBase
{
    [HttpGet("tickets")]
    [HasAnyPermission("production.view", "production.manage", "production.update-own")]
    public async Task<IActionResult> Tickets([FromQuery] ProductionTicketQuery query, CancellationToken ct)
    {
        var validation = await queryValidator.ValidateAsync(query, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        if (!Guid.TryParse(currentUser.UserId, out var userId)) return Unauthorized();
        var result = await production.ListTicketsAsync(query, userId, ct);
        return result is null ? Forbid() : Ok(result);
    }

    [HttpGet("assignees")]
    [HasPermission("production.manage")]
    public async Task<IActionResult> Assignees([FromQuery] Guid branchId, CancellationToken ct)
    {
        var result = await production.ListAssigneesAsync(branchId, ct);
        return result is null ? Forbid() : Ok(result);
    }

    [HttpPost("tickets/{id:guid}/assignment")]
    [HasPermission("production.manage")]
    public async Task<IActionResult> Assign(Guid id, [FromBody] ProductionAssignmentRequest request, CancellationToken ct)
    {
        if (!Guid.TryParse(currentUser.UserId, out var userId)) return Unauthorized();
        var result = await production.AssignAsync(id, request, userId, ct);
        return result.IsSuccess ? Ok(result.Value) : ToError(result.ErrorCode);
    }

    [HttpPut("tickets/{id:guid}/status")]
    [HasAnyPermission("production.manage", "production.update-own")]
    public async Task<IActionResult> ChangeStatus(Guid id, [FromBody] ProductionStatusRequest request, CancellationToken ct)
    {
        var validation = await statusValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        if (!Guid.TryParse(currentUser.UserId, out var userId)) return Unauthorized();
        var result = await production.ChangeStatusAsync(id, request, userId, ct);
        return result.IsSuccess ? Ok(result.Value) : ToError(result.ErrorCode);
    }

    [HttpPut("tickets/{id:guid}/urgency")]
    [HasAnyPermission("production.manage", "production.update-own")]
    public async Task<IActionResult> SetUrgency(Guid id, [FromBody] ProductionUrgencyRequest request, CancellationToken ct)
    {
        if (!Guid.TryParse(currentUser.UserId, out var userId)) return Unauthorized();
        var result = await production.SetUrgencyAsync(id, request, userId, ct);
        return result.IsSuccess ? Ok(result.Value) : ToError(result.ErrorCode);
    }

    [HttpGet("sheet")]
    [HasAnyPermission("production.view", "production.manage")]
    public async Task<IActionResult> DailyBakeSheet([FromQuery] Guid branchId, [FromQuery] DateOnly date, CancellationToken ct)
    {
        var result = await production.GetDailyBakeSheetAsync(branchId, date, ct);
        return result is null ? Forbid() : Ok(result);
    }

    [HttpGet("capacity")]
    [HasAnyPermission("production.view", "production.manage")]
    public async Task<IActionResult> Capacity([FromQuery] Guid branchId, [FromQuery] DateOnly date, CancellationToken ct)
    {
        var result = await production.GetCapacityAsync(branchId, date, ct);
        return result is null ? Forbid() : Ok(result);
    }

    private IActionResult ToError(string? code) => code switch
    {
        "TICKET_NOT_FOUND" => NotFound(new { code }),
        "FORBIDDEN" => Forbid(),
        _ => Conflict(new { code })
    };
}
