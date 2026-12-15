using CakeShop.Application.Plans;
using CakeShop.Application.Common;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace CakeShop.Infrastructure.Plans;

public sealed class FeatureFlagService(AppDbContext db, IMemoryCache cache)
{
    private static string CacheKey(Guid tenantId) => $"effective-feature-flags:{tenantId:N}";

    public async Task<IReadOnlyList<EffectiveFeatureFlag>> GetAllAsync(Guid tenantId, CancellationToken ct)
    {
        if (cache.TryGetValue(CacheKey(tenantId), out IReadOnlyList<EffectiveFeatureFlag>? cached) && cached is not null)
            return cached;

        var planId = await db.TenantPlans.IgnoreQueryFilters().Where(x => x.TenantId == tenantId && x.Status == "Active")
            .OrderByDescending(x => x.AssignedAtUtc).Select(x => (Guid?)x.PlanId).FirstOrDefaultAsync(ct);
        var planValues = planId.HasValue
            ? await db.PlanFeatureFlags.AsNoTracking().Where(x => x.PlanId == planId.Value)
                .ToDictionaryAsync(x => x.FeatureFlagDefinitionId, x => (bool?)x.IsEnabled, ct)
            : new Dictionary<Guid, bool?>();
        var overrides = await db.TenantFeatureFlagOverrides.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.TenantId == tenantId).ToDictionaryAsync(x => x.FeatureFlagDefinitionId, x => (bool?)x.IsEnabled, ct);
        var definitions = await db.FeatureFlagDefinitions.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Code).ToListAsync(ct);
        var values = definitions.Select(definition =>
        {
            planValues.TryGetValue(definition.Id, out var planValue);
            overrides.TryGetValue(definition.Id, out var tenantOverride);
            return new EffectiveFeatureFlag(definition.Code, tenantOverride ?? planValue ?? definition.DefaultValue,
                definition.DefaultValue, planValue, tenantOverride);
        }).ToArray();
        cache.Set(CacheKey(tenantId), values, TimeSpan.FromMinutes(10));
        return values;
    }

    public async Task<bool> IsEnabledAsync(Guid tenantId, string code, CancellationToken ct)
    {
        var flag = (await GetAllAsync(tenantId, ct)).FirstOrDefault(x => x.Code == code);
        return flag?.IsEnabled == true;
    }

    public async Task EnsureEnabledAsync(Guid tenantId, string code, string? featureName, CancellationToken ct)
    {
        if (!await IsEnabledAsync(tenantId, code, ct))
            throw new FeatureDisabledException("FEATURE_NOT_AVAILABLE", $"{featureName ?? code} is not included in this tenant's plan. Upgrade the plan or enable the feature for this tenant.");
    }

    public Task InvalidateAsync(Guid tenantId)
    {
        cache.Remove(CacheKey(tenantId));
        return Task.CompletedTask;
    }

    public async Task<Plan?> GetPlanAsync(Guid tenantId, CancellationToken ct) =>
        await (from assignment in db.TenantPlans.IgnoreQueryFilters()
               join plan in db.Plans on assignment.PlanId equals plan.Id
               where assignment.TenantId == tenantId && assignment.Status == "Active" && plan.Status == "Active"
               orderby assignment.AssignedAtUtc descending
               select plan).FirstOrDefaultAsync(ct);
}

public sealed class PlanLimitService(FeatureFlagService featureFlags, AppDbContext db)
{
    public async Task<(bool Allowed, string Code, string Message)> CheckAsync(Guid tenantId, string resource, CancellationToken ct)
    {
        var plan = await featureFlags.GetPlanAsync(tenantId, ct);
        if (plan is null) return (true, string.Empty, string.Empty);
        var current = resource switch
        {
            "branches" => await db.Branches.IgnoreQueryFilters().CountAsync(x => x.TenantId == tenantId, ct),
            "staff-users" => await db.Users.IgnoreQueryFilters().CountAsync(x => x.TenantId == tenantId && x.UserType == Domain.Enums.UserType.Staff, ct),
            "products" => await db.Products.IgnoreQueryFilters().CountAsync(x => x.TenantId == tenantId, ct),
            _ => 0
        };
        var limit = resource switch
        {
            "branches" => plan.MaxBranches,
            "staff-users" => plan.MaxStaffUsers,
            "products" => plan.MaxProducts,
            _ => int.MaxValue
        };
        return current < limit
            ? (true, string.Empty, string.Empty)
            : (false, $"PLAN_{resource.Replace('-', '_').ToUpperInvariant()}_LIMIT", $"Your {plan.Name} plan allows up to {limit} {resource}. Upgrade your plan to add more.");
    }
}
