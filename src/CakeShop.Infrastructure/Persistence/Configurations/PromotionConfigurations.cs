using CakeShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CakeShop.Infrastructure.Persistence.Configurations;

public sealed class CouponConfiguration : IEntityTypeConfiguration<Coupon>
{
    public void Configure(EntityTypeBuilder<Coupon> b)
    {
        b.ToTable("Coupons", t => t.HasCheckConstraint("CK_Coupons_Valid", "[Value] >= 0 AND [MinimumOrder] >= 0 AND [EndsAtUtc] > [StartsAtUtc] AND ([GlobalUsageLimit] IS NULL OR [GlobalUsageLimit] >= 0) AND ([PerCustomerUsageLimit] IS NULL OR [PerCustomerUsageLimit] >= 0)"));
        b.Property(x => x.Code).HasMaxLength(64).IsRequired();
        b.Property(x => x.Name).HasMaxLength(160).IsRequired();
        b.Property(x => x.Type).HasMaxLength(24).IsRequired();
        b.Property(x => x.Value).HasPrecision(18, 2);
        b.Property(x => x.MaximumDiscount).HasPrecision(18, 2);
        b.Property(x => x.MinimumOrder).HasPrecision(18, 2);
        b.Property(x => x.BannerText).HasMaxLength(300);
        b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.IsActive, x.StartsAtUtc, x.EndsAtUtc });
    }
}

public sealed class CouponScopeConfiguration : IEntityTypeConfiguration<CouponScope>
{
    public void Configure(EntityTypeBuilder<CouponScope> b)
    {
        b.ToTable("CouponScopes");
        b.Property(x => x.ScopeType).HasMaxLength(16).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.CouponId, x.ScopeType, x.ScopeId }).IsUnique();
        b.HasOne<Coupon>().WithMany().HasForeignKey(x => new { x.TenantId, x.CouponId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class CouponRedemptionConfiguration : IEntityTypeConfiguration<CouponRedemption>
{
    public void Configure(EntityTypeBuilder<CouponRedemption> b)
    {
        b.ToTable("CouponRedemptions", t => t.HasCheckConstraint("CK_CouponRedemptions_Discount", "[DiscountAmount] >= 0"));
        b.Property(x => x.CodeSnapshot).HasMaxLength(64).IsRequired();
        b.Property(x => x.DiscountAmount).HasPrecision(18, 2);
        b.HasIndex(x => new { x.TenantId, x.CouponId, x.OrderId }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.CouponId, x.CustomerId });
        b.HasOne<Coupon>().WithMany().HasForeignKey(x => new { x.TenantId, x.CouponId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Order>().WithMany().HasForeignKey(x => new { x.TenantId, x.OrderId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Customer>().WithMany().HasForeignKey(x => new { x.TenantId, x.CustomerId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}
