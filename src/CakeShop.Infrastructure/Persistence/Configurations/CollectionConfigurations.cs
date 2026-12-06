using CakeShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CakeShop.Infrastructure.Persistence.Configurations;

public sealed class CollectionRecordConfiguration : IEntityTypeConfiguration<CollectionRecord>
{
    public void Configure(EntityTypeBuilder<CollectionRecord> b)
    {
        b.ToTable("CollectionRecords");
        b.Property(x => x.Outcome).HasConversion<string>().HasMaxLength(16).IsRequired();
        b.Property(x => x.ChecklistJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.Reason).HasMaxLength(1000);
        b.Property(x => x.PickupCodeHash).HasMaxLength(64);
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasIndex(x => new { x.TenantId, x.OrderId, x.CheckedAtUtc });
        b.HasIndex(x => new { x.TenantId, x.PickupCodeHash }).IsUnique().HasFilter("[PickupCodeHash] IS NOT NULL");
        b.HasOne<Order>().WithMany().HasForeignKey(x => new { x.TenantId, x.OrderId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Branch>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CollectionSlipPrintLogConfiguration : IEntityTypeConfiguration<CollectionSlipPrintLog>
{
    public void Configure(EntityTypeBuilder<CollectionSlipPrintLog> b)
    {
        b.ToTable("CollectionSlipPrintLogs");
        b.Property(x => x.Format).HasMaxLength(16).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.OrderId, x.PrintedAtUtc });
        b.HasOne<CollectionRecord>().WithMany().HasForeignKey(x => new { x.TenantId, x.CollectionRecordId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Order>().WithMany().HasForeignKey(x => new { x.TenantId, x.OrderId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<Branch>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}
