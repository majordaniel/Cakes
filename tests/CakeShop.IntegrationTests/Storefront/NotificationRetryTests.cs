using CakeShop.Application.Abstractions;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace CakeShop.IntegrationTests.Notifications;

public sealed class NotificationRetryTests
{
    [Fact]
    public async Task FailedDeliveryRecordsAttemptAndSchedulesExponentialRetry()
    {
        var tenantId = Guid.NewGuid();
        using var tenant = new TenantContext();
        tenant.Set("notify.local", tenantId);
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"notifications-{Guid.NewGuid():N}").Options;
        await using var db = new AppDbContext(options, tenant, new TestCurrentUser());
        var log = new NotificationLog { EventKey = "welcome", RecipientEmail = "person@example.test", Subject = "Welcome", Body = "Hello" };
        db.NotificationLogs.Add(log);
        await db.SaveChangesAsync();

        var scheduler = new RecordingScheduler();
        var service = new NotificationDeliveryService(db, new FailingSender(), scheduler, NullLogger<NotificationDeliveryService>.Instance);
        await service.SendOneAsync(tenantId, log.Id, CancellationToken.None);

        Assert.Equal("Pending", log.Status);
        Assert.Equal(1, log.AttemptCount);
        Assert.NotNull(log.NextAttemptAtUtc);
        Assert.Single(scheduler.Delays);
        Assert.InRange(scheduler.Delays[0].TotalSeconds, 29, 30);
    }

    [Fact]
    public async Task NotificationLogsAreTenantIsolated()
    {
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"notification-scope-{Guid.NewGuid():N}").Options;
        using (var writerContext = new TenantContext())
        {
            writerContext.Set("tenant-a.local", tenantId);
            await using var writer = new AppDbContext(options, writerContext, new TestCurrentUser());
            writer.NotificationLogs.Add(new NotificationLog { TenantId = tenantId, EventKey = "welcome", RecipientEmail = "a@example.test", Subject = "A", Body = "A" });
            writer.NotificationTemplates.Add(new NotificationTemplate { TenantId = tenantId, EventKey = "welcome", SubjectTemplate = "A", BodyTemplate = "A" });
            writer.StaffNotificationPreferences.Add(new StaffNotificationPreference { TenantId = tenantId, UserId = Guid.NewGuid(), SmsEnabled = true });
            writer.TenantSettings.Add(new TenantSetting { TenantId = tenantId, Key = "Notifications.Sms.Enabled", Value = "true" });
            await writer.SaveChangesAsync();
            writerContext.Set("tenant-b.local", otherTenantId);
            writer.NotificationLogs.Add(new NotificationLog { TenantId = otherTenantId, EventKey = "welcome", RecipientEmail = "b@example.test", Subject = "B", Body = "B" });
            writer.NotificationTemplates.Add(new NotificationTemplate { TenantId = otherTenantId, EventKey = "welcome", SubjectTemplate = "B", BodyTemplate = "B" });
            writer.StaffNotificationPreferences.Add(new StaffNotificationPreference { TenantId = otherTenantId, UserId = Guid.NewGuid(), WhatsAppEnabled = true });
            writer.TenantSettings.Add(new TenantSetting { TenantId = otherTenantId, Key = "Notifications.Sms.Enabled", Value = "false" });
            await writer.SaveChangesAsync();
        }
        using var readerContext = new TenantContext();
        readerContext.Set("tenant-a.local", tenantId);
        await using var reader = new AppDbContext(options, readerContext, new TestCurrentUser());
        var rows = await reader.NotificationLogs.ToListAsync();
        var templates = await reader.NotificationTemplates.ToListAsync();
        var staffPreferences = await reader.StaffNotificationPreferences.ToListAsync();
        var settings = await reader.TenantSettings.ToListAsync();
        Assert.Single(rows);
        Assert.Single(templates);
        Assert.Single(staffPreferences);
        Assert.Single(settings);
        Assert.Equal(tenantId, rows[0].TenantId);
        Assert.Equal(tenantId, templates[0].TenantId);
    }

    [Fact]
    public async Task SmsProviderFailureFallsBackToEmailAndRetainsFailureReason()
    {
        var tenantId = Guid.NewGuid();
        using var tenant = new TenantContext(); tenant.Set("notify.local", tenantId);
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"notification-fallback-{Guid.NewGuid():N}").Options;
        await using var db = new AppDbContext(options, tenant, new TestCurrentUser());
        var log = new NotificationLog { EventKey = "order-ready", Channel = "Sms", RecipientEmail = "customer@example.test",
            RecipientAddress = "+2348000000000", Subject = "Ready", Body = "Ready" };
        db.NotificationLogs.Add(log); await db.SaveChangesAsync();
        var scheduler = new RecordingScheduler(); var email = new SuccessfulSender();
        var service = new NotificationDeliveryService(db, email, scheduler, NullLogger<NotificationDeliveryService>.Instance);

        await service.SendOneAsync(tenantId, log.Id, default);
        Assert.Equal("Email", log.Channel);
        Assert.Equal("Pending", log.Status);
        Assert.Contains("falling back to Email", log.FailureReason);
        Assert.Single(scheduler.Delays);

        log.NextAttemptAtUtc = DateTime.UtcNow.AddSeconds(-1);
        await service.SendOneAsync(tenantId, log.Id, default);
        Assert.Equal("Sent", log.Status);
        Assert.Equal("customer@example.test", email.LastRecipient);
        Assert.Contains("falling back to Email", log.FailureReason);
    }

    private sealed class FailingSender : INotificationSender
    {
        public Task SendAsync(NotificationEmail email, CancellationToken cancellationToken) => throw new InvalidOperationException("SMTP unavailable");
    }
    private sealed class SuccessfulSender : INotificationSender
    {
        public string? LastRecipient { get; private set; }
        public Task SendAsync(NotificationEmail email, CancellationToken cancellationToken) { LastRecipient = email.To; return Task.CompletedTask; }
        public Task SendAsync(string channel, NotificationMessage message, CancellationToken cancellationToken)
        { if (channel == "Sms") throw new InvalidOperationException("SMS provider unavailable"); LastRecipient = message.To; return Task.CompletedTask; }
    }

    private sealed class RecordingScheduler : INotificationScheduler
    {
        public List<TimeSpan> Delays { get; } = [];
        public Task ScheduleAsync(Guid tenantId, Guid notificationId, TimeSpan delay, CancellationToken cancellationToken)
        {
            Delays.Add(delay);
            return Task.CompletedTask;
        }
    }

    private sealed class TestCurrentUser : ICurrentUser { public string? UserId => null; }
}
