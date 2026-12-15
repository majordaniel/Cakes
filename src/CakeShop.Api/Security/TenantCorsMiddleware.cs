using CakeShop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Api.Security;

public sealed class TenantCorsMiddleware(RequestDelegate next, IWebHostEnvironment environment)
{
    public async Task InvokeAsync(HttpContext context, AppDbContext db)
    {
        var origin = context.Request.Headers.Origin.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(origin)) { await next(context); return; }
        var allowed = environment.IsDevelopment() && IsDevelopmentOrigin(origin) || await IsVerifiedTenantOriginAsync(origin, db, context.RequestAborted);
        if (!allowed)
        {
            if (HttpMethods.IsOptions(context.Request.Method)) { context.Response.StatusCode = StatusCodes.Status403Forbidden; return; }
            await next(context); return;
        }
        context.Response.Headers.AccessControlAllowOrigin = origin;
        context.Response.Headers.AccessControlAllowCredentials = "true";
        context.Response.Headers.AccessControlAllowHeaders = "content-type, authorization, x-csrf-token, x-tenant-host, x-cart-token, idempotency-key";
        context.Response.Headers.AccessControlAllowMethods = "GET,POST,PUT,PATCH,DELETE,OPTIONS";
        context.Response.Headers.Vary = "Origin";
        if (HttpMethods.IsOptions(context.Request.Method)) { context.Response.StatusCode = StatusCodes.Status204NoContent; return; }
        await next(context);
    }

    private static async Task<bool> IsVerifiedTenantOriginAsync(string origin, AppDbContext db, CancellationToken ct)
    {
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) return false;
        var host = uri.IsDefaultPort ? uri.Host : $"{uri.Host}:{uri.Port}";
        return await db.TenantDomains.IgnoreQueryFilters().AnyAsync(x => x.IsVerified && x.Host == host, ct);
    }

    private static bool IsDevelopmentOrigin(string origin) =>
        Uri.TryCreate(origin, UriKind.Absolute, out var uri) &&
        uri.Scheme == "http" && (uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
        uri.Host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase) || uri.Host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase));
}
