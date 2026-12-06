using CakeShop.Api.Authorization;
using CakeShop.Application.Abstractions;
using CakeShop.Application.BusinessSetup;
using CakeShop.Application.Common;
using CakeShop.Application.Storefront;
using CakeShop.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin/payments")]
[HasPermission("payments.view")]
public sealed class AdminPaymentsController(PaymentsService payments, ICurrentUser currentUser) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<PaymentResponse>> List([FromQuery] PageQuery page, CancellationToken ct) => payments.ListPaymentsAsync(page, ct);

    [HttpGet("pending-bank-transfers")]
    public Task<PagedResult<PaymentResponse>> PendingBankTransfers([FromQuery] PageQuery page, CancellationToken ct) =>
        payments.ListPendingBankTransfersAsync(page, ct);

    [HttpGet("settings")]
    [HasPermission("payments.manage")]
    public Task<PaymentSettingsResponse> GetSettings(CancellationToken ct) => payments.GetSettingsAsync(ct);

    [HttpPut("settings")]
    [HasPermission("payments.manage")]
    public async Task<IActionResult> SaveSettings([FromBody] PaymentSettingsRequest request, CancellationToken ct)
    {
        if (request.DefaultDepositPercent is < 0 or > 100) return BadRequest(new { code = "INVALID_DEPOSIT_PERCENT" });
        return Ok(await payments.SaveSettingsAsync(request, ct));
    }

    [HttpPost("{paymentId:guid}/confirm")]
    [HasPermission("payments.confirm")]
    public async Task<IActionResult> Confirm(Guid paymentId, [FromBody] PaymentReviewRequest request, CancellationToken ct)
    {
        if (!Guid.TryParse(currentUser.UserId, out var userId)) return Unauthorized();
        var result = await payments.ReviewBankTransferAsync(paymentId, true, userId, request.Note, ct);
        return result.IsSuccess ? Ok(result.Value) : result.ErrorCode == "PAYMENT_NOT_FOUND" ? NotFound() : result.ErrorCode == "FORBIDDEN" ? Forbid() : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage });
    }

    [HttpPost("{paymentId:guid}/reject")]
    [HasPermission("payments.confirm")]
    public async Task<IActionResult> Reject(Guid paymentId, [FromBody] PaymentReviewRequest request, CancellationToken ct)
    {
        if (!Guid.TryParse(currentUser.UserId, out var userId)) return Unauthorized();
        if (string.IsNullOrWhiteSpace(request.Note)) return BadRequest(new { code = "REJECTION_REASON_REQUIRED" });
        var result = await payments.ReviewBankTransferAsync(paymentId, false, userId, request.Note, ct);
        return result.IsSuccess ? Ok(result.Value) : result.ErrorCode == "PAYMENT_NOT_FOUND" ? NotFound() : result.ErrorCode == "FORBIDDEN" ? Forbid() : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage });
    }
}

[ApiController]
[Route("api/v1/admin/bank-accounts")]
[HasPermission("payments.manage")]
public sealed class AdminBankAccountsController(PaymentsService payments) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<BankAccountResponse>> List([FromQuery] PageQuery page, CancellationToken ct) => payments.ListBankAccountsAsync(page, ct);

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] BankAccountRequest request, CancellationToken ct)
    {
        var result = await payments.SaveBankAccountAsync(null, request, ct);
        return Created($"/api/v1/admin/bank-accounts/{result!.Id}", result);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] BankAccountRequest request, CancellationToken ct)
    {
        var result = await payments.SaveBankAccountAsync(id, request, ct);
        return result is null ? NotFound() : Ok(result);
    }
}
