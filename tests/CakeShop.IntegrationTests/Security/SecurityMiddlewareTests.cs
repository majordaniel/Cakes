using System.Threading.RateLimiting;
using CakeShop.Api.Security;
using CakeShop.Application.Abstractions;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace CakeShop.IntegrationTests.Security;

public sealed class SecurityMiddlewareTests
{
    [Fact]
    public async Task VerifiedTenantOriginIsAllowedAndUnknownOriginIsRejectedForPreflight()
    {
        var context = new TenantContext(); var tenantId = Guid.NewGuid(); context.Set("tenant.localhost", tenantId, false);
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"cors-{Guid.NewGuid():N}").Options;
        await using var db = new AppDbContext(options, context, new TestCurrentUser());
        db.TenantDomains.Add(new TenantDomain { TenantId = tenantId, Host = "shop.example.test", IsVerified = true }); await db.SaveChangesAsync();
        var environment = new TestEnvironment { EnvironmentName = Environments.Production };
        var allowed = await InvokeCorsAsync(db, environment, "https://shop.example.test", "GET");
        Assert.Equal("https://shop.example.test", allowed.Response.Headers.AccessControlAllowOrigin.ToString());
        var rejected = await InvokeCorsAsync(db, environment, "https://evil.example.test", "OPTIONS");
        Assert.Equal(StatusCodes.Status403Forbidden, rejected.Response.StatusCode);
    }

    [Fact]
    public async Task SecurityHeadersAreWritten()
    {
        var context = new DefaultHttpContext();
        var middleware = new SecurityHeadersMiddleware(_ => Task.CompletedTask, new TestEnvironment { EnvironmentName = Environments.Production });
        await middleware.InvokeAsync(context); await context.Response.StartAsync();
        Assert.Equal("nosniff", context.Response.Headers["X-Content-Type-Options"].ToString());
        Assert.Equal("DENY", context.Response.Headers["X-Frame-Options"].ToString());
        Assert.Contains("max-age=31536000", context.Response.Headers["Strict-Transport-Security"].ToString());
    }

    [Fact]
    public async Task FixedWindowRateLimitProducesRetryAfterMetadata()
    {
        using var limiter = new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions { PermitLimit = 1, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = false });
        Assert.True(limiter.AttemptAcquire().IsAcquired);
        var rejected = limiter.AttemptAcquire();
        Assert.False(rejected.IsAcquired);
        Assert.True(rejected.TryGetMetadata(MetadataName.RetryAfter, out var retry) && retry > TimeSpan.Zero);
    }

    private static async Task<HttpContext> InvokeCorsAsync(AppDbContext db, TestEnvironment environment, string origin, string method)
    {
        var http = new DefaultHttpContext(); http.Request.Method = method; http.Request.Headers.Origin = origin;
        var middleware = new TenantCorsMiddleware(_ => Task.CompletedTask, environment);
        await middleware.InvokeAsync(http, db); return http;
    }

    private sealed class TestCurrentUser : ICurrentUser { public string? UserId => null; public string? RealUserId => null; }
    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = "Test";
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }
}
