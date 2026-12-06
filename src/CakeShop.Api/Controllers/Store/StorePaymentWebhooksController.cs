using CakeShop.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Store;

[ApiController]
[AllowAnonymous]
[Route("api/v1/store/payments/webhook")]
public sealed class StorePaymentWebhooksController(PaymentsService payments) : ControllerBase
{
    [HttpPost("{provider}")]
    [RequestSizeLimit(1024 * 1024)]
    public async Task<IActionResult> Receive(string provider, CancellationToken ct)
    {
        using var reader = new StreamReader(Request.Body);
        var raw = await reader.ReadToEndAsync(ct);
        var signature = provider.ToLowerInvariant() switch
        {
            "paystack" => Request.Headers["x-paystack-signature"].FirstOrDefault(),
            "flutterwave" => Request.Headers["verif-hash"].FirstOrDefault(),
            _ => null
        };
        var result = await payments.HandleWebhookAsync(provider, raw, signature, ct);
        if (result.IsSuccess) return Ok(result.Value);
        return result.ErrorCode == "INVALID_SIGNATURE" ? Unauthorized(new { code = result.ErrorCode }) : BadRequest(new { code = result.ErrorCode, message = result.ErrorMessage });
    }
}
