using CakeShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CakeShop.Infrastructure.Persistence.Configurations;

public sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> b)
    {
        b.ToTable("Payments", t => t.HasCheckConstraint("CK_Payments_PositiveAmount", "[Amount] > 0"));
        b.Property(x => x.Method).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.Provider).HasMaxLength(32).IsRequired();
        b.Property(x => x.Reference).HasMaxLength(160).IsRequired();
        b.Property(x => x.PayerReference).HasMaxLength(160);
        b.Property(x => x.IdempotencyKey).HasMaxLength(128).IsRequired();
        b.Property(x => x.IdempotencyScopeHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.RequestHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.Amount).HasPrecision(18, 2);
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.PaymentUrl).HasMaxLength(2048);
        b.Property(x => x.AccessCode).HasMaxLength(200);
        b.Property(x => x.ProofUrl).HasMaxLength(2048);
        b.Property(x => x.FailureReason).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasIndex(x => new { x.TenantId, x.Provider, x.Reference }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.IdempotencyScopeHash, x.IdempotencyKey }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.OrderId, x.Status, x.CreatedAt });
        b.HasIndex(x => new { x.TenantId, x.CustomerId, x.CreatedAt });
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Order>().WithMany().HasForeignKey(x => new { x.TenantId, x.OrderId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Customer>().WithMany().HasForeignKey(x => new { x.TenantId, x.CustomerId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ReceivedByUserId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ConfirmedByUserId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ReviewedByUserId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class PaymentTransactionConfiguration : IEntityTypeConfiguration<PaymentTransaction>
{
    public void Configure(EntityTypeBuilder<PaymentTransaction> b)
    {
        b.ToTable("PaymentTransactions");
        b.Property(x => x.Provider).HasMaxLength(32).IsRequired();
        b.Property(x => x.IdempotencyKey).HasMaxLength(200).IsRequired();
        b.Property(x => x.EventType).HasMaxLength(100).IsRequired();
        b.Property(x => x.ProviderReference).HasMaxLength(160);
        b.Property(x => x.Amount).HasPrecision(18, 2);
        b.Property(x => x.Currency).HasMaxLength(3);
        b.Property(x => x.RawPayload).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.State).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.ResultCode).HasMaxLength(100);
        b.HasIndex(x => new { x.TenantId, x.Provider, x.IdempotencyKey }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.PaymentId, x.ReceivedAtUtc });
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Payment>().WithMany().HasForeignKey(x => new { x.TenantId, x.PaymentId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ReceiptConfiguration : IEntityTypeConfiguration<Receipt>
{
    public void Configure(EntityTypeBuilder<Receipt> b)
    {
        b.ToTable("Receipts");
        b.Property(x => x.ReceiptNumber).HasMaxLength(80).IsRequired();
        b.Property(x => x.OrderNumberSnapshot).HasMaxLength(40).IsRequired();
        b.Property(x => x.CustomerNameSnapshot).HasMaxLength(200).IsRequired();
        b.Property(x => x.Amount).HasPrecision(18, 2);
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        b.Property(x => x.PaymentMethodSnapshot).HasMaxLength(24).IsRequired();
        b.Property(x => x.PaymentReferenceSnapshot).HasMaxLength(160).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.PaymentId }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.ReceiptNumber }).IsUnique();
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Payment>().WithMany().HasForeignKey(x => new { x.TenantId, x.PaymentId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Order>().WithMany().HasForeignKey(x => new { x.TenantId, x.OrderId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> b)
    {
        b.ToTable("Invoices");
        b.Property(x => x.InvoiceNumber).HasMaxLength(80).IsRequired();
        b.Property(x => x.OrderNumberSnapshot).HasMaxLength(40).IsRequired();
        b.Property(x => x.Subtotal).HasPrecision(18, 2);
        b.Property(x => x.DiscountTotal).HasPrecision(18, 2);
        b.Property(x => x.CouponCodeSnapshot).HasMaxLength(64);
        b.Property(x => x.DeliveryFee).HasPrecision(18, 2);
        b.Property(x => x.TaxTotal).HasPrecision(18, 2);
        b.Property(x => x.GrandTotal).HasPrecision(18, 2);
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.OrderId }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.InvoiceNumber }).IsUnique();
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Order>().WithMany().HasForeignKey(x => new { x.TenantId, x.OrderId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class BankAccountConfiguration : IEntityTypeConfiguration<BankAccount>
{
    public void Configure(EntityTypeBuilder<BankAccount> b)
    {
        b.ToTable("BankAccounts");
        b.Property(x => x.BankName).HasMaxLength(160).IsRequired();
        b.Property(x => x.AccountName).HasMaxLength(160).IsRequired();
        b.Property(x => x.AccountNumber).HasMaxLength(40).IsRequired();
        b.Property(x => x.BankCode).HasMaxLength(40);
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        b.Property(x => x.Instructions).HasMaxLength(1000);
        b.HasIndex(x => new { x.TenantId, x.BankName, x.AccountNumber }).IsUnique().HasFilter("[IsDeleted] = 0");
        b.HasIndex(x => new { x.TenantId, x.IsActive, x.SortOrder });
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
    }
}
