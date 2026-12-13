using CakeShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CakeShop.Infrastructure.Persistence.Configurations;

public sealed class NotificationTemplateConfiguration : IEntityTypeConfiguration<NotificationTemplate>
{
    public void Configure(EntityTypeBuilder<NotificationTemplate> b)
    {
        b.ToTable("NotificationTemplates");
        b.Property(x => x.EventKey).HasMaxLength(80).IsRequired();
        b.Property(x => x.Channel).HasMaxLength(20).IsRequired();
        b.Property(x => x.SubjectTemplate).HasMaxLength(500).IsRequired();
        b.Property(x => x.BodyTemplate).HasColumnType("nvarchar(max)").IsRequired();
        b.HasIndex(x => new { x.TenantId, x.EventKey, x.Channel }).IsUnique().HasFilter("[IsDeleted] = 0");
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class NotificationLogConfiguration : IEntityTypeConfiguration<NotificationLog>
{
    public void Configure(EntityTypeBuilder<NotificationLog> b)
    {
        b.ToTable("NotificationLogs");
        b.Property(x => x.EventKey).HasMaxLength(80).IsRequired();
        b.Property(x => x.Channel).HasMaxLength(20).IsRequired();
        b.Property(x => x.EmailFallbackAllowed).HasDefaultValue(true);
        b.Property(x => x.DeduplicationKey).HasMaxLength(200);
        b.Property(x => x.RecipientEmail).HasMaxLength(320).IsRequired();
        b.Property(x => x.RecipientAddress).HasMaxLength(320).IsRequired();
        b.Property(x => x.RecipientName).HasMaxLength(200).IsRequired();
        b.Property(x => x.Subject).HasMaxLength(500).IsRequired();
        b.Property(x => x.Body).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.Status).HasMaxLength(20).IsRequired();
        b.Property(x => x.LastError).HasMaxLength(2000);
        b.Property(x => x.FailureReason).HasMaxLength(2000);
        b.HasIndex(x => new { x.TenantId, x.Status, x.NextAttemptAtUtc });
        b.HasIndex(x => new { x.TenantId, x.EventKey, x.CreatedAt });
        b.HasIndex(x => new { x.TenantId, x.DeduplicationKey }).IsUnique().HasFilter("[DeduplicationKey] IS NOT NULL AND [IsDeleted] = 0");
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class StaffNotificationPreferenceConfiguration : IEntityTypeConfiguration<StaffNotificationPreference>
{
    public void Configure(EntityTypeBuilder<StaffNotificationPreference> b)
    {
        b.ToTable("StaffNotificationPreferences");
        b.HasIndex(x => new { x.TenantId, x.UserId }).IsUnique().HasFilter("[IsDeleted] = 0");
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}
