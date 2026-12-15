using System.Security.Claims;
using CakeShop.Application.Auth;
using CakeShop.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CakeShop.Api.Controllers;

[ApiController]
[Route("api/v1/auth/customer")]
public sealed class CustomerAuthController(CustomerIdentityService service) : ControllerBase
{
    [HttpPost("register")]
    public async Task<IActionResult> Register(CustomerRegisterRequest request, CancellationToken ct) =>
        ToResult(await service.RegisterAsync(request, ct));

    [HttpPost("login")]
    [EnableRateLimiting("customer-login")]
    public async Task<IActionResult> Login(CustomerLoginRequest request, CancellationToken ct) =>
        ToResult(await service.LoginAsync(request, ct));

    [HttpPost("otp")]
    [EnableRateLimiting("otp-request")]
    public async Task<CustomerIdentityResponse> RequestOtp(CustomerOtpRequest request, CancellationToken ct) => await service.RequestOtpAsync(request, ct);

    [HttpPost("verify")]
    [EnableRateLimiting("otp-verify")]
    public async Task<IActionResult> Verify(CustomerVerifyRequest request, CancellationToken ct) =>
        await service.VerifyAsync(request, ct) ? Ok(new { message = "Verified." }) : BadRequest(new { code = "INVALID_OR_EXPIRED_CODE" });

    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(CustomerRefreshRequest request, CancellationToken ct) => ToResult(await service.RefreshAsync(request.RefreshToken, ct));

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CustomerLogoutRequest request, CancellationToken ct) =>
        await service.LogoutAsync(request.RefreshToken, ct) ? NoContent() : NotFound();

    [HttpPost("forgot-password")]
    [EnableRateLimiting("password-reset")]
    public async Task<IActionResult> ForgotPassword(CustomerForgotPasswordRequest request, CancellationToken ct)
    {
        await service.ForgotPasswordAsync(request, ct);
        return Accepted(new { message = "If the account is eligible, a code will be sent." });
    }

    [HttpPost("reset-password")]
    [EnableRateLimiting("password-reset")]
    public async Task<IActionResult> ResetPassword(CustomerResetPasswordRequest request, CancellationToken ct) =>
        await service.ResetPasswordAsync(request, ct) ? NoContent() : BadRequest(new { code = "INVALID_OR_EXPIRED_CODE" });

    [HttpPost("join")]
    public async Task<IActionResult> Join(CustomerJoinRequest request, CancellationToken ct) =>
        ToResult(await service.JoinAsync(request, ct));

    [Authorize(Policy = "customer")]
    [HttpGet("hub")]
    public async Task<IActionResult> Hub(CancellationToken ct) => Ok(await service.GetHubAsync(AccountId(), ct));

    [Authorize(Policy = "customer")]
    [HttpPost("sso/code")]
    public async Task<IActionResult> IssueSsoCode(CustomerSsoCodeRequest request, CancellationToken ct) =>
        ToResult(await service.IssueSsoCodeAsync(AccountId(), request, ct));

    [HttpPost("sso/exchange")]
    public async Task<IActionResult> ExchangeSso(CustomerSsoExchangeRequest request, CancellationToken ct) =>
        ToResult(await service.ExchangeSsoAsync(request.Code, request.AcceptTerms, request.MarketingConsent, ct));

    private Guid AccountId() => Guid.Parse(User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private IActionResult ToResult<T>(T? result) where T : class => result is null
        ? Unauthorized(new { code = "CUSTOMER_AUTH_FAILED" }) : Ok(result);
}
