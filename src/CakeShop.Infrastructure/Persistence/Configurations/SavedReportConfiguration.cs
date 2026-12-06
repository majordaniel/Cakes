using CakeShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CakeShop.Infrastructure.Persistence.Configurations;

public sealed class SavedReportConfiguration : IEntityTypeConfiguration<SavedReport>
{
    public void Configure(EntityTypeBuilder<SavedReport> b)
    {
        b.ToTable("SavedReports");
        b.Property(x => x.ReportType).HasMaxLength(40).IsRequired();
        b.Property(x => x.GroupBy).HasMaxLength(40);
        b.Property(x => x.Metric).HasMaxLength(40);
        b.Property(x => x.Format).HasMaxLength(8).IsRequired();
        b.Property(x => x.Email).HasMaxLength(320).IsRequired();
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.HangfireJobId).HasMaxLength(128);
        b.Property(x => x.LastError).HasMaxLength(1000);
        b.HasIndex(x => new { x.TenantId, x.Status, x.DeliverAtUtc });
        b.HasOne<Branch>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}
