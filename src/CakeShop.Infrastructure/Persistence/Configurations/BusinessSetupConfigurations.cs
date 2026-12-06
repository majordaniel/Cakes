using CakeShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CakeShop.Infrastructure.Persistence.Configurations;

public sealed class BranchConfiguration : IEntityTypeConfiguration<Branch>
{
    public void Configure(EntityTypeBuilder<Branch> b)
    {
        b.ToTable("Branches"); b.Property(x => x.Name).HasMaxLength(160).IsRequired(); b.Property(x => x.Code).HasMaxLength(40).IsRequired();
        b.Property(x => x.Address).HasMaxLength(500); b.Property(x => x.Phone).HasMaxLength(40); b.Property(x => x.Email).HasMaxLength(320);
        b.Property(x => x.Latitude).HasPrecision(9, 6); b.Property(x => x.Longitude).HasPrecision(9, 6);
        b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique().HasFilter("[IsDeleted] = 0");
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class BranchOpeningHoursConfiguration : IEntityTypeConfiguration<BranchOpeningHours>
{
    public void Configure(EntityTypeBuilder<BranchOpeningHours> b)
    {
        b.ToTable("BranchOpeningHours"); b.Property(x => x.DayOfWeek).HasConversion<int>();
        b.HasIndex(x => new { x.TenantId, x.BranchId, x.DayOfWeek }).IsUnique().HasFilter("[IsDeleted] = 0");
        b.HasOne<Branch>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class BranchHolidayConfiguration : IEntityTypeConfiguration<BranchHoliday>
{
    public void Configure(EntityTypeBuilder<BranchHoliday> b)
    {
        b.ToTable("BranchHolidays"); b.Property(x => x.Name).HasMaxLength(160).IsRequired(); b.Property(x => x.Note).HasMaxLength(1000);
        b.HasIndex(x => new { x.TenantId, x.BranchId, x.StartsOn, x.EndsOn });
        b.HasOne<Branch>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class BranchCapacityConfiguration : IEntityTypeConfiguration<BranchCapacity>
{
    public void Configure(EntityTypeBuilder<BranchCapacity> b)
    {
        b.ToTable("BranchCapacity", table => table.HasCheckConstraint("CK_BranchCapacity_OneSchedule", "([CapacityDate] IS NOT NULL AND [DefaultDayOfWeek] IS NULL) OR ([CapacityDate] IS NULL AND [DefaultDayOfWeek] IS NOT NULL)"));
        b.Property(x => x.DefaultDayOfWeek).HasConversion<int?>();
        b.HasIndex(x => new { x.TenantId, x.BranchId, x.CapacityDate }).IsUnique().HasFilter("[CapacityDate] IS NOT NULL AND [IsDeleted] = 0");
        b.HasIndex(x => new { x.TenantId, x.BranchId, x.DefaultDayOfWeek }).IsUnique().HasFilter("[DefaultDayOfWeek] IS NOT NULL AND [IsDeleted] = 0");
        b.HasOne<Branch>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class DeliveryZoneConfiguration : IEntityTypeConfiguration<DeliveryZone>
{
    public void Configure(EntityTypeBuilder<DeliveryZone> b)
    {
        b.ToTable("DeliveryZones"); b.Property(x => x.Name).HasMaxLength(160).IsRequired(); b.Property(x => x.Code).HasMaxLength(40).IsRequired();
        b.Property(x => x.Fee).HasPrecision(18, 2); b.Property(x => x.FreeAbove).HasPrecision(18, 2); b.Property(x => x.MinOrder).HasPrecision(18, 2);
        b.Property(x => x.AreasJson).HasColumnType("nvarchar(max)");
        b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique().HasFilter("[IsDeleted] = 0");
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class BranchDeliveryZoneConfiguration : IEntityTypeConfiguration<BranchDeliveryZone>
{
    public void Configure(EntityTypeBuilder<BranchDeliveryZone> b)
    {
        b.ToTable("BranchDeliveryZones");
        b.HasIndex(x => new { x.TenantId, x.BranchId, x.DeliveryZoneId }).IsUnique().HasFilter("[IsDeleted] = 0");
        b.HasOne<Branch>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<DeliveryZone>().WithMany().HasForeignKey(x => new { x.TenantId, x.DeliveryZoneId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class TimeSlotConfiguration : IEntityTypeConfiguration<TimeSlot>
{
    public void Configure(EntityTypeBuilder<TimeSlot> b)
    {
        b.ToTable("TimeSlots"); b.Property(x => x.DayOfWeek).HasConversion<int?>();
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasIndex(x => new { x.TenantId, x.BranchId, x.DayOfWeek, x.StartsAt, x.EndsAt }).IsUnique().HasFilter("[IsDeleted] = 0");
        b.HasOne<Branch>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class BrandConfiguration : IEntityTypeConfiguration<Brand>
{
    public void Configure(EntityTypeBuilder<Brand> b)
    {
        b.ToTable("Brands"); b.Property(x => x.Name).HasMaxLength(160).IsRequired(); b.Property(x => x.Slug).HasMaxLength(180).IsRequired();
        b.Property(x => x.Description).HasMaxLength(2000); b.Property(x => x.LogoUrl).HasMaxLength(2048);
        b.HasIndex(x => new { x.TenantId, x.Slug }).IsUnique().HasFilter("[IsDeleted] = 0");
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasOne<Brand>().WithMany().HasForeignKey(x => new { x.TenantId, x.ParentBrandId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
    }
}
