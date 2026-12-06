using CakeShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CakeShop.Infrastructure.Persistence.Configurations;

public sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> b)
    {
        b.ToTable("Categories");
        b.Property(x => x.Name).HasMaxLength(160).IsRequired();
        b.Property(x => x.Slug).HasMaxLength(180).IsRequired();
        b.Property(x => x.ImageUrl).HasMaxLength(2048);
        b.Property(x => x.ImageThumbUrl).HasMaxLength(2048);
        b.Property(x => x.ImageLargeUrl).HasMaxLength(2048);
        b.Property(x => x.ImageStorageKey).HasMaxLength(2048);
        b.Property(x => x.SeoTitle).HasMaxLength(180);
        b.Property(x => x.SeoDescription).HasMaxLength(320);
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasIndex(x => new { x.TenantId, x.Slug }).IsUnique().HasFilter("[IsDeleted] = 0");
        b.HasIndex(x => new { x.TenantId, x.ParentCategoryId, x.SortOrder });
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Category>().WithMany().HasForeignKey(x => new { x.TenantId, x.ParentCategoryId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> b)
    {
        b.ToTable("Products");
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Slug).HasMaxLength(200).IsRequired();
        b.Property(x => x.ShortDescription).HasMaxLength(500);
        b.Property(x => x.Description).HasColumnType("nvarchar(max)");
        b.Property(x => x.BasePrice).HasPrecision(18, 2);
        b.Property(x => x.MinimumDepositPercent).HasPrecision(5, 2);
        b.Property(x => x.Sku).HasMaxLength(80);
        b.Property(x => x.AllergenInfo).HasMaxLength(2000);
        b.Property(x => x.SeoTitle).HasMaxLength(180);
        b.Property(x => x.SeoDescription).HasMaxLength(320);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasIndex(x => new { x.TenantId, x.Slug }).IsUnique().HasFilter("[IsDeleted] = 0");
        b.HasIndex(x => new { x.TenantId, x.IsActive, x.BasePrice });
        b.HasIndex(x => new { x.TenantId, x.Sku }).IsUnique().HasFilter("[Sku] IS NOT NULL AND [IsDeleted] = 0");
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Brand>().WithMany().HasForeignKey(x => new { x.TenantId, x.BrandId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ProductImageConfiguration : IEntityTypeConfiguration<ProductImage>
{
    public void Configure(EntityTypeBuilder<ProductImage> b)
    {
        b.ToTable("ProductImages");
        b.Property(x => x.ThumbUrl).HasMaxLength(2048).IsRequired();
        b.Property(x => x.MediumUrl).HasMaxLength(2048).IsRequired();
        b.Property(x => x.LargeUrl).HasMaxLength(2048).IsRequired();
        b.Property(x => x.StorageKey).HasMaxLength(2048).IsRequired();
        b.Property(x => x.AltText).HasMaxLength(300);
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasIndex(x => new { x.TenantId, x.ProductId, x.SortOrder });
        b.HasIndex(x => new { x.TenantId, x.ProductId, x.IsPrimary }).IsUnique().HasFilter("[IsPrimary] = 1 AND [IsDeleted] = 0");
        b.HasOne<Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class ProductCategoryConfiguration : IEntityTypeConfiguration<ProductCategory>
{
    public void Configure(EntityTypeBuilder<ProductCategory> b)
    {
        b.ToTable("ProductCategories");
        b.HasIndex(x => new { x.TenantId, x.ProductId, x.CategoryId }).IsUnique().HasFilter("[IsDeleted] = 0");
        b.HasIndex(x => new { x.TenantId, x.CategoryId, x.ProductId });
        b.HasOne<Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Category>().WithMany().HasForeignKey(x => new { x.TenantId, x.CategoryId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
    }
}
