using CakeShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CakeShop.Infrastructure.Persistence.Configurations;

public sealed class FinancePeriodConfiguration : IEntityTypeConfiguration<FinancePeriod>
{
    public void Configure(EntityTypeBuilder<FinancePeriod> b)
    {
        b.ToTable("FinancePeriods");
        b.Property(x => x.ReopenReason).HasMaxLength(300);
        b.HasIndex(x => new { x.TenantId, x.StartDate, x.EndDate });
        b.HasIndex(x => new { x.TenantId, x.IsLocked, x.StartDate, x.EndDate });
    }
}

public sealed class BankStatementImportConfiguration : IEntityTypeConfiguration<BankStatementImport>
{
    public void Configure(EntityTypeBuilder<BankStatementImport> b)
    {
        b.ToTable("BankStatementImports");
        b.Property(x => x.Kind).HasMaxLength(16).IsRequired();
        b.Property(x => x.FileName).HasMaxLength(255).IsRequired();
        b.Property(x => x.FileHash).HasMaxLength(64).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.FileHash }).IsUnique();
    }
}

public sealed class BankStatementLineConfiguration : IEntityTypeConfiguration<BankStatementLine>
{
    public void Configure(EntityTypeBuilder<BankStatementLine> b)
    {
        b.ToTable("BankStatementLines");
        b.Property(x => x.Amount).HasPrecision(18, 2);
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        b.Property(x => x.Reference).HasMaxLength(160).IsRequired();
        b.Property(x => x.Description).HasMaxLength(500).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.ImportId, x.StatementDate });
        b.HasOne<BankStatementImport>().WithMany(x => x.Lines).HasForeignKey(x => new { x.TenantId, x.ImportId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Payment>().WithMany().HasForeignKey(x => new { x.TenantId, x.MatchedPaymentId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<LedgerEntry>().WithMany().HasForeignKey(x => new { x.TenantId, x.MatchedLedgerEntryId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}
