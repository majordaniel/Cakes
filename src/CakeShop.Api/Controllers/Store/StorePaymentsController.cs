using System.Security.Claims;
using CakeShop.Application.Storefront;
using CakeShop.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Store;

[ApiController]
[AllowAnonymous]
[Route("api/v1/store/payments")]
public sealed class StorePaymentsController(PaymentsService payments) : ControllerBase
{
    [HttpPost("initiate")]
    public async Task<IActionResult> Initiate([FromBody] InitiatePaymentRequest request, CancellationToken ct)
    {
        if (!TryCustomer(out var customerId, out var error)) return Unauthorized(new { code = "LOGIN_REQUIRED", message = error });
        var key = Request.Headers["Idempotency-Key"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(key)) return BadRequest(new { code = "IDEMPOTENCY_KEY_REQUIRED" });
        return ToAction(await payments.InitiateAsync(customerId, VisitorToken(), key, request, ct));
    }

    [HttpGet("bank-transfer/instructions")]
    public async Task<IActionResult> BankInstructions([FromQuery] Guid orderId, CancellationToken ct)
    {
        if (!TryCustomer(out var customerId, out var error)) return Unauthorized(new { code = "LOGIN_REQUIRED", message = error });
        return ToAction(await payments.GetBankTransferInstructionsAsync(customerId, VisitorToken(), orderId, ct));
    }

    [HttpPost("bank-transfer/proof")]
    [RequestSizeLimit(11 * 1024 * 1024)]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> UploadProof([FromForm] BankTransferProofForm form, CancellationToken ct)
    {
        if (!TryCustomer(out var customerId, out var error)) return Unauthorized(new { code = "LOGIN_REQUIRED", message = error });
        if (form.File is null || form.File.Length is 0 or > 10 * 1024 * 1024) return BadRequest(new { code = "INVALID_PROOF_SIZE" });
        var key = Request.Headers["Idempotency-Key"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(key)) return BadRequest(new { code = "IDEMPOTENCY_KEY_REQUIRED" });
        await using var content = form.File.OpenReadStream();
        try
        {
            var result = await payments.UploadBankTransferProofAsync(customerId, VisitorToken(), key,
                new(form.OrderId, form.Amount, form.Reference), content, form.File.FileName, ct);
            return ToAction(result);
        }
        catch (InvalidDataException ex) { return BadRequest(new { code = "INVALID_PAYMENT_PROOF", message = ex.Message }); }
    }

    [HttpGet("orders/{orderId:guid}")]
    public async Task<IActionResult> History(Guid orderId, CancellationToken ct)
    {
        if (!TryCustomer(out var customerId, out var error)) return Unauthorized(new { code = "LOGIN_REQUIRED", message = error });
        return ToAction(await payments.GetCustomerPaymentsAsync(customerId, VisitorToken(), orderId, ct));
    }

    [HttpGet("orders/{orderId:guid}/documents")]
    public async Task<IActionResult> Documents(Guid orderId, CancellationToken ct)
    {
        if (!TryCustomer(out var customerId, out var error)) return Unauthorized(new { code = "LOGIN_REQUIRED", message = error });
        return ToAction(await payments.GetDocumentsAsync(customerId, VisitorToken(), orderId, ct));
    }

    private string? VisitorToken() => Request.Headers["X-Cart-Token"].FirstOrDefault();
    private bool TryCustomer(out Guid? customerId, out string? error)
    {
        customerId = null; error = null;
        if (User.Identity?.IsAuthenticated != true) return true;
        if (!string.Equals(User.FindFirstValue("user_type"), "customer", StringComparison.OrdinalIgnoreCase) ||
            !Guid.TryParse(User.FindFirstValue("customer_id"), out var parsed) || !Guid.TryParse(User.FindFirstValue("tenant_id"), out _))
        { error = "Only a valid customer session can access this payment."; return false; }
        customerId = parsed; return true;
    }
    private IActionResult ToAction<T>(PaymentOperationResult<T> result) where T : class
    {
        if (result.IsSuccess) return Ok(result.Value);
        var payload = new { code = result.ErrorCode, message = result.ErrorMessage };
        return result.ErrorCode is "ORDER_NOT_FOUND" or "PAYMENT_NOT_FOUND" ? NotFound(payload) :
            result.ErrorCode is "IDEMPOTENCY_CONFLICT" or "PAYMENT_EXCEEDS_BALANCE" or "MINIMUM_DEPOSIT_NOT_MET" ? Conflict(payload) : BadRequest(payload);
    }
}

public sealed class BankTransferProofForm
{
    public Guid OrderId { get; set; }
    public decimal Amount { get; set; }
    public string? Reference { get; set; }
    public IFormFile? File { get; set; }
}
