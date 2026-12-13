using System.Security.Claims;
using Hangfire.Dashboard;

namespace CakeShop.Api;

public sealed class HangfireDashboardAuthorizationFilter : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        var http = context.GetHttpContext();
        var user = http.User;
        return user.Identity?.IsAuthenticated == true &&
            (user.HasClaim("platform_admin", "true") ||
             user.HasClaim("permission", "jobs.view") ||
             user.HasClaim("permission", "notifications.manage"));
    }
}
