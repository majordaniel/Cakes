using System.Security.Claims;
using CakeShop.Application.Storefront;
using CakeShop.Infrastructure;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Store;

[ApiController]
[Authorize(Policy = "customer")]
[Route("api/v1/store/me")]
public sealed class StoreCustomerPaymentsController(PaymentsService payments,
    IValidator<CustomerPayRequest> payValidator, IValidator<WalletTopUpRequest> topUpValidator) : ControllerBase
{
    [HttpPost("orders/{id:guid}/pay")]
    public async Task<IActionResult> Pay(Guid id, [FromBody] CustomerPayRequest request, CancellationToken ct)
    {
        if (!TryCustomerId(out var customerId)) return Unauthorized(new { code = "LOGIN_REQUIRED" });
        var validation = await payValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        var key = Request.Headers["Idempotency-Key"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(key)) return BadRequest(new { code = "IDEMPOTENCY_KEY_REQUIRED" });
        return ToAction(await payments.PayCustomerOrderAsync(customerId, id, key, request, ct));
    }

    [HttpPost("payments/{id:guid}/proof")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<IActionResult> UploadProof(Guid id, [FromForm] CustomerPaymentProofForm form, CancellationToken ct)
    {
        if (!TryCustomerId(out var customerId)) return Unauthorized(new { code = "LOGIN_REQUIRED" });
        if (form.File is null || form.File.Length is 0 or > 10 * 1024 * 1024)
            return BadRequest(new { code = "INVALID_PROOF_SIZE" });
        var key = Request.Headers["Idempotency-Key"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(key)) return BadRequest(new { code = "IDEMPOTENCY_KEY_REQUIRED" });
        await using var content = form.File.OpenReadStream();
        try
        {
            return ToAction(await payments.UploadCustomerPaymentProofAsync(customerId, id, key, form.Reference,
                content, form.File.FileName, ct));
        }
        catch (InvalidDataException ex) { return BadRequest(new { code = "INVALID_PAYMENT_PROOF", message = ex.Message }); }
    }

    [HttpGet("transactions")]
    public async Task<IActionResult> Transactions([FromQuery] string? type, [FromQuery] string? status,
        [FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] Guid? orderId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        if (!TryCustomerId(out var customerId)) return Unauthorized(new { code = "LOGIN_REQUIRED" });
        return ToAction(await payments.ListCustomerTransactionsAsync(customerId,
            new(type, status, from, to, orderId, page, pageSize), ct));
    }

    [HttpGet("transactions/{id:guid}")]
    public async Task<IActionResult> Transaction(Guid id, CancellationToken ct)
    {
        if (!TryCustomerId(out var customerId)) return Unauthorized(new { code = "LOGIN_REQUIRED" });
        return ToAction(await payments.GetCustomerTransactionAsync(customerId, id, ct));
    }

    [HttpGet("transactions/{id:guid}/receipt")]
    public async Task<IActionResult> Receipt(Guid id, CancellationToken ct)
    {
        if (!TryCustomerId(out var customerId)) return Unauthorized(new { code = "LOGIN_REQUIRED" });
        var result = await payments.GetCustomerTransactionReceiptAsync(customerId, id, ct);
        return result.IsSuccess ? File(result.Value!, "application/pdf", $"transaction-{id:N}.pdf") : ToAction(result);
    }

    [HttpGet("wallet")]
    public async Task<IActionResult> Wallet(CancellationToken ct)
    {
        if (!TryCustomerId(out var customerId)) return Unauthorized(new { code = "LOGIN_REQUIRED" });
        return ToAction(await payments.GetCustomerWalletAsync(customerId, ct));
    }

    [HttpPost("wallet/top-up")]
    public async Task<IActionResult> TopUp([FromBody] WalletTopUpRequest request, CancellationToken ct)
    {
        if (!TryCustomerId(out var customerId)) return Unauthorized(new { code = "LOGIN_REQUIRED" });
        var validation = await topUpValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        var key = Request.Headers["Idempotency-Key"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(key)) return BadRequest(new { code = "IDEMPOTENCY_KEY_REQUIRED" });
        var result = await payments.InitiateWalletTopUpAsync(customerId, key, request, ct);
        return ToAction(result);
    }

    private bool TryCustomerId(out Guid customerId) => Guid.TryParse(User.FindFirstValue("customer_id"), out customerId) &&
        Guid.TryParse(User.FindFirstValue("tenant_id"), out _);

    private IActionResult ToAction<T>(PaymentOperationResult<T> result) where T : class => result.IsSuccess
        ? Ok(result.Value)
        : result.ErrorCode is "ORDER_NOT_FOUND" or "PAYMENT_NOT_FOUND" or "TRANSACTION_NOT_FOUND" or "CUSTOMER_NOT_FOUND"
            ? NotFound(new { code = result.ErrorCode, message = result.ErrorMessage })
            : result.ErrorCode is "IDEMPOTENCY_CONFLICT" or "PAYMENT_EXCEEDS_BALANCE" or "MINIMUM_DEPOSIT_NOT_MET" or "INSUFFICIENT_WALLET_BALANCE" or "ORDER_CLOSED"
                ? Conflict(new { code = result.ErrorCode, message = result.ErrorMessage })
                : BadRequest(new { code = result.ErrorCode, message = result.ErrorMessage });
}

public sealed class CustomerPaymentProofForm
{
    public string? Reference { get; set; }
    public IFormFile? File { get; set; }
}
