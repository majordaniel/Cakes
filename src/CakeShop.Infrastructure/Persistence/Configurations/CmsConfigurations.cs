using CakeShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CakeShop.Infrastructure.Persistence.Configurations;

public sealed class CmsBannerConfiguration : IEntityTypeConfiguration<CmsBanner>
{
    public void Configure(EntityTypeBuilder<CmsBanner> b)
    {
        b.ToTable("Banners"); b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Subtitle).HasMaxLength(500); b.Property(x => x.ImageUrl).HasMaxLength(1000).IsRequired();
        b.Property(x => x.LinkUrl).HasMaxLength(1000); b.Property(x => x.Position).HasMaxLength(32).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.Position, x.SortOrder });
        b.HasIndex(x => new { x.TenantId, x.IsPublished, x.PublishAtUtc, x.UnpublishAtUtc });
    }
}

public sealed class CmsPageConfiguration : IEntityTypeConfiguration<CmsPage>
{
    public void Configure(EntityTypeBuilder<CmsPage> b)
    {
        b.ToTable("CmsPages"); b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Slug).HasMaxLength(180).IsRequired(); b.Property(x => x.Summary).HasMaxLength(1000);
        b.Property(x => x.BodyHtml).IsRequired(); b.Property(x => x.SeoTitle).HasMaxLength(200); b.Property(x => x.SeoDescription).HasMaxLength(500);
        b.HasIndex(x => new { x.TenantId, x.Slug }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.IsPublished, x.PublishAtUtc, x.UnpublishAtUtc });
    }
}

public sealed class CmsFaqConfiguration : IEntityTypeConfiguration<CmsFaq>
{
    public void Configure(EntityTypeBuilder<CmsFaq> b)
    {
        b.ToTable("Faqs"); b.Property(x => x.Question).HasMaxLength(500).IsRequired();
        b.Property(x => x.AnswerHtml).IsRequired(); b.HasIndex(x => new { x.TenantId, x.SortOrder });
    }
}

public sealed class CmsBlogPostConfiguration : IEntityTypeConfiguration<CmsBlogPost>
{
    public void Configure(EntityTypeBuilder<CmsBlogPost> b)
    {
        b.ToTable("BlogPosts"); b.Property(x => x.Title).HasMaxLength(240).IsRequired();
        b.Property(x => x.Slug).HasMaxLength(180).IsRequired(); b.Property(x => x.Summary).HasMaxLength(1200);
        b.Property(x => x.BodyHtml).IsRequired(); b.Property(x => x.CoverImageUrl).HasMaxLength(1000);
        b.Property(x => x.AuthorName).HasMaxLength(160); b.Property(x => x.SeoTitle).HasMaxLength(200);
        b.Property(x => x.SeoDescription).HasMaxLength(500); b.HasIndex(x => new { x.TenantId, x.Slug }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.IsPublished, x.PublishAtUtc, x.UnpublishAtUtc });
    }
}

public sealed class CmsMenuConfiguration : IEntityTypeConfiguration<CmsMenu>
{
    public void Configure(EntityTypeBuilder<CmsMenu> b)
    {
        b.ToTable("CmsMenus"); b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.Property(x => x.Location).HasMaxLength(32).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.Location }).IsUnique();
        b.HasMany(x => x.Items).WithOne().HasForeignKey(x => new { x.TenantId, x.MenuId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class CmsMenuItemConfiguration : IEntityTypeConfiguration<CmsMenuItem>
{
    public void Configure(EntityTypeBuilder<CmsMenuItem> b)
    {
        b.ToTable("CmsMenuItems"); b.Property(x => x.Label).HasMaxLength(160).IsRequired();
        b.Property(x => x.Url).HasMaxLength(1000).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.MenuId, x.SortOrder });
        b.HasIndex(x => new { x.TenantId, x.MenuId, x.ParentItemId, x.SortOrder });
    }
}

public sealed class CmsFeaturedItemConfiguration : IEntityTypeConfiguration<CmsFeaturedItem>
{
    public void Configure(EntityTypeBuilder<CmsFeaturedItem> b)
    {
        b.ToTable("CmsFeaturedItems"); b.Property(x => x.Kind).HasMaxLength(16).IsRequired();
        b.Property(x => x.Label).HasMaxLength(160); b.HasIndex(x => new { x.TenantId, x.Kind, x.SortOrder });
        b.HasIndex(x => new { x.TenantId, x.IsActive, x.StartsAtUtc, x.EndsAtUtc });
    }
}

public sealed class CmsSiteSettingsConfiguration : IEntityTypeConfiguration<CmsSiteSettings>
{
    public void Configure(EntityTypeBuilder<CmsSiteSettings> b)
    {
        b.ToTable("CmsSiteSettings"); b.Property(x => x.SocialLinksJson).IsRequired();
        b.Property(x => x.ContactEmail).HasMaxLength(320); b.Property(x => x.ContactPhone).HasMaxLength(40);
        b.Property(x => x.ContactAddress).HasMaxLength(500); b.HasIndex(x => x.TenantId).IsUnique();
    }
}
