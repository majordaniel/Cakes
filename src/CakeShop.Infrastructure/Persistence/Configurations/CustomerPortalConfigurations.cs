using CakeShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CakeShop.Infrastructure.Persistence.Configurations;

internal static class CustomerPortalConfigurationHelpers
{
    public static void HasMembership<TEntity>(this EntityTypeBuilder<TEntity> b) where TEntity : class
    {
        b.HasOne<Customer>().WithMany().HasForeignKey("TenantId", "CustomerId")
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class CustomerAddressConfiguration : IEntityTypeConfiguration<CustomerAddress>
{
    public void Configure(EntityTypeBuilder<CustomerAddress> b)
    {
        b.ToTable("CustomerAddresses");
        b.Property(x => x.Label).HasMaxLength(80).IsRequired();
        b.Property(x => x.RecipientName).HasMaxLength(200).IsRequired();
        b.Property(x => x.Phone).HasMaxLength(20).IsRequired();
        b.Property(x => x.AddressLine).HasMaxLength(500).IsRequired();
        b.Property(x => x.Locality).HasMaxLength(120);
        b.Property(x => x.City).HasMaxLength(120).IsRequired();
        b.Property(x => x.State).HasMaxLength(120);
        b.Property(x => x.PostalCode).HasMaxLength(24);
        b.Property(x => x.DeliveryInstructions).HasMaxLength(500);
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasIndex(x => new { x.TenantId, x.CustomerId, x.IsDefault });
        b.HasMembership();
        b.HasOne<DeliveryZone>().WithMany().HasForeignKey(x => new { x.TenantId, x.DeliveryZoneId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CustomerSpecialDateConfiguration : IEntityTypeConfiguration<CustomerSpecialDate>
{
    public void Configure(EntityTypeBuilder<CustomerSpecialDate> b)
    {
        b.ToTable("CustomerSpecialDates", t => t.HasCheckConstraint("CK_CustomerSpecialDates_ReminderDays", "[ReminderDaysBefore] BETWEEN 0 AND 90"));
        b.Property(x => x.Label).HasMaxLength(100).IsRequired();
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasIndex(x => new { x.TenantId, x.CustomerId, x.Date });
        b.HasMembership();
    }
}

public sealed class CustomerNotificationPreferenceConfiguration : IEntityTypeConfiguration<CustomerNotificationPreference>
{
    public void Configure(EntityTypeBuilder<CustomerNotificationPreference> b)
    {
        b.ToTable("CustomerNotificationPreferences");
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasIndex(x => new { x.TenantId, x.CustomerId }).IsUnique();
        b.HasMembership();
    }
}

public sealed class CustomerReviewConfiguration : IEntityTypeConfiguration<CustomerReview>
{
    public void Configure(EntityTypeBuilder<CustomerReview> b)
    {
        b.ToTable("CustomerReviews", t => t.HasCheckConstraint("CK_CustomerReviews_Rating", "[Rating] BETWEEN 1 AND 5"));
        b.Property(x => x.Title).HasMaxLength(160);
        b.Property(x => x.Comment).HasMaxLength(4000).IsRequired();
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.StaffResponse).HasMaxLength(4000);
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasIndex(x => new { x.TenantId, x.CustomerId, x.OrderId, x.ProductId }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAt });
        b.HasMembership();
        b.HasOne<Order>().WithMany().HasForeignKey(x => new { x.TenantId, x.OrderId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class CustomerSupportTicketConfiguration : IEntityTypeConfiguration<CustomerSupportTicket>
{
    public void Configure(EntityTypeBuilder<CustomerSupportTicket> b)
    {
        b.ToTable("CustomerSupportTickets");
        b.Property(x => x.TicketNumber).HasMaxLength(40).IsRequired();
        b.Property(x => x.Subject).HasMaxLength(200).IsRequired();
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.Priority).HasMaxLength(24).IsRequired();
        b.Property(x => x.ResolutionType).HasMaxLength(32);
        b.Property(x => x.ResolutionNote).HasMaxLength(2000);
        b.Property(x => x.ResolutionIdempotencyKey).HasMaxLength(128);
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasIndex(x => new { x.TenantId, x.TicketNumber }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.CustomerId, x.CreatedAt });
        b.HasIndex(x => new { x.TenantId, x.Status, x.SlaDueAtUtc });
        b.HasMembership();
        b.HasOne<Order>().WithMany().HasForeignKey(x => new { x.TenantId, x.OrderId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CustomerSupportMessageConfiguration : IEntityTypeConfiguration<CustomerSupportMessage>
{
    public void Configure(EntityTypeBuilder<CustomerSupportMessage> b)
    {
        b.ToTable("CustomerSupportMessages");
        b.Property(x => x.Body).HasMaxLength(8000).IsRequired();
        b.Property(x => x.AttachmentUrl).HasMaxLength(1000);
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasIndex(x => new { x.TenantId, x.TicketId, x.CreatedAt });
        b.HasOne<CustomerSupportTicket>().WithMany().HasForeignKey(x => new { x.TenantId, x.TicketId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Customer>().WithMany().HasForeignKey(x => new { x.TenantId, x.CustomerId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class CustomerInAppNotificationConfiguration : IEntityTypeConfiguration<CustomerInAppNotification>
{
    public void Configure(EntityTypeBuilder<CustomerInAppNotification> b)
    {
        b.ToTable("CustomerInAppNotifications");
        b.Property(x => x.EventKey).HasMaxLength(80).IsRequired();
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Body).HasMaxLength(2000).IsRequired();
        b.Property(x => x.LinkUrl).HasMaxLength(1000);
        b.Property(x => x.DeduplicationKey).HasMaxLength(160);
        b.HasAlternateKey(x => new { x.TenantId, x.Id });
        b.HasIndex(x => new { x.TenantId, x.CustomerId, x.CreatedAt });
        b.HasIndex(x => new { x.TenantId, x.CustomerId, x.DeduplicationKey }).IsUnique()
            .HasFilter("[DeduplicationKey] IS NOT NULL");
        b.HasMembership();
    }
}
