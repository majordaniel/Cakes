using Microsoft.EntityFrameworkCore;

#nullable disable

namespace CakeShop.Infrastructure.Persistence.Migrations;

internal static class TenantFoundationModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        modelBuilder.HasAnnotation("ProductVersion", "8.0.22");
        modelBuilder.Entity("CakeShop.Domain.Entities.Tenant", b =>
        {
            b.Property<Guid>("Id").ValueGeneratedOnAdd().HasColumnType("uniqueidentifier");
            b.Property<DateTime>("CreatedAt").HasColumnType("datetime2");
            b.Property<string>("CreatedBy").HasMaxLength(200).HasColumnType("nvarchar(200)");
            b.Property<DateTime?>("DeletedAt").HasColumnType("datetime2");
            b.Property<bool>("IsDeleted").HasColumnType("bit");
            b.Property<string>("Name").IsRequired().HasMaxLength(200).HasColumnType("nvarchar(200)");
            b.Property<string>("Slug").IsRequired().HasMaxLength(100).HasColumnType("nvarchar(100)");
            b.Property<string>("Status").IsRequired().HasMaxLength(30).HasColumnType("nvarchar(30)");
            b.Property<string>("TimeZone").IsRequired().HasMaxLength(100).HasColumnType("nvarchar(100)");
            b.Property<DateTime?>("UpdatedAt").HasColumnType("datetime2");
            b.Property<string>("UpdatedBy").HasMaxLength(200).HasColumnType("nvarchar(200)");
            b.Property<string>("Currency").IsRequired().HasMaxLength(3).HasColumnType("nvarchar(3)");
            b.HasKey("Id");
            b.HasIndex("Slug").IsUnique();
            b.ToTable("Tenants");
        });
        modelBuilder.Entity("CakeShop.Domain.Entities.TenantDomain", b =>
        {
            b.Property<Guid>("Id").ValueGeneratedOnAdd().HasColumnType("uniqueidentifier");
            b.Property<DateTime>("CreatedAt").HasColumnType("datetime2");
            b.Property<string>("CreatedBy").HasMaxLength(200).HasColumnType("nvarchar(200)");
            b.Property<DateTime?>("DeletedAt").HasColumnType("datetime2");
            b.Property<string>("Host").IsRequired().HasMaxLength(253).HasColumnType("nvarchar(253)");
            b.Property<bool>("IsDeleted").HasColumnType("bit");
            b.Property<bool>("IsPrimary").HasColumnType("bit");
            b.Property<bool>("IsVerified").HasColumnType("bit");
            b.Property<string>("SslStatus").IsRequired().HasMaxLength(30).HasColumnType("nvarchar(30)");
            b.Property<Guid>("TenantId").HasColumnType("uniqueidentifier");
            b.Property<DateTime?>("UpdatedAt").HasColumnType("datetime2");
            b.Property<string>("UpdatedBy").HasMaxLength(200).HasColumnType("nvarchar(200)");
            b.HasKey("Id");
            b.HasIndex("Host").IsUnique().HasFilter("[IsDeleted] = 0");
            b.HasIndex("TenantId", "IsPrimary");
            b.ToTable("TenantDomains");
        });
        modelBuilder.Entity("CakeShop.Domain.Entities.TenantSetting", b =>
        {
            b.Property<Guid>("Id").ValueGeneratedOnAdd().HasColumnType("uniqueidentifier");
            b.Property<DateTime>("CreatedAt").HasColumnType("datetime2");
            b.Property<string>("CreatedBy").HasMaxLength(200).HasColumnType("nvarchar(200)");
            b.Property<DateTime?>("DeletedAt").HasColumnType("datetime2");
            b.Property<bool>("IsDeleted").HasColumnType("bit");
            b.Property<string>("Key").IsRequired().HasMaxLength(150).HasColumnType("nvarchar(150)");
            b.Property<Guid>("TenantId").HasColumnType("uniqueidentifier");
            b.Property<DateTime?>("UpdatedAt").HasColumnType("datetime2");
            b.Property<string>("UpdatedBy").HasMaxLength(200).HasColumnType("nvarchar(200)");
            b.Property<string>("Value").IsRequired().HasColumnType("nvarchar(max)");
            b.HasKey("Id");
            b.HasIndex("TenantId", "Key").IsUnique();
            b.ToTable("TenantSettings");
        });
        modelBuilder.Entity("CakeShop.Domain.Entities.TenantTheme", b =>
        {
            b.Property<Guid>("Id").ValueGeneratedOnAdd().HasColumnType("uniqueidentifier");
            b.Property<string>("BodyFont").HasMaxLength(100).HasColumnType("nvarchar(100)");
            b.Property<string>("ContactEmail").HasMaxLength(320).HasColumnType("nvarchar(320)");
            b.Property<string>("ContactPhone").HasMaxLength(40).HasColumnType("nvarchar(40)");
            b.Property<DateTime>("CreatedAt").HasColumnType("datetime2");
            b.Property<string>("CreatedBy").HasMaxLength(200).HasColumnType("nvarchar(200)");
            b.Property<DateTime?>("DeletedAt").HasColumnType("datetime2");
            b.Property<string>("FaviconUrl").HasMaxLength(2048).HasColumnType("nvarchar(2048)");
            b.Property<string>("HeadingFont").HasMaxLength(100).HasColumnType("nvarchar(100)");
            b.Property<bool>("IsDeleted").HasColumnType("bit");
            b.Property<string>("LogoUrl").HasMaxLength(2048).HasColumnType("nvarchar(2048)");
            b.Property<string>("PrimaryColor").IsRequired().HasMaxLength(20).HasColumnType("nvarchar(20)");
            b.Property<string>("SecondaryColor").IsRequired().HasMaxLength(20).HasColumnType("nvarchar(20)");
            b.Property<string>("SeoDescription").HasMaxLength(1000).HasColumnType("nvarchar(1000)");
            b.Property<string>("SeoTitle").HasMaxLength(250).HasColumnType("nvarchar(250)");
            b.Property<string>("SocialLinksJson").HasColumnType("nvarchar(max)");
            b.Property<Guid>("TenantId").HasColumnType("uniqueidentifier");
            b.Property<DateTime?>("UpdatedAt").HasColumnType("datetime2");
            b.Property<string>("UpdatedBy").HasMaxLength(200).HasColumnType("nvarchar(200)");
            b.HasKey("Id");
            b.HasIndex("TenantId").IsUnique();
            b.ToTable("TenantThemes");
        });
        modelBuilder.Entity("CakeShop.Domain.Entities.TenantDomain", b => b.HasOne("CakeShop.Domain.Entities.Tenant", null).WithMany().HasForeignKey("TenantId").OnDelete(DeleteBehavior.Restrict).IsRequired());
        modelBuilder.Entity("CakeShop.Domain.Entities.TenantSetting", b => b.HasOne("CakeShop.Domain.Entities.Tenant", null).WithMany().HasForeignKey("TenantId").OnDelete(DeleteBehavior.Restrict).IsRequired());
        modelBuilder.Entity("CakeShop.Domain.Entities.TenantTheme", b => b.HasOne("CakeShop.Domain.Entities.Tenant", null).WithMany().HasForeignKey("TenantId").OnDelete(DeleteBehavior.Restrict).IsRequired());
    }
}
