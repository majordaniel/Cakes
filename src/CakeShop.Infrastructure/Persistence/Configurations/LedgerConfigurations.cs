using CakeShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CakeShop.Infrastructure.Persistence.Configurations;

public sealed class LedgerAccountConfiguration : IEntityTypeConfiguration<LedgerAccount>
{
    public void Configure(EntityTypeBuilder<LedgerAccount> b)
    {
        b.ToTable("LedgerAccounts");
        b.Property(x => x.Code).HasMaxLength(40).IsRequired();
        b.Property(x => x.Name).HasMaxLength(160).IsRequired();
        b.Property(x => x.Category).HasMaxLength(40).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class LedgerEntryConfiguration : IEntityTypeConfiguration<LedgerEntry>
{
    public void Configure(EntityTypeBuilder<LedgerEntry> b)
    {
        b.ToTable("LedgerEntries", t =>
        {
            t.HasCheckConstraint("CK_LedgerEntries_OneSidedAmount", "([Debit] >= 0 AND [Credit] = 0) OR ([Credit] >= 0 AND [Debit] = 0)");
            t.HasCheckConstraint("CK_LedgerEntries_PositiveAmount", "[Debit] > 0 OR [Credit] > 0");
        });
        b.Property(x => x.SourceType).HasMaxLength(32).IsRequired();
        b.Property(x => x.PostingKey).HasMaxLength(160).IsRequired();
        b.Property(x => x.PostingLine).IsRequired();
        b.Property(x => x.Memo).HasMaxLength(300).IsRequired();
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        b.Property(x => x.Debit).HasPrecision(18, 2);
        b.Property(x => x.Credit).HasPrecision(18, 2);
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasIndex(x => new { x.TenantId, x.PostingKey, x.PostingLine }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.ReversalOfEntryId }).IsUnique().HasFilter("[ReversalOfEntryId] IS NOT NULL");
        b.HasIndex(x => new { x.TenantId, x.EntryDate, x.BranchId });
        b.HasIndex(x => new { x.TenantId, x.LedgerAccountId, x.EntryDate });
        b.HasIndex(x => new { x.TenantId, x.SourceType, x.SourceId });
        b.HasOne<LedgerAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.LedgerAccountId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Branch>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Order>().WithMany().HasForeignKey(x => new { x.TenantId, x.OrderId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Payment>().WithMany().HasForeignKey(x => new { x.TenantId, x.PaymentId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<RefundRecord>().WithMany().HasForeignKey(x => new { x.TenantId, x.RefundRecordId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<WalletTransaction>().WithMany().HasForeignKey(x => new { x.TenantId, x.WalletTransactionId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<LedgerEntry>().WithMany().HasForeignKey(x => new { x.TenantId, x.ReversalOfEntryId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}
