using CakeShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CakeShop.Infrastructure.Persistence.Configurations;

public sealed class RefundRecordConfiguration : IEntityTypeConfiguration<RefundRecord>
{
    public void Configure(EntityTypeBuilder<RefundRecord> b)
    {
        b.ToTable("RefundRecords", t => t.HasCheckConstraint("CK_RefundRecords_Amount", "[Amount] >= 0"));
        b.Property(x => x.Amount).HasPrecision(18, 2);
        b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        b.Property(x => x.Destination).HasMaxLength(32).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.ReviewNote).HasMaxLength(1000);
        b.Property(x => x.IdempotencyKey).HasMaxLength(128).IsRequired();
        b.Property(x => x.RequestHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.DecisionIdempotencyKey).HasMaxLength(128);
        b.Property(x => x.ExecutionIdempotencyKey).HasMaxLength(128);
        b.Property(x => x.ExecutionMethod).HasMaxLength(32);
        b.Property(x => x.ExecutionReference).HasMaxLength(160);
        b.Property(x => x.FailureReason).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasIndex(x => new { x.TenantId, x.OrderId, x.CreatedAt });
        b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique().HasFilter("[IdempotencyKey] <> ''");
        b.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAt });
        b.HasOne<Order>().WithMany().HasForeignKey(x => new { x.TenantId, x.OrderId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Payment>().WithMany().HasForeignKey(x => new { x.TenantId, x.PaymentId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}
