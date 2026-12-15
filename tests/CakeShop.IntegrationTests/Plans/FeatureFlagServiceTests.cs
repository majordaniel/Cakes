using CakeShop.Application.Abstractions;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Plans;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace CakeShop.IntegrationTests.Plans;

public sealed class FeatureFlagServiceTests
{
    [Fact]
    public async Task OverrideBeatsPlanAndCacheInvalidates()
    {
        var tenantId = Guid.NewGuid();
        await using var db = CreateDb(out _);
        var flag = new FeatureFlagDefinition { Code = "reviews", Name = "Reviews", DefaultValue = false };
        var plan = new Plan { Name = "Basic", MaxBranches = 1, MaxStaffUsers = 1, MaxProducts = 1 };
        db.FeatureFlagDefinitions.Add(flag); db.Plans.Add(plan); db.Tenants.Add(new Tenant { Id = tenantId, Name = "Tenant", Slug = tenantId.ToString("N") });
        db.TenantPlans.Add(new TenantPlan { TenantId = tenantId, PlanId = plan.Id });
        db.PlanFeatureFlags.Add(new PlanFeatureFlag { PlanId = plan.Id, FeatureFlagDefinitionId = flag.Id, IsEnabled = true });
        await db.SaveChangesAsync();
        var service = new FeatureFlagService(db, new MemoryCache(new MemoryCacheOptions()));
        Assert.True(await service.IsEnabledAsync(tenantId, "reviews", default));
        db.TenantFeatureFlagOverrides.Add(new TenantFeatureFlagOverride { TenantId = tenantId, FeatureFlagDefinitionId = flag.Id, IsEnabled = false });
        await db.SaveChangesAsync();
        await service.InvalidateAsync(tenantId);
        Assert.False(await service.IsEnabledAsync(tenantId, "reviews", default));
    }

    [Fact]
    public async Task TenantsHaveIndependentFlagValues()
    {
        var first = Guid.NewGuid(); var second = Guid.NewGuid();
        await using var db = CreateDb(out _);
        var flag = new FeatureFlagDefinition { Code = "sms", Name = "SMS", DefaultValue = false };
        db.FeatureFlagDefinitions.Add(flag); db.Tenants.AddRange(new Tenant { Id = first, Name = "One", Slug = first.ToString("N") }, new Tenant { Id = second, Name = "Two", Slug = second.ToString("N") });
        db.TenantFeatureFlagOverrides.Add(new TenantFeatureFlagOverride { TenantId = first, FeatureFlagDefinitionId = flag.Id, IsEnabled = true });
        await db.SaveChangesAsync();
        var service = new FeatureFlagService(db, new MemoryCache(new MemoryCacheOptions()));
        Assert.True(await service.IsEnabledAsync(first, "sms", default));
        Assert.False(await service.IsEnabledAsync(second, "sms", default));
    }

    [Fact]
    public async Task PlanLimitReturnsFriendlyFailure()
    {
        var tenantId = Guid.NewGuid();
        await using var db = CreateDb(out var tenantContext);
        var plan = new Plan { Name = "Starter", MaxBranches = 1, MaxStaffUsers = 1, MaxProducts = 1 };
        db.Plans.Add(plan); db.Tenants.Add(new Tenant { Id = tenantId, Name = "Tenant", Slug = tenantId.ToString("N") }); db.TenantPlans.Add(new TenantPlan { TenantId = tenantId, PlanId = plan.Id });
        db.Branches.Add(new Branch { TenantId = tenantId, Name = "Existing", Code = "EX" }); tenantContext.Set("tenant.localhost", tenantId, isPlatformContext: false); await db.SaveChangesAsync(); tenantContext.Set("localhost", null, isPlatformContext: true);
        var limits = new PlanLimitService(new FeatureFlagService(db, new MemoryCache(new MemoryCacheOptions())), db);
        var result = await limits.CheckAsync(tenantId, "branches", default);
        Assert.False(result.Allowed); Assert.Equal("PLAN_BRANCHES_LIMIT", result.Code);
    }

    private static AppDbContext CreateDb(out TenantContext tenantContext)
    {
        tenantContext = new TenantContext(); tenantContext.Set("localhost", null, isPlatformContext: true);
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"flags-{Guid.NewGuid():N}").Options;
        return new AppDbContext(options, tenantContext, new TestCurrentUser());
    }

    private sealed class TestCurrentUser : ICurrentUser
    {
        public string? UserId => null; public string? RealUserId => null;
    }
}
