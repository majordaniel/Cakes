using System.Security.Cryptography;
using System.Text;
using CakeShop.Infrastructure.Tenancy;

namespace CakeShop.Api.Middleware;

public sealed class TenantResolutionMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, TenantContext tenantContext,
        ITenantDomainResolver domainResolver, IConfiguration configuration)
    {
        if (context.Request.Path.StartsWithSegments("/health") || context.Request.Path.StartsWithSegments("/swagger"))
        {
            await next(context);
            return;
        }

        var forwardedHost = context.Request.Headers["X-Tenant-Host"].ToString();
        string? host;
        if (!string.IsNullOrWhiteSpace(forwardedHost))
        {
            var expectedKey = configuration["Tenancy:InternalApiKey"];
            var suppliedKey = context.Request.Headers["X-Internal-Api-Key"].ToString();
            if (string.IsNullOrEmpty(expectedKey) || !SecureEquals(suppliedKey, expectedKey))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(new { code = "INVALID_INTERNAL_REQUEST" }, context.RequestAborted);
                return;
            }
            host = NormalizeHost(forwardedHost);
        }
        else
        {
            host = NormalizeHost(context.Request.Host.Host);
        }

        var domain = host is null ? null : await domainResolver.ResolveDomainAsync(host, context.RequestAborted);
        var hostTenantId = domain?.TenantId;
        var isMasterHost = domain?.IsMaster == true;
        if (domain?.IsSuspended == true)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new { code = "TENANT_SUSPENDED" }, context.RequestAborted);
            return;
        }
        var isPlatformApiRoute = context.Request.Path.StartsWithSegments("/api/v1/platform");
        if (isPlatformApiRoute && !isMasterHost)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            await context.Response.WriteAsJsonAsync(new { code = "NOT_FOUND" }, context.RequestAborted);
            return;
        }

        var userType = context.User.FindFirst("user_type")?.Value;
        if (userType == "platform" && !isMasterHost)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new { code = "PLATFORM_CONTEXT_REQUIRED" }, context.RequestAborted);
            return;
        }

        var tenantClaim = context.User.FindFirst("tenant_id")?.Value;
        Guid? claimTenantId = null;
        if (tenantClaim is not null)
        {
            if (!Guid.TryParse(tenantClaim, out var parsedTenantId))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(new { code = "INVALID_TENANT_CLAIM" }, context.RequestAborted);
                return;
            }
            claimTenantId = parsedTenantId;
        }

        var isCustomerHubContext = isMasterHost && userType == "customer" && claimTenantId is not null;
        if (hostTenantId is not null && claimTenantId is not null && hostTenantId != claimTenantId && !isCustomerHubContext)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new { code = "TENANT_MISMATCH" }, context.RequestAborted);
            return;
        }

        var isPlatformAuthRoute = context.Request.Path.StartsWithSegments("/api/v1/auth/staff");
        var isPlatformContext = isMasterHost && userType != "customer" &&
                               (userType == "platform" || claimTenantId is null && isPlatformAuthRoute);
        tenantContext.Set(host, isCustomerHubContext || isPlatformContext ? null : claimTenantId ?? hostTenantId,
            isPlatformContext, isCustomerHubContext);
        await next(context);
    }

    private static string? NormalizeHost(string host) => TenantHost.Normalize(host);

    private static bool SecureEquals(string supplied, string expected)
    {
        var suppliedBytes = Encoding.UTF8.GetBytes(supplied);
        var expectedBytes = Encoding.UTF8.GetBytes(expected);
        return suppliedBytes.Length == expectedBytes.Length && CryptographicOperations.FixedTimeEquals(suppliedBytes, expectedBytes);
    }
}
