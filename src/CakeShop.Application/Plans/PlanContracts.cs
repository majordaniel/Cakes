namespace CakeShop.Application.Plans;

public sealed record PlanResponse(Guid Id, string Name, string? Description, int MaxBranches, int MaxStaffUsers,
    int MaxProducts, string FeatureSetJson, string Status);

public sealed record PlanRequest(string Name, string? Description, int MaxBranches, int MaxStaffUsers,
    int MaxProducts, string? FeatureSetJson, string Status);

public sealed record FeatureFlagResponse(Guid Id, string Code, string Name, string? Description,
    bool DefaultValue, bool IsActive);

public sealed record FeatureFlagRequest(string Code, string Name, string? Description, bool DefaultValue, bool IsActive);

public sealed record PlanFeatureFlagResponse(Guid PlanId, Guid FeatureFlagDefinitionId, bool IsEnabled);

public sealed record PlanFeatureFlagValueResponse(Guid PlanId, Guid FeatureFlagDefinitionId, string Code, bool IsEnabled);

public sealed record PlanFeatureFlagRequest(bool IsEnabled);

public sealed record TenantPlanResponse(Guid TenantId, Guid? PlanId, string? PlanName, string? Status);

public sealed record AssignTenantPlanRequest(Guid PlanId);

public sealed record TenantFeatureFlagOverrideResponse(Guid TenantId, Guid FeatureFlagDefinitionId,
    string Code, bool IsEnabled, string? Reason);

public sealed record TenantFeatureFlagOverrideRequest(bool IsEnabled, string? Reason);

public sealed record EffectiveFeatureFlag(string Code, bool IsEnabled, bool DefaultValue, bool? PlanValue,
    bool? TenantOverride);
