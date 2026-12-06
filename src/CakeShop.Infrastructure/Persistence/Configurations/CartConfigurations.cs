using CakeShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CakeShop.Infrastructure.Persistence.Configurations;

public sealed class CartConfiguration : IEntityTypeConfiguration<Cart>
{
    public void Configure(EntityTypeBuilder<Cart> b)
    {
        b.ToTable("Carts", table => table.HasCheckConstraint("CK_Carts_FulfilmentDelivery", "([FulfilmentType] = 'pickup' AND [DeliveryZoneId] IS NULL) OR ([FulfilmentType] = 'delivery' AND [DeliveryZoneId] IS NOT NULL AND [DeliveryAddress] IS NOT NULL)"));
        b.Property(x => x.VisitorTokenHash).HasMaxLength(64);
        b.Property(x => x.FulfilmentType).HasMaxLength(16).IsRequired();
        b.Property(x => x.DeliveryAddress).HasMaxLength(1000);
        b.Property(x => x.CouponCode).HasMaxLength(64);
        b.Property(x => x.CouponBannerText).HasMaxLength(300);
        b.Property(x => x.DiscountTotal).HasPrecision(18, 2);
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasIndex(x => new { x.TenantId, x.CustomerId }).IsUnique().HasFilter("[CustomerId] IS NOT NULL AND [IsDeleted] = 0");
        b.HasIndex(x => new { x.TenantId, x.VisitorTokenHash }).IsUnique().HasFilter("[VisitorTokenHash] IS NOT NULL AND [IsDeleted] = 0");
        b.HasIndex(x => new { x.TenantId, x.ExpiresAtUtc });
        b.HasOne<Branch>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Customer>().WithMany().HasForeignKey(x => new { x.TenantId, x.CustomerId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<DeliveryZone>().WithMany().HasForeignKey(x => new { x.TenantId, x.DeliveryZoneId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Coupon>().WithMany().HasForeignKey(x => new { x.TenantId, x.CouponId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CartItemConfiguration : IEntityTypeConfiguration<CartItem>
{
    public void Configure(EntityTypeBuilder<CartItem> b)
    {
        b.ToTable("CartItems", table => table.HasCheckConstraint("CK_CartItems_Quantity", "[Quantity] > 0"));
        b.Property(x => x.ProductNameSnapshot).HasMaxLength(200).IsRequired();
        b.Property(x => x.ProductSlugSnapshot).HasMaxLength(220).IsRequired();
        b.Property(x => x.OptionValueIdsJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.AddOnIdsJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.MessageOnCake).HasMaxLength(500);
        b.Property(x => x.ReferenceImageUrl).HasMaxLength(2048);
        b.Property(x => x.UnitPrice).HasPrecision(18, 2);
        b.Property(x => x.LineTotal).HasPrecision(18, 2);
        b.HasIndex(x => new { x.TenantId, x.CartId, x.ProductId });
        b.HasOne<Cart>().WithMany().HasForeignKey(x => new { x.TenantId, x.CartId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}
