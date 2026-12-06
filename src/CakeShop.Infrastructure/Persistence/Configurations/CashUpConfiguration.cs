using CakeShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CakeShop.Infrastructure.Persistence.Configurations;

public sealed class CashUpConfiguration : IEntityTypeConfiguration<CashUp>
{
    public void Configure(EntityTypeBuilder<CashUp> b)
    {
        b.ToTable("CashUps", t =>
        {
            t.HasCheckConstraint("CK_CashUps_NonNegativeCountedAmount", "[CountedAmount] >= 0");
            t.HasCheckConstraint("CK_CashUps_Status", "[Status] IN ('Closed','PendingApproval','Approved')");
        });
        b.Ignore(x => x.Variance);
        b.Property(x => x.ExpectedCash).HasPrecision(18, 2);
        b.Property(x => x.CountedAmount).HasPrecision(18, 2);
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.ApprovalNote).HasMaxLength(1000);
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasIndex(x => new { x.TenantId, x.BranchId, x.BusinessDate }).IsUnique();
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Branch>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ClosedByUserId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ApprovedByUserId).OnDelete(DeleteBehavior.NoAction);
    }
}
