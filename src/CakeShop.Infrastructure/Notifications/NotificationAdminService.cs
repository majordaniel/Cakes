using CakeShop.Application.Notifications;
using CakeShop.Application.Abstractions;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.Notifications;

public sealed class NotificationAdminService(AppDbContext db, INotificationScheduler scheduler)
{
    public async Task<IReadOnlyList<NotificationTemplateDto>> ListTemplatesAsync(CancellationToken ct) =>
        await db.NotificationTemplates.AsNoTracking().OrderBy(x => x.EventKey).ThenBy(x => x.Channel)
            .Select(x => new NotificationTemplateDto(x.Id, x.EventKey, x.Channel, x.SubjectTemplate, x.BodyTemplate, x.IsActive)).ToListAsync(ct);

    public async Task<NotificationTemplateDto> SaveTemplateAsync(Guid? id, NotificationTemplateRequest request, CancellationToken ct)
    {
        var channel = NormalizeChannel(request.Channel);
        if (string.IsNullOrWhiteSpace(request.EventKey) || request.EventKey.Length > 80 || request.SubjectTemplate.Length > 500 ||
            request.BodyTemplate.Length > 20000 || string.IsNullOrWhiteSpace(request.SubjectTemplate) || string.IsNullOrWhiteSpace(request.BodyTemplate))
            throw new ArgumentException("Template event, subject, and body are required and must be within their size limits.");
        var template = id is null ? null : await db.NotificationTemplates.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (id is not null && template is null) throw new KeyNotFoundException("Notification template not found.");
        template ??= new NotificationTemplate();
        if (await db.NotificationTemplates.AnyAsync(x => x.Id != template.Id && x.EventKey == request.EventKey.Trim() && x.Channel == channel, ct))
            throw new ArgumentException("A template already exists for this event and channel.");
        template.EventKey = request.EventKey.Trim(); template.Channel = channel;
        template.SubjectTemplate = request.SubjectTemplate; template.BodyTemplate = request.BodyTemplate; template.IsActive = request.IsActive;
        if (template.Id == Guid.Empty) db.NotificationTemplates.Add(template);
        await db.SaveChangesAsync(ct);
        return new(template.Id, template.EventKey, template.Channel, template.SubjectTemplate, template.BodyTemplate, template.IsActive);
    }

    public static (string Subject, string Body) Preview(NotificationPreviewRequest request) =>
        (CakeShop.Application.Notifications.NotificationTemplateRenderer.Render(request.SubjectTemplate, request.Values),
         CakeShop.Application.Notifications.NotificationTemplateRenderer.Render(request.BodyTemplate, request.Values));

    public async Task<Guid> TestSendAsync(NotificationTestSendRequest request, CancellationToken ct)
    {
        var template = await db.NotificationTemplates.SingleOrDefaultAsync(x => x.Id == request.TemplateId && x.IsActive, ct)
            ?? throw new KeyNotFoundException("Active notification template not found.");
        var log = new NotificationLog { EventKey = template.EventKey, Channel = template.Channel, EmailFallbackAllowed = template.Channel == "Email",
            RecipientEmail = template.Channel == "Email" ? request.Recipient : string.Empty,
            RecipientAddress = request.Recipient.Trim(), RecipientName = request.RecipientName.Trim(), Subject = NotificationTemplateRenderer.Render(template.SubjectTemplate, request.Values),
            Body = NotificationTemplateRenderer.Render(template.BodyTemplate, request.Values), Status = "Pending", NextAttemptAtUtc = DateTime.UtcNow };
        db.NotificationLogs.Add(log);
        await db.SaveChangesAsync(ct);
        await scheduler.ScheduleAsync(db.CurrentTenantId!.Value, log.Id, TimeSpan.FromSeconds(1), ct);
        return log.Id;
    }

    public async Task<(IReadOnlyList<NotificationLogDto> Items, int Total)> ListLogsAsync(string? status, string? channel, int page, int pageSize, CancellationToken ct)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = db.NotificationLogs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(x => x.Status == status);
        if (!string.IsNullOrWhiteSpace(channel)) query = query.Where(x => x.Channel == NormalizeChannel(channel));
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(x => x.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new NotificationLogDto(x.Id, x.EventKey, x.Channel, x.RecipientAddress, x.RecipientName, x.Subject,
                x.Status, x.AttemptCount, x.MaxAttempts, x.NextAttemptAtUtc, x.SentAtUtc, x.FailureReason, x.LastError)).ToListAsync(ct);
        return (items, total);
    }

    public async Task<bool> RetryAsync(Guid id, CancellationToken ct)
    {
        var log = await db.NotificationLogs.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (log is null || log.Status != "Failed") return false;
        log.Status = "Pending"; log.AttemptCount = 0; log.NextAttemptAtUtc = DateTime.UtcNow; log.LastError = null;
        await db.SaveChangesAsync(ct);
        await scheduler.ScheduleAsync(db.CurrentTenantId!.Value, log.Id, TimeSpan.FromSeconds(1), ct);
        return true;
    }

    public async Task<NotificationChannelFlags> GetFlagsAsync(CancellationToken ct) => new(
        await ReadFlagAsync("Sms", ct), await ReadFlagAsync("WhatsApp", ct));

    public async Task SetFlagsAsync(NotificationChannelFlagsRequest request, CancellationToken ct)
    {
        await SetFlagAsync("Sms", request.SmsEnabled, ct); await SetFlagAsync("WhatsApp", request.WhatsAppEnabled, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task<StaffNotificationPreferencesDto> GetStaffPreferencesAsync(Guid userId, CancellationToken ct)
    {
        if (!await db.Users.AnyAsync(x => x.Id == userId, ct)) throw new KeyNotFoundException("Staff account not found.");
        var row = await db.StaffNotificationPreferences.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == userId, ct);
        return row is null ? new(true, false, false, true) : new(row.EmailEnabled, row.SmsEnabled, row.WhatsAppEnabled, row.InAppEnabled);
    }

    public async Task<StaffNotificationPreferencesDto> SetStaffPreferencesAsync(Guid userId, StaffNotificationPreferencesRequest request, CancellationToken ct)
    {
        if (!await db.Users.AnyAsync(x => x.Id == userId, ct)) throw new KeyNotFoundException("Staff account not found.");
        var row = await db.StaffNotificationPreferences.SingleOrDefaultAsync(x => x.UserId == userId, ct);
        if (row is null) { row = new StaffNotificationPreference { UserId = userId }; db.StaffNotificationPreferences.Add(row); }
        var flags = await GetFlagsAsync(ct);
        var channels = NotificationPreferenceRules.RequiredChannels(request.EmailEnabled, request.SmsEnabled, request.WhatsAppEnabled,
            flags.SmsEnabled, flags.WhatsAppEnabled);
        row.EmailEnabled = channels.Email; row.SmsEnabled = channels.Sms; row.WhatsAppEnabled = channels.WhatsApp; row.InAppEnabled = true;
        await db.SaveChangesAsync(ct);
        return new(row.EmailEnabled, row.SmsEnabled, row.WhatsAppEnabled, row.InAppEnabled);
    }

    private async Task<bool> ReadFlagAsync(string channel, CancellationToken ct) =>
        await db.TenantSettings.Where(x => x.Key == $"Notifications.{channel}.Enabled").Select(x => x.Value).FirstOrDefaultAsync(ct) is "true" or "True" or "1";
    private async Task SetFlagAsync(string channel, bool enabled, CancellationToken ct)
    {
        var row = await db.TenantSettings.SingleOrDefaultAsync(x => x.Key == $"Notifications.{channel}.Enabled", ct);
        if (row is null) db.TenantSettings.Add(new TenantSetting { Key = $"Notifications.{channel}.Enabled", Value = enabled ? "true" : "false" });
        else row.Value = enabled ? "true" : "false";
    }
    private static string NormalizeChannel(string channel) => channel.Trim().ToLowerInvariant() switch
    { "email" => "Email", "sms" => "Sms", "whatsapp" => "WhatsApp", _ => throw new ArgumentException("Channel must be Email, SMS, or WhatsApp.") };
}
