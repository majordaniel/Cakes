using CakeShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CakeShop.Infrastructure.Persistence.Configurations;

public sealed class TenantThemeConfiguration : IEntityTypeConfiguration<TenantTheme>
{
    public void Configure(EntityTypeBuilder<TenantTheme> builder)
    {
        builder.ToTable("TenantThemes");
        builder.Property(x => x.PrimaryColor).HasMaxLength(20).IsRequired();
        builder.Property(x => x.SecondaryColor).HasMaxLength(20).IsRequired();
        builder.Property(x => x.LogoUrl).HasMaxLength(2048);
        builder.Property(x => x.FaviconUrl).HasMaxLength(2048);
        builder.Property(x => x.HeadingFont).HasMaxLength(100);
        builder.Property(x => x.BodyFont).HasMaxLength(100);
        builder.Property(x => x.SeoTitle).HasMaxLength(250);
        builder.Property(x => x.SeoDescription).HasMaxLength(1000);
        builder.Property(x => x.ContactEmail).HasMaxLength(320);
        builder.Property(x => x.ContactPhone).HasMaxLength(40);
        builder.Property(x => x.SocialLinksJson).HasColumnType("nvarchar(max)");
        builder.HasIndex(x => x.TenantId).IsUnique();
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
    }
}
