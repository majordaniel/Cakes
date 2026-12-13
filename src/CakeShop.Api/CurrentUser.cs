using System.Security.Claims;
using CakeShop.Application.Abstractions;

namespace CakeShop.Api;

public sealed class HttpCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    public string? UserId => httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? httpContextAccessor.HttpContext?.User.FindFirstValue("sub");
    public string? RealUserId => httpContextAccessor.HttpContext?.User.FindFirstValue("real_user_id") ?? UserId;
    public string? ImpersonatedUserId => httpContextAccessor.HttpContext?.User.FindFirstValue("impersonated_user_id");
    public string? ImpersonationSessionId => httpContextAccessor.HttpContext?.User.FindFirstValue("impersonation_session_id");
}
