using CakeShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CakeShop.Infrastructure.Persistence.Configurations;

public sealed class DeliveryConfiguration : IEntityTypeConfiguration<Delivery>
{
    public void Configure(EntityTypeBuilder<Delivery> b)
    {
        b.ToTable("Deliveries");
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
        b.Property(x => x.DeliveryOtpHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.ProofType).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.ProofUrl).HasMaxLength(2048);
        b.Property(x => x.FailureReason).HasMaxLength(1000);
        b.Property(x => x.RescheduleReason).HasMaxLength(1000);
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasIndex(x => new { x.TenantId, x.OrderId }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.BranchId, x.ScheduledAtUtc, x.Status });
        b.HasIndex(x => new { x.TenantId, x.RiderUserId, x.Status, x.ScheduledAtUtc });
        b.HasOne<Order>().WithMany().HasForeignKey(x => new { x.TenantId, x.OrderId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Branch>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<DeliveryZone>().WithMany().HasForeignKey(x => new { x.TenantId, x.ZoneId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class DeliveryStatusHistoryConfiguration : IEntityTypeConfiguration<DeliveryStatusHistory>
{
    public void Configure(EntityTypeBuilder<DeliveryStatusHistory> b)
    {
        b.ToTable("DeliveryStatusHistory");
        b.Property(x => x.PreviousStatus).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.NewStatus).HasConversion<string>().HasMaxLength(24).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(1000);
        b.HasIndex(x => new { x.TenantId, x.DeliveryId, x.ChangedAtUtc });
        b.HasOne<Delivery>().WithMany().HasForeignKey(x => new { x.TenantId, x.DeliveryId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
    }
}
