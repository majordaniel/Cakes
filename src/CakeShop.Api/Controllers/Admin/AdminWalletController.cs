using CakeShop.Api.Authorization;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Storefront;
using CakeShop.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin")]
public sealed class AdminWalletController(PaymentsService payments, ICurrentUser currentUser) : ControllerBase
{
    [HttpGet("payments/wallet-settings")]
    [HasPermission("payments.view")]
    public async Task<IActionResult> Settings(CancellationToken ct) => ToAction(await payments.GetWalletSettingsAsync(ct));

    [HttpPut("payments/wallet-settings")]
    [HasPermission("payments.manage")]
    public async Task<IActionResult> UpdateSettings([FromBody] WalletSettingsRequest request, CancellationToken ct)
    {
        if (!Guid.TryParse(currentUser.UserId, out var staffId))
            return Unauthorized();
        return ToAction(await payments.SetWalletEnabledAsync(request.Enabled, staffId, ct));
    }

    [HttpGet("customers/{customerId:guid}/wallet")]
    [HasPermission("payments.view")]
    public async Task<IActionResult> CustomerWallet(Guid customerId, CancellationToken ct) =>
        ToAction(await payments.GetWalletForStaffAsync(customerId, ct));

    [HttpPost("customers/{customerId:guid}/wallet/goodwill-credit")]
    [HasPermission("payments.manage")]
    public async Task<IActionResult> GoodwillCredit(Guid customerId, [FromBody] GoodwillWalletCreditRequest request,
        [FromHeader(Name = "Idempotency-Key")] string idempotencyKey, CancellationToken ct)
    {
        if (!Guid.TryParse(currentUser.UserId, out var staffId))
            return Unauthorized();
        return ToAction(await payments.CreditGoodwillAsync(customerId, request.Amount, request.Reason, idempotencyKey, staffId, ct));
    }

    private IActionResult ToAction<T>(PaymentOperationResult<T> result) where T : class => result.IsSuccess
        ? Ok(result.Value)
        : result.ErrorCode is "CUSTOMER_NOT_FOUND" ? NotFound(new { code = result.ErrorCode, message = result.ErrorMessage })
        : result.ErrorCode is "FORBIDDEN" ? Forbid()
        : result.ErrorCode is "IDEMPOTENCY_CONFLICT" ? Conflict(new { code = result.ErrorCode, message = result.ErrorMessage })
        : BadRequest(new { code = result.ErrorCode, message = result.ErrorMessage });
}

public sealed record WalletSettingsRequest(bool Enabled);
