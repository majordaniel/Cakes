using CakeShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CakeShop.Infrastructure.Persistence.Configurations;

public sealed class PlanConfiguration : IEntityTypeConfiguration<Plan>
{
    public void Configure(EntityTypeBuilder<Plan> builder)
    {
        builder.ToTable("Plans");
        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.FeatureSetJson).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(x => x.Status).HasMaxLength(30).IsRequired();
        builder.HasIndex(x => x.Name).IsUnique();
    }
}

public sealed class TenantPlanConfiguration : IEntityTypeConfiguration<TenantPlan>
{
    public void Configure(EntityTypeBuilder<TenantPlan> builder)
    {
        builder.ToTable("TenantPlans");
        builder.Property(x => x.Status).HasMaxLength(30).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.PlanId }).IsUnique();
        builder.HasOne<Plan>().WithMany().HasForeignKey(x => x.PlanId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class FeatureFlagDefinitionConfiguration : IEntityTypeConfiguration<FeatureFlagDefinition>
{
    public void Configure(EntityTypeBuilder<FeatureFlagDefinition> builder)
    {
        builder.ToTable("FeatureFlagDefinitions");
        builder.Property(x => x.Code).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.HasIndex(x => x.Code).IsUnique();
    }
}

public sealed class PlanFeatureFlagConfiguration : IEntityTypeConfiguration<PlanFeatureFlag>
{
    public void Configure(EntityTypeBuilder<PlanFeatureFlag> builder)
    {
        builder.ToTable("PlanFeatureFlags");
        builder.HasIndex(x => new { x.PlanId, x.FeatureFlagDefinitionId }).IsUnique();
        builder.HasOne<Plan>().WithMany().HasForeignKey(x => x.PlanId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<FeatureFlagDefinition>().WithMany().HasForeignKey(x => x.FeatureFlagDefinitionId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class TenantFeatureFlagOverrideConfiguration : IEntityTypeConfiguration<TenantFeatureFlagOverride>
{
    public void Configure(EntityTypeBuilder<TenantFeatureFlagOverride> builder)
    {
        builder.ToTable("TenantFeatureFlagOverrides");
        builder.Property(x => x.Reason).HasMaxLength(500);
        builder.HasIndex(x => new { x.TenantId, x.FeatureFlagDefinitionId }).IsUnique();
        builder.HasOne<FeatureFlagDefinition>().WithMany().HasForeignKey(x => x.FeatureFlagDefinitionId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.NoAction);
    }
}
