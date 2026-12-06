using System.Security.Claims;
using CakeShop.Api.Middleware;
using CakeShop.Application.Abstractions;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Caching.Memory;

namespace CakeShop.IntegrationTests.Tenancy;

public sealed class TenantResolutionMiddlewareTests
{
    [Fact]
    public async Task PlatformApiRoutesAreAvailableOnlyOnMasterDomain()
    {
        var dbName = $"master-host-routing-{Guid.NewGuid():N}";
        var master = new Tenant { Name = "Platform", Slug = "master", IsMaster = true };
        var tenant = new Tenant { Name = "Shop", Slug = "shop" };
        using var tenantScope = new TenantContext();
        await using var db = CreateContext(dbName, tenantScope);
        db.Tenants.AddRange(master, tenant);
        await db.SaveChangesAsync();
        tenantScope.Set("localhost", master.Id, isPlatformContext: true);
        db.TenantDomains.Add(new TenantDomain { TenantId = master.Id, Host = "localhost", IsVerified = true });
        await db.SaveChangesAsync();
        tenantScope.Set("xyz.localhost", tenant.Id);
        db.TenantDomains.Add(new TenantDomain { TenantId = tenant.Id, Host = "xyz.localhost", IsVerified = true });
        await db.SaveChangesAsync();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var resolver = new TenantDomainResolver(db, cache);
        var middleware = new TenantResolutionMiddleware(_ => Task.CompletedTask);
        var configuration = new ConfigurationBuilder().Build();

        var tenantRequest = new DefaultHttpContext();
        tenantRequest.Request.Path = "/api/v1/platform/tenants";
        tenantRequest.Request.Host = new HostString("XYZ.LOCALHOST:5080");
        await InvokeAsync(middleware, tenantRequest, tenantScope, resolver, configuration);
        Assert.Equal(StatusCodes.Status404NotFound, tenantRequest.Response.StatusCode);

        var masterRequest = new DefaultHttpContext();
        masterRequest.Request.Path = "/api/v1/platform/tenants";
        masterRequest.Request.Host = new HostString("LOCALHOST:5080");
        await InvokeAsync(middleware, masterRequest, tenantScope, resolver, configuration);
        Assert.Equal(StatusCodes.Status200OK, masterRequest.Response.StatusCode);
    }

    [Fact]
    public async Task RejectsHostAndClaimTenantMismatch()
    {
        var dbName = $"tenant-mismatch-{Guid.NewGuid():N}";
        var tenantA = new Tenant { Name = "Tenant A", Slug = "mismatch-a" };
        var tenantB = new Tenant { Name = "Tenant B", Slug = "mismatch-b" };
        using var tenantScope = new TenantContext();
        await using var db = CreateContext(dbName, tenantScope);
        db.Tenants.AddRange(tenantA, tenantB);
        await db.SaveChangesAsync();
        tenantScope.Set("tenant-a.local", tenantA.Id);
        db.TenantDomains.Add(new TenantDomain { Host = "tenant-a.local", IsVerified = true });
        await db.SaveChangesAsync();

        using var cache = new MemoryCache(new MemoryCacheOptions());
        var resolver = new TenantDomainResolver(db, cache);
        var nextCalled = false;
        var middleware = new TenantResolutionMiddleware(_ => { nextCalled = true; return Task.CompletedTask; });
        var context = new DefaultHttpContext();
        context.Request.Host = new HostString("tenant-a.local");
        context.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("tenant_id", tenantB.Id.ToString())], "test"));
        var response = await InvokeAsync(middleware, context, tenantScope, resolver,
            new ConfigurationBuilder().Build());

        Assert.Equal(StatusCodes.Status403Forbidden, response.Response.StatusCode);
        Assert.False(nextCalled);
    }

    [Fact]
    public async Task RejectsForwardedTenantHostWithoutInternalKey()
    {
        using var tenantScope = new TenantContext();
        await using var db = CreateContext($"tenant-forward-{Guid.NewGuid():N}", tenantScope);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var nextCalled = false;
        var middleware = new TenantResolutionMiddleware(_ => { nextCalled = true; return Task.CompletedTask; });
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Tenant-Host"] = "tenant-a.local";
        var response = await InvokeAsync(middleware, context, tenantScope,
            new TenantDomainResolver(db, cache), new ConfigurationBuilder().Build());

        Assert.Equal(StatusCodes.Status403Forbidden, response.Response.StatusCode);
        Assert.False(nextCalled);
    }

    [Fact]
    public async Task AcceptsForwardedTenantHostWithConfiguredInternalKey()
    {
        var dbName = $"tenant-forward-approved-{Guid.NewGuid():N}";
        var tenant = new Tenant { Name = "Forwarded Tenant", Slug = "forwarded-tenant" };
        using var tenantScope = new TenantContext();
        await using var db = CreateContext(dbName, tenantScope);
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync();
        tenantScope.Set("forwarded.local", tenant.Id);
        db.TenantDomains.Add(new TenantDomain { Host = "forwarded.local", IsVerified = true });
        await db.SaveChangesAsync();

        using var cache = new MemoryCache(new MemoryCacheOptions());
        var nextCalled = false;
        var middleware = new TenantResolutionMiddleware(_ => { nextCalled = true; return Task.CompletedTask; });
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Tenant-Host"] = "forwarded.local";
        context.Request.Headers["X-Internal-Api-Key"] = "trusted-internal-key";
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Tenancy:InternalApiKey"] = "trusted-internal-key"
        }).Build();

        var response = await InvokeAsync(middleware, context, tenantScope,
            new TenantDomainResolver(db, cache), configuration);

        Assert.Equal(StatusCodes.Status200OK, response.Response.StatusCode);
        Assert.Equal(tenant.Id, tenantScope.TenantId);
        Assert.True(nextCalled);
    }

    private static async Task<DefaultHttpContext> InvokeAsync(TenantResolutionMiddleware middleware,
        DefaultHttpContext context, TenantContext tenantContext, ITenantDomainResolver resolver,
        IConfiguration configuration)
    {
        await middleware.InvokeAsync(context, tenantContext, resolver, configuration);
        return context;
    }

    private static AppDbContext CreateContext(string dbName, ITenantProvider tenantProvider)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(dbName).Options;
        return new AppDbContext(options, tenantProvider, new TestCurrentUser());
    }

    private sealed class TestCurrentUser : ICurrentUser
    {
        public string? UserId => "integration-test-user";
    }
}
