using CakeShop.Domain.Common;

namespace CakeShop.Domain.Entities;

public sealed class Plan : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int MaxBranches { get; set; }
    public int MaxStaffUsers { get; set; }
    public int MaxProducts { get; set; }
    public string FeatureSetJson { get; set; } = "{}";
    public string Status { get; set; } = "Active";
}

public sealed class TenantPlan : TenantEntity
{
    public Guid PlanId { get; set; }
    public string Status { get; set; } = "Active";
    public DateTime AssignedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class FeatureFlagDefinition : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool DefaultValue { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class PlanFeatureFlag : BaseEntity
{
    public Guid PlanId { get; set; }
    public Guid FeatureFlagDefinitionId { get; set; }
    public bool IsEnabled { get; set; }
}

public sealed class TenantFeatureFlagOverride : TenantEntity
{
    public Guid FeatureFlagDefinitionId { get; set; }
    public bool IsEnabled { get; set; }
    public string? Reason { get; set; }
}
