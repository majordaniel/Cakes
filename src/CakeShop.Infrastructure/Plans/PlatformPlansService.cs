using CakeShop.Application.Plans;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.Plans;

public sealed class PlatformPlansService(AppDbContext db, FeatureFlagService featureFlags)
{
    public async Task<IReadOnlyList<PlanResponse>> ListPlansAsync(CancellationToken ct) =>
        await db.Plans.AsNoTracking().OrderBy(x => x.Name)
            .Select(x => new PlanResponse(x.Id, x.Name, x.Description, x.MaxBranches, x.MaxStaffUsers, x.MaxProducts, x.FeatureSetJson, x.Status))
            .ToListAsync(ct);

    public async Task<PlanResponse> SavePlanAsync(Guid? id, PlanRequest request, CancellationToken ct)
    {
        var plan = id.HasValue ? await db.Plans.SingleOrDefaultAsync(x => x.Id == id.Value, ct) : null;
        if (id.HasValue && plan is null) throw new KeyNotFoundException("Plan not found.");
        plan ??= new Plan();
        plan.Name = request.Name.Trim(); plan.Description = request.Description?.Trim();
        plan.MaxBranches = request.MaxBranches; plan.MaxStaffUsers = request.MaxStaffUsers; plan.MaxProducts = request.MaxProducts;
        plan.FeatureSetJson = string.IsNullOrWhiteSpace(request.FeatureSetJson) ? "{}" : request.FeatureSetJson;
        plan.Status = request.Status.Trim();
        if (!id.HasValue) db.Plans.Add(plan);
        await db.SaveChangesAsync(ct);
        return new(plan.Id, plan.Name, plan.Description, plan.MaxBranches, plan.MaxStaffUsers, plan.MaxProducts, plan.FeatureSetJson, plan.Status);
    }

    public async Task<IReadOnlyList<FeatureFlagResponse>> ListFlagsAsync(CancellationToken ct) =>
        await db.FeatureFlagDefinitions.AsNoTracking().OrderBy(x => x.Code)
            .Select(x => new FeatureFlagResponse(x.Id, x.Code, x.Name, x.Description, x.DefaultValue, x.IsActive)).ToListAsync(ct);

    public async Task<FeatureFlagResponse> SaveFlagAsync(Guid? id, FeatureFlagRequest request, CancellationToken ct)
    {
        var flag = id.HasValue ? await db.FeatureFlagDefinitions.SingleOrDefaultAsync(x => x.Id == id.Value, ct) : null;
        if (id.HasValue && flag is null) throw new KeyNotFoundException("Feature flag not found.");
        flag ??= new FeatureFlagDefinition();
        flag.Code = request.Code.Trim().ToLowerInvariant(); flag.Name = request.Name.Trim(); flag.Description = request.Description?.Trim();
        flag.DefaultValue = request.DefaultValue; flag.IsActive = request.IsActive;
        if (!id.HasValue) db.FeatureFlagDefinitions.Add(flag);
        await db.SaveChangesAsync(ct);
        return new(flag.Id, flag.Code, flag.Name, flag.Description, flag.DefaultValue, flag.IsActive);
    }

    public async Task<PlanFeatureFlagResponse> SetPlanFlagAsync(Guid planId, Guid flagId, PlanFeatureFlagRequest request, CancellationToken ct)
    {
        if (!await db.Plans.AnyAsync(x => x.Id == planId, ct) || !await db.FeatureFlagDefinitions.AnyAsync(x => x.Id == flagId, ct))
            throw new KeyNotFoundException("Plan or feature flag not found.");
        var value = await db.PlanFeatureFlags.SingleOrDefaultAsync(x => x.PlanId == planId && x.FeatureFlagDefinitionId == flagId, ct);
        value ??= new PlanFeatureFlag { PlanId = planId, FeatureFlagDefinitionId = flagId };
        value.IsEnabled = request.IsEnabled;
        if (value.Id == Guid.Empty) db.PlanFeatureFlags.Add(value);
        await db.SaveChangesAsync(ct);
        await InvalidateAssignmentsForPlanAsync(planId, ct);
        return new(planId, flagId, value.IsEnabled);
    }

    public async Task<IReadOnlyList<PlanFeatureFlagValueResponse>> GetPlanFlagsAsync(Guid planId, CancellationToken ct)
    {
        if (!await db.Plans.AnyAsync(x => x.Id == planId, ct)) throw new KeyNotFoundException("Plan not found.");
        return await (from flag in db.FeatureFlagDefinitions.AsNoTracking()
                      join value in db.PlanFeatureFlags.AsNoTracking().Where(x => x.PlanId == planId)
                          on flag.Id equals value.FeatureFlagDefinitionId into values
                      from value in values.DefaultIfEmpty()
                      where flag.IsActive
                      orderby flag.Code
                      select new PlanFeatureFlagValueResponse(planId, flag.Id, flag.Code,
                          value != null ? value.IsEnabled : flag.DefaultValue)).ToListAsync(ct);
    }

    public async Task<TenantPlanResponse> GetTenantPlanAsync(Guid tenantId, CancellationToken ct) =>
        await (from assignment in db.TenantPlans.IgnoreQueryFilters().AsNoTracking()
               join plan in db.Plans.AsNoTracking() on assignment.PlanId equals plan.Id
               where assignment.TenantId == tenantId && assignment.Status == "Active"
               orderby assignment.AssignedAtUtc descending
               select new TenantPlanResponse(tenantId, plan.Id, plan.Name, assignment.Status)).FirstOrDefaultAsync(ct)
        ?? new TenantPlanResponse(tenantId, null, null, null);

    public async Task<TenantPlanResponse> AssignTenantPlanAsync(Guid tenantId, AssignTenantPlanRequest request, CancellationToken ct)
    {
        if (!await db.Tenants.AnyAsync(x => x.Id == tenantId && !x.IsMaster, ct)) throw new KeyNotFoundException("Tenant not found.");
        if (!await db.Plans.AnyAsync(x => x.Id == request.PlanId && x.Status == "Active", ct)) throw new KeyNotFoundException("Plan not found.");
        var assignments = await db.TenantPlans.IgnoreQueryFilters().Where(x => x.TenantId == tenantId && x.Status == "Active").ToListAsync(ct);
        foreach (var assignment in assignments) assignment.Status = "Replaced";
        db.TenantPlans.Add(new TenantPlan { TenantId = tenantId, PlanId = request.PlanId });
        await db.SaveChangesAsync(ct);
        await featureFlags.InvalidateAsync(tenantId);
        return await GetTenantPlanAsync(tenantId, ct);
    }

    public async Task<IReadOnlyList<TenantFeatureFlagOverrideResponse>> GetTenantOverridesAsync(Guid tenantId, CancellationToken ct) =>
        await (from value in db.TenantFeatureFlagOverrides.IgnoreQueryFilters().AsNoTracking()
               join flag in db.FeatureFlagDefinitions.AsNoTracking() on value.FeatureFlagDefinitionId equals flag.Id
               where value.TenantId == tenantId
               orderby flag.Code
               select new TenantFeatureFlagOverrideResponse(tenantId, flag.Id, flag.Code, value.IsEnabled, value.Reason)).ToListAsync(ct);

    public async Task<TenantFeatureFlagOverrideResponse> SetTenantOverrideAsync(Guid tenantId, Guid flagId,
        TenantFeatureFlagOverrideRequest request, CancellationToken ct)
    {
        if (!await db.Tenants.AnyAsync(x => x.Id == tenantId && !x.IsMaster, ct) || !await db.FeatureFlagDefinitions.AnyAsync(x => x.Id == flagId, ct))
            throw new KeyNotFoundException("Tenant or feature flag not found.");
        var value = await db.TenantFeatureFlagOverrides.IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.FeatureFlagDefinitionId == flagId, ct);
        value ??= new TenantFeatureFlagOverride { TenantId = tenantId, FeatureFlagDefinitionId = flagId };
        value.IsEnabled = request.IsEnabled; value.Reason = request.Reason?.Trim();
        if (value.Id == Guid.Empty) db.TenantFeatureFlagOverrides.Add(value);
        await db.SaveChangesAsync(ct);
        await featureFlags.InvalidateAsync(tenantId);
        var flag = await db.FeatureFlagDefinitions.AsNoTracking().SingleAsync(x => x.Id == flagId, ct);
        return new(tenantId, flagId, flag.Code, value.IsEnabled, value.Reason);
    }

    private async Task InvalidateAssignmentsForPlanAsync(Guid planId, CancellationToken ct)
    {
        var tenantIds = await db.TenantPlans.IgnoreQueryFilters().Where(x => x.PlanId == planId && x.Status == "Active")
            .Select(x => x.TenantId).Distinct().ToListAsync(ct);
        foreach (var tenantId in tenantIds) await featureFlags.InvalidateAsync(tenantId);
    }
}
