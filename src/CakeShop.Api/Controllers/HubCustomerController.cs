using System.Security.Claims;
using CakeShop.Application.Auth;
using CakeShop.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers;

[ApiController]
[Authorize(Policy = "customer")]
[Route("api/v1/hub/me")]
public sealed class HubCustomerController(CustomerIdentityService service) : ControllerBase
{
    [HttpGet("tenants")]
    public async Task<IActionResult> Tenants(CancellationToken ct) => Ok(await service.GetHubAsync(AccountId(), ct));

    [HttpPost("tenants/{tenantId:guid}/sso-code")]
    public async Task<IActionResult> IssueSsoCode(Guid tenantId, CancellationToken ct)
    {
        var result = await service.IssueSsoCodeAsync(AccountId(), new CustomerSsoCodeRequest(tenantId), ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet("account")]
    public async Task<IActionResult> Account(CancellationToken ct)
    {
        var result = await service.GetHubAccountAsync(AccountId(), ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPut("account")]
    public async Task<IActionResult> UpdateAccount(HubAccountUpdateRequest request, CancellationToken ct) =>
        await service.UpdateHubAccountAsync(AccountId(), request, ct) ? NoContent() : BadRequest(new { code = "INVALID_ACCOUNT_UPDATE" });

    [HttpPost("account/email-verification")]
    public async Task<IActionResult> RequestEmailCode(CancellationToken ct) => Ok(await service.RequestHubContactCodeAsync(AccountId(), "email", ct));

    [HttpPost("account/phone-verification")]
    public async Task<IActionResult> RequestPhoneCode(CancellationToken ct) => Ok(await service.RequestHubContactCodeAsync(AccountId(), "phone", ct));

    [HttpPost("account/verify-email")]
    public async Task<IActionResult> VerifyEmail(HubContactCodeRequest request, CancellationToken ct) =>
        await service.VerifyHubContactAsync(AccountId(), "email", request.Code, ct) ? NoContent() : BadRequest(new { code = "INVALID_OR_EXPIRED_CODE" });

    [HttpPost("account/verify-phone")]
    public async Task<IActionResult> VerifyPhone(HubContactCodeRequest request, CancellationToken ct) =>
        await service.VerifyHubContactAsync(AccountId(), "phone", request.Code, ct) ? NoContent() : BadRequest(new { code = "INVALID_OR_EXPIRED_CODE" });

    [HttpDelete("account")]
    public async Task<IActionResult> DeleteAccount(CancellationToken ct) =>
        await service.DeleteHubAccountAsync(AccountId(), ct) ? NoContent() : NotFound();

    private Guid AccountId() => Guid.Parse(User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
