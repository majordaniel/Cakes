using CakeShop.Api.Authorization;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Storefront;
using CakeShop.Infrastructure.Finance;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin/refunds")]
public sealed class AdminRefundsController(RefundService refunds, ICurrentUser currentUser,
    IValidator<RefundRequest> requestValidator, IValidator<RefundDecisionRequest> decisionValidator,
    IValidator<RefundExecutionRequest> executionValidator, IValidator<RefundThresholdRequest> thresholdValidator) : ControllerBase
{
    [HttpGet]
    [HasAnyPermission("refunds.request", "refunds.approve")]
    public Task<RefundPage> List([FromQuery] string? status, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25, CancellationToken ct = default) => refunds.ListAsync(status, page, pageSize, ct);

    [HttpGet("settings")]
    [HasPermission("tenant.settings.view")]
    public Task<RefundThresholdResponse> Settings(CancellationToken ct) => refunds.GetThresholdAsync(ct);

    [HttpPut("settings")]
    [HasPermission("tenant.settings.manage")]
    public async Task<IActionResult> UpdateSettings([FromBody] RefundThresholdRequest request, CancellationToken ct)
    {
        var validation = await thresholdValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        if (!Guid.TryParse(currentUser.UserId, out var staffUserId)) return Unauthorized();
        var result = await refunds.UpdateThresholdAsync(request.Amount, staffUserId, ct);
        return result.IsSuccess ? Ok(result.Value) : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage });
    }

    [HttpPost]
    [HasAnyPermission("refunds.request", "refunds.approve")]
    public async Task<IActionResult> CreateRequest([FromBody] RefundRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey)) return BadRequest(new { code = "IDEMPOTENCY_KEY_REQUIRED" });
        request = request with { IdempotencyKey = idempotencyKey };
        var validation = await requestValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        if (!Guid.TryParse(currentUser.UserId, out var staffUserId)) return Unauthorized();
        var result = await refunds.RequestAsync(request, staffUserId, ct);
        return result.IsSuccess ? CreatedAtAction(nameof(Detail), new { refundId = result.Value!.Id }, result.Value) : ToResult(result.ErrorCode, result.ErrorMessage);
    }

    [HttpGet("{refundId:guid}")]
    [HasAnyPermission("refunds.request", "refunds.approve")]
    public async Task<IActionResult> Detail(Guid refundId, CancellationToken ct)
    {
        var result = await refunds.GetAsync(refundId, ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("{refundId:guid}/approve")]
    [HasPermission("refunds.approve")]
    public async Task<IActionResult> Approve(Guid refundId, [FromBody] RefundDecisionRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken ct)
    {
        var validation = await decisionValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        if (!Guid.TryParse(currentUser.UserId, out var staffUserId)) return Unauthorized();
        var result = await refunds.ApproveAsync(refundId, idempotencyKey ?? string.Empty, request.Note, staffUserId, ct);
        return result.IsSuccess ? Ok(result.Value) : ToResult(result.ErrorCode, result.ErrorMessage);
    }

    [HttpPost("{refundId:guid}/reject")]
    [HasPermission("refunds.approve")]
    public async Task<IActionResult> Reject(Guid refundId, [FromBody] RefundDecisionRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken ct)
    {
        var validation = await decisionValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        if (!Guid.TryParse(currentUser.UserId, out var staffUserId)) return Unauthorized();
        var result = await refunds.RejectAsync(refundId, idempotencyKey ?? string.Empty, request.Note, staffUserId, ct);
        return result.IsSuccess ? Ok(result.Value) : ToResult(result.ErrorCode, result.ErrorMessage);
    }

    [HttpPost("{refundId:guid}/execute")]
    [HasPermission("refunds.approve")]
    public Task<IActionResult> Execute(Guid refundId, [FromBody] RefundExecutionRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken ct) =>
        ExecuteCoreAsync(refundId, request, idempotencyKey, false, ct);

    [HttpPost("{refundId:guid}/retry")]
    [HasPermission("refunds.approve")]
    public Task<IActionResult> Retry(Guid refundId, [FromBody] RefundExecutionRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken ct) =>
        ExecuteCoreAsync(refundId, request, idempotencyKey, true, ct);

    private async Task<IActionResult> ExecuteCoreAsync(Guid refundId, RefundExecutionRequest request,
        string? idempotencyKey, bool retry, CancellationToken ct)
    {
        var validation = await executionValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        if (!Guid.TryParse(currentUser.UserId, out var staffUserId)) return Unauthorized();
        var result = await refunds.ExecuteAsync(refundId, request, idempotencyKey ?? string.Empty, staffUserId, ct, retry);
        return result.IsSuccess ? Ok(result.Value) : ToResult(result.ErrorCode, result.ErrorMessage);
    }

    private IActionResult ToResult(string? code, string? message) => code switch
    {
        "REFUND_NOT_FOUND" or "ORDER_NOT_FOUND" => NotFound(new { code, message }),
        "FORBIDDEN" or "OWNER_APPROVAL_REQUIRED" or "SELF_APPROVAL_BLOCKED" => Forbid(),
        "OVER_REFUND" or "REFUND_NOT_REQUESTED" or "REFUND_NOT_EXECUTABLE" or "IDEMPOTENCY_CONFLICT" => Conflict(new { code, message }),
        _ => BadRequest(new { code, message })
    };
}
