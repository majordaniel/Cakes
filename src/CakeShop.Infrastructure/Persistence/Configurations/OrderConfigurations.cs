using CakeShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CakeShop.Infrastructure.Persistence.Configurations;

public sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> b)
    {
        b.ToTable("Orders", t => t.HasCheckConstraint("CK_Orders_NonNegativeTotals",
            "[Subtotal] >= 0 AND [DiscountTotal] >= 0 AND [DeliveryFee] >= 0 AND [TaxTotal] >= 0 AND [GrandTotal] >= 0 AND [AmountPaid] >= 0 AND [BalanceDue] >= 0"));
        b.Property(x => x.OrderNumber).HasMaxLength(40).IsRequired();
        b.Property(x => x.IdempotencyKey).HasMaxLength(128).IsRequired();
        b.Property(x => x.IdempotencyScopeHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.CheckoutRequestHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.Channel).HasMaxLength(24).IsRequired();
        b.Property(x => x.FulfilmentType).HasMaxLength(16).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.PaymentStatus).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.Subtotal).HasPrecision(18, 2);
        b.Property(x => x.DiscountTotal).HasPrecision(18, 2);
        b.Property(x => x.CouponCodeSnapshot).HasMaxLength(64);
        b.Property(x => x.DeliveryFee).HasPrecision(18, 2);
        b.Property(x => x.TaxTotal).HasPrecision(18, 2);
        b.Property(x => x.GrandTotal).HasPrecision(18, 2);
        b.Property(x => x.AmountPaid).HasPrecision(18, 2);
        b.Property(x => x.BalanceDue).HasPrecision(18, 2);
        b.Property(x => x.MinimumDepositAmount).HasPrecision(18, 2);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.Property(x => x.RecipientName).HasMaxLength(200);
        b.Property(x => x.RecipientPhone).HasMaxLength(40);
        b.Property(x => x.DeliveryAddressSnapshot).HasMaxLength(1000);
        b.Property(x => x.GiftMessage).HasMaxLength(500);
        b.Property(x => x.Notes).HasMaxLength(2000);
        b.Property(x => x.CancelReason).HasMaxLength(1000);
        b.Property(x => x.CancelledBy).HasMaxLength(40);
        b.Property(x => x.ClosedBy).HasMaxLength(40);
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasIndex(x => new { x.TenantId, x.OrderNumber }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.IdempotencyScopeHash, x.IdempotencyKey }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.BranchId, x.Status, x.RequestedDate });
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Customer>().WithMany().HasForeignKey(x => new { x.TenantId, x.CustomerId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Cart>().WithMany().HasForeignKey(x => new { x.TenantId, x.SourceCartId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Branch>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<DeliveryZone>().WithMany().HasForeignKey(x => new { x.TenantId, x.DeliveryZoneId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<TimeSlot>().WithMany().HasForeignKey(x => new { x.TenantId, x.TimeSlotId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Coupon>().WithMany().HasForeignKey(x => new { x.TenantId, x.CouponId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> b)
    {
        b.ToTable("OrderItems", t => t.HasCheckConstraint("CK_OrderItems_Quantity", "[Quantity] > 0"));
        b.Property(x => x.ProductNameSnapshot).HasMaxLength(200).IsRequired();
        b.Property(x => x.ProductSlugSnapshot).HasMaxLength(220).IsRequired();
        b.Property(x => x.UnitPriceSnapshot).HasPrecision(18, 2);
        b.Property(x => x.LineTotalSnapshot).HasPrecision(18, 2);
        b.Property(x => x.DepositPercentSnapshot).HasPrecision(5, 2);
        b.Property(x => x.MessageOnCake).HasMaxLength(500);
        b.Property(x => x.DesignNotes).HasMaxLength(2000);
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasIndex(x => new { x.TenantId, x.OrderId });
        b.HasOne<Order>().WithMany().HasForeignKey(x => new { x.TenantId, x.OrderId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class OrderItemOptionConfiguration : IEntityTypeConfiguration<OrderItemOption>
{
    public void Configure(EntityTypeBuilder<OrderItemOption> b)
    {
        b.ToTable("OrderItemOptions");
        b.Property(x => x.GroupNameSnapshot).HasMaxLength(160).IsRequired();
        b.Property(x => x.ValueNameSnapshot).HasMaxLength(160).IsRequired();
        b.Property(x => x.KindSnapshot).HasMaxLength(24).IsRequired();
        b.Property(x => x.PriceAdjustmentSnapshot).HasPrecision(18, 2);
        b.HasIndex(x => new { x.TenantId, x.OrderItemId });
        b.HasOne<OrderItem>().WithMany().HasForeignKey(x => new { x.TenantId, x.OrderItemId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class OrderItemAddOnConfiguration : IEntityTypeConfiguration<OrderItemAddOn>
{
    public void Configure(EntityTypeBuilder<OrderItemAddOn> b)
    {
        b.ToTable("OrderItemAddOns");
        b.Property(x => x.NameSnapshot).HasMaxLength(160).IsRequired();
        b.Property(x => x.UnitPriceSnapshot).HasPrecision(18, 2);
        b.HasIndex(x => new { x.TenantId, x.OrderItemId });
        b.HasOne<OrderItem>().WithMany().HasForeignKey(x => new { x.TenantId, x.OrderItemId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class OrderAttachmentConfiguration : IEntityTypeConfiguration<OrderAttachment>
{
    public void Configure(EntityTypeBuilder<OrderAttachment> b)
    {
        b.ToTable("OrderAttachments");
        b.Property(x => x.Url).HasMaxLength(2048).IsRequired();
        b.Property(x => x.Kind).HasMaxLength(32).IsRequired();
        b.Property(x => x.FileName).HasMaxLength(255);
        b.HasIndex(x => new { x.TenantId, x.OrderId });
        b.HasOne<Order>().WithMany().HasForeignKey(x => new { x.TenantId, x.OrderId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<OrderItem>().WithMany().HasForeignKey(x => new { x.TenantId, x.OrderItemId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class OrderStatusHistoryConfiguration : IEntityTypeConfiguration<OrderStatusHistory>
{
    public void Configure(EntityTypeBuilder<OrderStatusHistory> b)
    {
        b.ToTable("OrderStatusHistory");
        b.Property(x => x.PreviousStatus).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.NewStatus).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.ActorType).HasMaxLength(24).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(1000);
        b.HasIndex(x => new { x.TenantId, x.OrderId, x.ChangedAtUtc });
        b.HasOne<Order>().WithMany().HasForeignKey(x => new { x.TenantId, x.OrderId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class OrderCancellationRequestConfiguration : IEntityTypeConfiguration<OrderCancellationRequest>
{
    public void Configure(EntityTypeBuilder<OrderCancellationRequest> b)
    {
        b.ToTable("OrderCancellationRequests", t => t.HasCheckConstraint("CK_OrderCancellationRequests_Amounts",
            "[QuotedRefundAmount] >= 0 AND [QuotedFeeAmount] >= 0"));
        b.Property(x => x.RequestKind).HasMaxLength(24).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        b.Property(x => x.QuotedRefundAmount).HasPrecision(18, 2);
        b.Property(x => x.QuotedFeeAmount).HasPrecision(18, 2);
        b.Property(x => x.RefundDestination).HasMaxLength(32).IsRequired();
        b.Property(x => x.PolicySnapshot).HasMaxLength(32).IsRequired();
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.IdempotencyKey).HasMaxLength(128).IsRequired();
        b.Property(x => x.RequestHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.DecisionIdempotencyKey).HasMaxLength(128);
        b.Property(x => x.DecisionNote).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasIndex(x => new { x.TenantId, x.CustomerId, x.IdempotencyKey }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.OrderId, x.Status, x.CreatedAt });
        b.HasIndex(x => new { x.TenantId, x.RefundRecordId }).IsUnique().HasFilter("[RefundRecordId] IS NOT NULL");
        b.HasOne<Order>().WithMany().HasForeignKey(x => new { x.TenantId, x.OrderId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Customer>().WithMany().HasForeignKey(x => new { x.TenantId, x.CustomerId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.DecidedByUserId).OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class OrderChangeRequestConfiguration : IEntityTypeConfiguration<OrderChangeRequest>
{
    public void Configure(EntityTypeBuilder<OrderChangeRequest> b)
    {
        b.ToTable("OrderChangeRequests");
        b.Property(x => x.Details).HasMaxLength(3000).IsRequired();
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.IdempotencyKey).HasMaxLength(128).IsRequired();
        b.Property(x => x.RequestHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.DecisionIdempotencyKey).HasMaxLength(128);
        b.Property(x => x.DecisionNote).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasIndex(x => new { x.TenantId, x.CustomerId, x.IdempotencyKey }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.OrderId, x.Status, x.CreatedAt });
        b.HasOne<Order>().WithMany().HasForeignKey(x => new { x.TenantId, x.OrderId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Customer>().WithMany().HasForeignKey(x => new { x.TenantId, x.CustomerId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.DecidedByUserId).OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class OrderIssueReportConfiguration : IEntityTypeConfiguration<OrderIssueReport>
{
    public void Configure(EntityTypeBuilder<OrderIssueReport> b)
    {
        b.ToTable("OrderIssueReports");
        b.Property(x => x.Type).HasMaxLength(24).IsRequired();
        b.Property(x => x.Description).HasMaxLength(3000).IsRequired();
        b.Property(x => x.PhotosJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.Resolution).HasMaxLength(2000);
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasIndex(x => new { x.TenantId, x.OrderId, x.Status, x.CreatedAt });
        b.HasOne<Order>().WithMany().HasForeignKey(x => new { x.TenantId, x.OrderId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Customer>().WithMany().HasForeignKey(x => new { x.TenantId, x.CustomerId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<CustomerSupportTicket>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupportTicketId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ResolvedByUserId).OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class OrderNoteConfiguration : IEntityTypeConfiguration<OrderNote>
{
    public void Configure(EntityTypeBuilder<OrderNote> b)
    {
        b.ToTable("OrderNotes");
        b.Property(x => x.Body).HasMaxLength(2000).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.OrderId, x.CreatedAt });
        b.HasOne<Order>().WithMany().HasForeignKey(x => new { x.TenantId, x.OrderId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class SequenceConfiguration : IEntityTypeConfiguration<Sequence>
{
    public void Configure(EntityTypeBuilder<Sequence> b)
    {
        b.ToTable("Sequences", t => t.HasCheckConstraint("CK_Sequences_NextValue", "[NextValue] > 0"));
        b.Property(x => x.Name).HasMaxLength(80).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.Name, x.PeriodYear }).IsUnique();
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
    }
}
