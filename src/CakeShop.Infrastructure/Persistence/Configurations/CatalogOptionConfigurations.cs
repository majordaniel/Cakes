using CakeShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CakeShop.Infrastructure.Persistence.Configurations;

public sealed class OptionGroupConfiguration : IEntityTypeConfiguration<OptionGroup>
{
    public void Configure(EntityTypeBuilder<OptionGroup> b)
    {
        b.ToTable("OptionGroups");
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.Property(x => x.SelectionType).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.DisplayStyle).HasConversion<string>().HasMaxLength(20);
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasIndex(x => new { x.TenantId, x.ProductId, x.Name }).IsUnique().HasFilter("[IsDeleted] = 0");
        b.HasIndex(x => new { x.TenantId, x.ProductId, x.SortOrder });
        b.HasOne<Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class OptionValueConfiguration : IEntityTypeConfiguration<OptionValue>
{
    public void Configure(EntityTypeBuilder<OptionValue> b)
    {
        b.ToTable("OptionValues", table => table.HasCheckConstraint("CK_OptionValues_ExclusivePrice",
            "[PriceDelta] IS NULL OR [AbsolutePrice] IS NULL"));
        b.Property(x => x.Label).HasMaxLength(160).IsRequired();
        b.Property(x => x.ColourHex).HasMaxLength(7);
        b.Property(x => x.SwatchImageUrl).HasMaxLength(2048);
        b.Property(x => x.PriceDelta).HasPrecision(18, 2);
        b.Property(x => x.AbsolutePrice).HasPrecision(18, 2);
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasIndex(x => new { x.TenantId, x.OptionGroupId, x.Label }).IsUnique().HasFilter("[IsDeleted] = 0");
        b.HasIndex(x => new { x.TenantId, x.OptionGroupId, x.SortOrder });
        b.HasIndex(x => new { x.TenantId, x.OptionGroupId, x.IsDefault }).IsUnique().HasFilter("[IsDefault] = 1 AND [IsDeleted] = 0");
        b.HasOne<OptionGroup>().WithMany().HasForeignKey(x => new { x.TenantId, x.OptionGroupId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<ProductImage>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductImageId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class OptionValueBranchConfiguration : IEntityTypeConfiguration<OptionValueBranch>
{
    public void Configure(EntityTypeBuilder<OptionValueBranch> b)
    {
        b.ToTable("OptionValueBranches");
        b.HasIndex(x => new { x.TenantId, x.OptionValueId, x.BranchId }).IsUnique().HasFilter("[IsDeleted] = 0");
        b.HasIndex(x => new { x.TenantId, x.BranchId, x.OptionValueId });
        b.HasOne<OptionValue>().WithMany().HasForeignKey(x => new { x.TenantId, x.OptionValueId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Branch>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class AddOnConfiguration : IEntityTypeConfiguration<AddOn>
{
    public void Configure(EntityTypeBuilder<AddOn> b)
    {
        b.ToTable("AddOns");
        b.Property(x => x.Name).HasMaxLength(160).IsRequired();
        b.Property(x => x.Description).HasMaxLength(1000);
        b.Property(x => x.Price).HasPrecision(18, 2);
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasIndex(x => new { x.TenantId, x.Name }).IsUnique().HasFilter("[IsDeleted] = 0");
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ProductAddOnConfiguration : IEntityTypeConfiguration<ProductAddOn>
{
    public void Configure(EntityTypeBuilder<ProductAddOn> b)
    {
        b.ToTable("ProductAddOns");
        b.Property(x => x.PriceOverride).HasPrecision(18, 2);
        b.HasIndex(x => new { x.TenantId, x.ProductId, x.AddOnId }).IsUnique().HasFilter("[IsDeleted] = 0");
        b.HasIndex(x => new { x.TenantId, x.AddOnId, x.ProductId });
        b.HasOne<Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<AddOn>().WithMany().HasForeignKey(x => new { x.TenantId, x.AddOnId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class BranchProductConfiguration : IEntityTypeConfiguration<BranchProduct>
{
    public void Configure(EntityTypeBuilder<BranchProduct> b)
    {
        b.ToTable("BranchProducts");
        b.Property(x => x.PriceOverride).HasPrecision(18, 2);
        b.HasIndex(x => new { x.TenantId, x.BranchId, x.ProductId }).IsUnique().HasFilter("[IsDeleted] = 0");
        b.HasIndex(x => new { x.TenantId, x.BranchId, x.IsAvailable, x.ProductId });
        b.HasOne<Branch>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
    }
}
