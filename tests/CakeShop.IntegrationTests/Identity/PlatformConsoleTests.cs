using CakeShop.Application.Abstractions;
using CakeShop.Application.Tenants;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Identity;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace CakeShop.IntegrationTests.Identity;

public sealed class PlatformConsoleTests
{
    [Fact]
    public async Task PlatformCanEditStatusesAndManageTenantDomainsWithoutLeakingMasterTenant()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"platform-console-{Guid.NewGuid():N}").Options;
        using var tenantContext = new TenantContext();
        tenantContext.Set("localhost", null, isPlatformContext: true);
        await using var db = new AppDbContext(options, tenantContext, new TestCurrentUser());
        var activeTenant = new Tenant { Name = "Bakery A", Slug = "bakery-a", Status = "Active" };
        var suspendedTenant = new Tenant { Name = "Bakery B", Slug = "bakery-b", Status = "Suspended" };
        var master = new Tenant { Name = "Platform", Slug = "platform", IsMaster = true };
        db.Tenants.AddRange(activeTenant, suspendedTenant, master);
        await db.SaveChangesAsync();
        tenantContext.Set("bakery-a.localhost", activeTenant.Id);
        db.TenantDomains.Add(new TenantDomain { TenantId = activeTenant.Id, Host = "bakery-a.localhost", IsPrimary = true, IsVerified = true, SslStatus = "Active" });
        await db.SaveChangesAsync();
        tenantContext.Set("localhost", null, isPlatformContext: true);

        using var cache = new MemoryCache(new MemoryCacheOptions());
        var resolver = new TenantDomainResolver(db, cache);
        var service = new PlatformConsoleService(db, tenantContext, new HttpContextAccessor(), resolver);

        var dashboard = await service.GetDashboardAsync(CancellationToken.None);
        Assert.Equal(1, dashboard.ActiveTenants);
        Assert.Equal(1, dashboard.SuspendedTenants);
        var tenants = await service.GetTenantsAsync(CancellationToken.None);
        Assert.Equal(2, tenants.Count);
        Assert.DoesNotContain(tenants, item => item.Id == master.Id);

        var updated = await service.UpdateTenantAsync(activeTenant.Id, new UpdatePlatformTenantRequest
        {
            Name = "Bakery A Updated", TimeZone = "Africa/Lagos", Currency = "ngn"
        }, CancellationToken.None);
        Assert.Equal("Bakery A Updated", updated?.Name);
        Assert.Equal("NGN", updated?.Currency);

        Assert.True(await service.SetTenantStatusAsync(activeTenant.Id, true, CancellationToken.None));
        Assert.True((await resolver.ResolveDomainAsync("bakery-a.localhost", CancellationToken.None))?.IsSuspended);
        Assert.True(await service.SetTenantStatusAsync(activeTenant.Id, false, CancellationToken.None));
        Assert.False((await resolver.ResolveDomainAsync("BAKERY-A.LOCALHOST:3000", CancellationToken.None))?.IsSuspended);

        var attached = await service.AddDomainAsync(activeTenant.Id, new AttachPlatformDomainRequest { Host = " shop.example.test ", IsPrimary = false }, CancellationToken.None);
        Assert.NotNull(attached);
        Assert.Equal("shop.example.test", attached.Host);
        Assert.False(attached.IsVerified);
        Assert.Equal("HttpChallenge", attached.VerificationMethod);
        Assert.NotNull(attached.VerificationToken);
        Assert.True(tenantContext.IsPlatformContext);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.VerifyDomainAsync(attached.Id,
            new VerifyPlatformDomainRequest { VerificationToken = "incorrect-verification-token" }, CancellationToken.None));

        var verified = await service.VerifyDomainAsync(attached.Id,
            new VerifyPlatformDomainRequest { VerificationToken = attached.VerificationToken! }, CancellationToken.None);
        Assert.True(verified?.IsVerified);
        Assert.Equal("Active", verified?.SslStatus);
        Assert.True(tenantContext.IsPlatformContext);
        Assert.Equal(2, (await service.GetDomainsAsync(CancellationToken.None)).Count);
        var audit = await db.AuditLogs.IgnoreQueryFilters().ToListAsync();
        Assert.Contains(audit, entry => entry.Action == "platform.tenant.updated");
        Assert.Contains(audit, entry => entry.Action == "platform.tenant.suspended");
        Assert.Contains(audit, entry => entry.Action == "platform.domain.verified");
    }

    private sealed class TestCurrentUser : ICurrentUser
    {
        public string? UserId => null;
    }
}
