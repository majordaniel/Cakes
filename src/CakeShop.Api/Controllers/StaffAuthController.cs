using CakeShop.Application.Auth;
using CakeShop.Infrastructure.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CakeShop.Api.Controllers;

[ApiController]
[Route("api/v1/auth/staff")]
public sealed class StaffAuthController(StaffIdentityService identityService) : ControllerBase
{
    [HttpPost("login")]
    [EnableRateLimiting("staff-auth")]
    public async Task<IActionResult> Login(StaffLoginRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrEmpty(request.Password))
            return BadRequest(new { code = "VALIDATION_ERROR" });
        var result = await identityService.LoginAsync(request, cancellationToken);
        return result is null ? Unauthorized(new { code = "INVALID_CREDENTIALS" }) : Ok(result);
    }

    [HttpPost("refresh")]
    [EnableRateLimiting("staff-auth")]
    public async Task<IActionResult> Refresh(RefreshTokenRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken)) return BadRequest(new { code = "VALIDATION_ERROR" });
        var result = await identityService.RefreshAsync(request.RefreshToken, cancellationToken);
        return result is null ? Unauthorized(new { code = "INVALID_REFRESH_TOKEN" }) : Ok(result);
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(LogoutRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken)) return BadRequest(new { code = "VALIDATION_ERROR" });
        await identityService.LogoutAsync(request.RefreshToken, cancellationToken);
        return NoContent();
    }
}
