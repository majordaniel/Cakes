using System.Net;
using System.Net.Mail;
using System.Text;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Notifications;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CakeShop.Infrastructure;

public static class NotificationLinkBuilder
{
    public static async Task<string> OrderUrlAsync(AppDbContext db, Guid orderId, IConfiguration configuration, CancellationToken ct)
    {
        var configuredBaseUrl = configuration["Storefront:BaseUrl"]?.TrimEnd('/');
        var host = string.IsNullOrWhiteSpace(configuredBaseUrl)
            ? await db.TenantDomains.AsNoTracking().Where(x => x.IsPrimary).Select(x => x.Host).FirstOrDefaultAsync(ct)
            : null;
        var origin = !string.IsNullOrWhiteSpace(configuredBaseUrl) ? configuredBaseUrl :
            !string.IsNullOrWhiteSpace(host) ? $"https://{host}" : "http://localhost:3000";
        return $"{origin}/account/orders/{orderId}";
    }
}

public sealed class NotificationQueue(AppDbContext db, INotificationScheduler scheduler) : INotificationQueue
{
    public async Task QueueAsync(string eventKey, string? email, string? name, IReadOnlyDictionary<string, string?> values,
        CancellationToken cancellationToken, string? deduplicationKey = null)
    {
        if (db.CurrentTenantId is not Guid tenantId || string.IsNullOrWhiteSpace(email)) return;
        if (!string.IsNullOrWhiteSpace(deduplicationKey) &&
            await db.NotificationLogs.AnyAsync(x => x.DeduplicationKey == deduplicationKey, cancellationToken)) return;
        var customer = await (from membership in db.Customers
                              join account in db.CustomerAccounts on membership.CustomerAccountId equals account.Id
                              where membership.Status == "Active" && account.Email == email.Trim()
                              select membership).FirstOrDefaultAsync(cancellationToken);
        customer ??= await db.Customers.FirstOrDefaultAsync(x => x.Status == "Active" && x.Email == email.Trim(), cancellationToken);
        var preferences = customer is null ? null : await db.CustomerNotificationPreferences.AsNoTracking()
            .SingleOrDefaultAsync(x => x.CustomerId == customer.Id, cancellationToken);
        var staff = customer is null ? await db.Users.SingleOrDefaultAsync(x => x.IsActive && x.Email == email.Trim(), cancellationToken) : null;
        var staffPreferences = staff is null ? null : await db.StaffNotificationPreferences.AsNoTracking()
            .SingleOrDefaultAsync(x => x.UserId == staff.Id, cancellationToken);
        var emailEnabled = customer is not null ? preferences?.EmailEnabled != false : staffPreferences?.EmailEnabled != false;
        var smsPreferred = customer is not null ? preferences?.SmsEnabled == true : staffPreferences?.SmsEnabled == true;
        var whatsAppPreferred = customer is not null ? preferences?.WhatsAppEnabled == true : staffPreferences?.WhatsAppEnabled == true;
        if (customer is not null && eventKey.Contains("marketing", StringComparison.OrdinalIgnoreCase) && preferences?.MarketingEnabled == false) return;
        var channels = new List<(string Name, string Address)>();
        var smsEnabled = await IsTenantChannelEnabledAsync(tenantId, "Sms", cancellationToken);
        var whatsAppEnabled = await IsTenantChannelEnabledAsync(tenantId, "WhatsApp", cancellationToken);
        var phone = customer?.Phone ?? staff?.Phone;
        if (emailEnabled) channels.Add(("Email", email.Trim()));
        if (smsPreferred && smsEnabled && !string.IsNullOrWhiteSpace(phone)) channels.Add(("Sms", phone.Trim()));
        if (whatsAppPreferred && whatsAppEnabled && !string.IsNullOrWhiteSpace(phone)) channels.Add(("WhatsApp", phone.Trim()));
        if (channels.Count == 0 && customer is not null && eventKey != "customer-verification" && !string.IsNullOrWhiteSpace(email))
            channels.Add(("Email", email.Trim())); // Required operational messages always retain a deliverable channel.
        if (channels.Count == 0) return;
        var queued = new List<NotificationLog>();
        foreach (var channel in channels)
        {
            var template = await db.NotificationTemplates.SingleOrDefaultAsync(x => x.EventKey == eventKey && x.Channel == channel.Name && x.IsActive, cancellationToken)
                ?? await db.NotificationTemplates.SingleOrDefaultAsync(x => x.EventKey == eventKey && x.Channel == "Email" && x.IsActive, cancellationToken);
            if (template is null) continue;
            var channelDedupKey = string.IsNullOrWhiteSpace(deduplicationKey) ? null :
                channel.Name == channels[0].Name ? deduplicationKey : $"{deduplicationKey}:{channel.Name.ToLowerInvariant()}";
            if (channelDedupKey is not null && await db.NotificationLogs.AnyAsync(x => x.DeduplicationKey == channelDedupKey, cancellationToken)) continue;
            var notification = new NotificationLog { EventKey = eventKey, Channel = channel.Name, EmailFallbackAllowed = emailEnabled,
                RecipientEmail = email.Trim(), RecipientAddress = channel.Address,
                RecipientName = name?.Trim() ?? string.Empty, Subject = NotificationTemplateRenderer.Render(template.SubjectTemplate, values),
                Body = NotificationTemplateRenderer.Render(template.BodyTemplate, values), Status = "Pending", NextAttemptAtUtc = DateTime.UtcNow,
                DeduplicationKey = channelDedupKey };
            db.NotificationLogs.Add(notification);
            queued.Add(notification);
        }
        if (customer is not null && eventKey != "customer-verification")
        {
            var inAppEnabled = preferences?.InAppEnabled ?? true;
            var inAppKey = deduplicationKey ?? $"notification:{Guid.NewGuid():N}";
            if (inAppEnabled && !await db.CustomerInAppNotifications.AnyAsync(x => x.DeduplicationKey == inAppKey, cancellationToken))
                db.CustomerInAppNotifications.Add(new CustomerInAppNotification { CustomerId = customer.Id, EventKey = eventKey,
                    Title = queued.FirstOrDefault()?.Subject ?? eventKey, Body = queued.FirstOrDefault()?.Body ?? string.Empty,
                    LinkUrl = values.GetValueOrDefault("orderUrl"), DeduplicationKey = inAppKey });
        }
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException) when (!string.IsNullOrWhiteSpace(deduplicationKey))
        {
            foreach (var notification in queued) db.Entry(notification).State = EntityState.Detached;
            if (await db.NotificationLogs.AnyAsync(x => x.DeduplicationKey == deduplicationKey, cancellationToken)) return;
            throw;
        }
        foreach (var notification in queued)
            await scheduler.ScheduleAsync(tenantId, notification.Id, TimeSpan.FromSeconds(2), cancellationToken);
    }

    private async Task<bool> IsTenantChannelEnabledAsync(Guid tenantId, string channel, CancellationToken ct) =>
        await db.TenantSettings.Where(x => x.TenantId == tenantId && x.Key == $"Notifications.{channel}.Enabled")
            .Select(x => x.Value).FirstOrDefaultAsync(ct) is "true" or "True" or "1";
}

public sealed class NotificationDeliveryService(AppDbContext db, INotificationSender sender, INotificationScheduler scheduler,
    ILogger<NotificationDeliveryService> logger)
{
    public async Task SendOneAsync(Guid tenantId, Guid notificationId, CancellationToken cancellationToken)
    {
        if (db.CurrentTenantId != tenantId) throw new InvalidOperationException("Notification job tenant context was not restored.");
        var log = await db.NotificationLogs.SingleOrDefaultAsync(x => x.Id == notificationId, cancellationToken);
        if (log is null || log.Status is "Sent" or "Failed") return;
        if (log.NextAttemptAtUtc is DateTime due && due > DateTime.UtcNow)
        {
            await scheduler.ScheduleAsync(tenantId, log.Id, due - DateTime.UtcNow, cancellationToken);
            return;
        }
        log.AttemptCount++;
        log.Status = "Sending";
        await db.SaveChangesAsync(cancellationToken);
        try
        {
            var destination = string.IsNullOrWhiteSpace(log.RecipientAddress) ? log.RecipientEmail : log.RecipientAddress;
            await sender.SendAsync(log.Channel, new(destination, log.RecipientName, log.Subject, log.Body), cancellationToken);
            log.Status = "Sent"; log.SentAtUtc = DateTime.UtcNow; log.LastError = null; log.NextAttemptAtUtc = null;
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            log.LastError = exception.Message.Length > 2000 ? exception.Message[..2000] : exception.Message;
            if (log.Channel is "Sms" or "WhatsApp" && log.EmailFallbackAllowed && !string.IsNullOrWhiteSpace(log.RecipientEmail))
            {
                log.FailureReason = $"{log.Channel} provider failed: {log.LastError}; falling back to Email.";
                log.Channel = "Email";
                log.RecipientAddress = log.RecipientEmail;
                log.Status = "Pending";
                log.NextAttemptAtUtc = DateTime.UtcNow.AddSeconds(1);
                await db.SaveChangesAsync(cancellationToken);
                await scheduler.ScheduleAsync(tenantId, log.Id, TimeSpan.FromSeconds(1), cancellationToken);
                return;
            }
            if (log.AttemptCount >= log.MaxAttempts) { log.Status = "Failed"; log.NextAttemptAtUtc = null; }
            else
            {
                log.Status = "Pending";
                var delay = TimeSpan.FromSeconds(Math.Min(1800, 30 * Math.Pow(2, log.AttemptCount - 1)));
                log.NextAttemptAtUtc = DateTime.UtcNow.Add(delay);
            }
            await db.SaveChangesAsync(cancellationToken);
            logger.LogWarning(exception, "Notification {NotificationId} delivery attempt {Attempt} failed", log.Id, log.AttemptCount);
            if (log.Status == "Pending") await scheduler.ScheduleAsync(tenantId, log.Id, log.NextAttemptAtUtc!.Value - DateTime.UtcNow, cancellationToken);
        }
    }
}

public sealed class NotificationDeliveryJob(IServiceScopeFactory scopeFactory)
{
    public async Task SendAsync(Guid tenantId, Guid notificationId, CancellationToken cancellationToken = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Set(null, tenantId);
        await scope.ServiceProvider.GetRequiredService<NotificationDeliveryService>().SendOneAsync(tenantId, notificationId, cancellationToken);
    }
}

public sealed class SmtpNotificationSender(IConfiguration configuration) : INotificationSender
{
    public async Task SendAsync(NotificationEmail email, CancellationToken cancellationToken)
    {
        var message = new MailMessage { From = new MailAddress(configuration["Email:FromAddress"]
                ?? throw new InvalidOperationException("Email:FromAddress is required."),
                configuration["Email:FromName"] ?? "CakeShop"), Subject = email.Subject, Body = email.Body,
            IsBodyHtml = true, BodyEncoding = Encoding.UTF8, SubjectEncoding = Encoding.UTF8 };
        using (message)
        {
            message.To.Add(new MailAddress(email.To, email.ToName));
            if (email.AttachmentContent is not null && !string.IsNullOrWhiteSpace(email.AttachmentName))
            {
                var attachment = new Attachment(new MemoryStream(email.AttachmentContent), email.AttachmentName,
                    email.AttachmentContentType ?? "application/octet-stream");
                message.Attachments.Add(attachment);
            }
            using var client = new SmtpClient(configuration["Email:Smtp:Host"]
                ?? throw new InvalidOperationException("Email:Smtp:Host is required."),
                configuration.GetValue<int>("Email:Smtp:Port"))
                { EnableSsl = configuration.GetValue<bool>("Email:Smtp:EnableSsl") };
            var username = configuration["Email:Smtp:Username"];
            if (!string.IsNullOrWhiteSpace(username)) client.Credentials = new NetworkCredential(username, configuration["Email:Smtp:Password"]);
            await client.SendMailAsync(message, cancellationToken);
        }
    }
}

public sealed class SendGridNotificationSender(HttpClient client, IConfiguration configuration) : INotificationSender
{
    public async Task SendAsync(NotificationEmail email, CancellationToken cancellationToken)
    {
        var key = configuration["Notifications:SendGrid:ApiKey"];
        if (string.IsNullOrWhiteSpace(key)) throw new InvalidOperationException("SendGrid API key is not configured.");
        var from = configuration["Email:FromAddress"] ?? throw new InvalidOperationException("Email:FromAddress is required.");
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.sendgrid.com/v3/mail/send");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", key);
        request.Content = System.Net.Http.Json.JsonContent.Create(new
        {
            personalizations = new[] { new { to = new[] { new { email = email.To, name = email.ToName } } } },
            from = new { email = from, name = configuration["Email:FromName"] ?? "CakeShop" }, subject = email.Subject,
            content = new[] { new { type = "text/html", value = email.Body } },
            attachments = email.AttachmentContent is null ? null : new[]
            {
                new { content = Convert.ToBase64String(email.AttachmentContent), type = email.AttachmentContentType ?? "application/octet-stream",
                    filename = email.AttachmentName ?? "report", disposition = "attachment" }
            }
        });
        using var response = await client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }
}

public sealed class ConfiguredNotificationSender(SmtpNotificationSender smtp, SendGridNotificationSender sendGrid,
    IConfiguration configuration, ISmsNotificationSender sms, IWhatsAppNotificationSender whatsApp) : INotificationSender
{
    public Task SendAsync(NotificationEmail email, CancellationToken cancellationToken) =>
        string.Equals(configuration["Notifications:Provider"], "SendGrid", StringComparison.OrdinalIgnoreCase)
            ? sendGrid.SendAsync(email, cancellationToken) : smtp.SendAsync(email, cancellationToken);

    public Task SendAsync(string channel, NotificationMessage message, CancellationToken cancellationToken) => channel switch
    {
        "Email" => SendAsync(new NotificationEmail(message.To, message.ToName, message.Subject, message.Body), cancellationToken),
        "Sms" => sms.SendAsync(message, cancellationToken),
        "WhatsApp" => whatsApp.SendAsync(message, cancellationToken),
        _ => throw new NotSupportedException($"Notification channel '{channel}' is not supported.")
    };
}

public sealed class FeatureFlaggedSmsNotificationSender(IConfiguration configuration) : ISmsNotificationSender
{
    public Task SendAsync(NotificationMessage message, CancellationToken cancellationToken)
    {
        if (string.Equals(configuration["Notifications:Sms:Provider"], "Sandbox", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(configuration["Notifications:Sms:Provider"], "Fake", StringComparison.OrdinalIgnoreCase) ||
            !configuration.GetValue<bool>("Notifications:Sms:Enabled")) return Task.CompletedTask;
        throw new NotSupportedException("SMS provider is enabled but not configured.");
    }
}

public sealed class FeatureFlaggedWhatsAppNotificationSender(IConfiguration configuration) : IWhatsAppNotificationSender
{
    public Task SendAsync(NotificationMessage message, CancellationToken cancellationToken)
    {
        if (string.Equals(configuration["Notifications:WhatsApp:Provider"], "Sandbox", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(configuration["Notifications:WhatsApp:Provider"], "Fake", StringComparison.OrdinalIgnoreCase) ||
            !configuration.GetValue<bool>("Notifications:WhatsApp:Enabled")) return Task.CompletedTask;
        throw new NotSupportedException("WhatsApp provider is enabled but not configured.");
    }
}

public sealed class NotificationTemplateSeeder(AppDbContext db, TenantContext tenant)
{
    private static readonly (string Key, string Subject, string Body)[] Defaults =
    [
        ("order-placed", "Order {{orderNumber}} received", "<p>Hello {{name}}, we received order {{orderNumber}} for {{amount}}.</p><p><a href=\"{{orderUrl}}\">View order</a></p>"),
        ("payment-received", "Payment received for {{orderNumber}}", "<p>Hello {{name}}, we received {{amount}} for order {{orderNumber}}.</p><p><a href=\"{{orderUrl}}\">View order</a></p>"),
        ("payment-failed", "Payment issue for {{orderNumber}}", "<p>Hello {{name}}, your payment for order {{orderNumber}} could not be completed. {{message}}</p><p><a href=\"{{orderUrl}}\">View order</a></p>"),
        ("payment-under-review", "Transfer proof received for {{orderNumber}}", "<p>Hello {{name}}, we received your transfer proof for order {{orderNumber}}. It is under review.</p><p><a href=\"{{orderUrl}}\">View order</a></p>"),
        ("order-confirmed", "Order {{orderNumber}} confirmed", "<p>Hello {{name}}, order {{orderNumber}} is confirmed.</p><p><a href=\"{{orderUrl}}\">View order</a></p>"),
        ("production-started", "Production started for {{orderNumber}}", "<p>Hello {{name}}, production has started for order {{orderNumber}}.</p><p><a href=\"{{orderUrl}}\">View order</a></p>"),
        ("order-ready", "Order {{orderNumber}} is ready", "<p>Hello {{name}}, order {{orderNumber}} is ready. {{pickupCode}}</p><p><a href=\"{{orderUrl}}\">View order</a></p>"),
        ("delivery-out-for-delivery", "Order {{orderNumber}} is out for delivery", "<p>Hello {{name}}, order {{orderNumber}} is on its way.</p><p><a href=\"{{orderUrl}}\">View order</a></p>"),
        ("delivery-delivered", "Order {{orderNumber}} was delivered", "<p>Hello {{name}}, order {{orderNumber}} was delivered.</p><p><a href=\"{{orderUrl}}\">View order</a></p>"),
        ("order-collected", "Order {{orderNumber}} was collected", "<p>Hello {{name}}, order {{orderNumber}} was collected.</p><p><a href=\"{{orderUrl}}\">View order</a></p>"),
        ("review-request", "How was order {{orderNumber}}?", "<p>Hello {{name}}, thank you for choosing us. Your order {{orderNumber}} is complete. Please share a review of the products you enjoyed.</p><p><a href=\"{{orderUrl}}\">Review your order</a></p>"),
        ("issue-received", "We received your support case {{ticketNumber}}", "<p>Hello {{name}}, our care team received your report for {{ticketNumber}}. {{message}}</p><p><a href=\"{{orderUrl}}\">View your order and case</a></p>"),
        ("issue-resolved", "Your support case {{ticketNumber}} was resolved", "<p>Hello {{name}}, your case {{ticketNumber}} has been resolved. {{message}}</p><p><a href=\"{{orderUrl}}\">View your order and case</a></p>"),
        ("support-reply", "A reply on support case {{ticketNumber}}", "<p>Hello {{name}}, our care team replied to {{ticketNumber}}. {{message}}</p><p><a href=\"{{orderUrl}}\">View your support case</a></p>"),
        ("order-cancelled", "Order {{orderNumber}} was cancelled", "<p>Hello {{name}}, order {{orderNumber}} was cancelled. {{note}}</p><p><a href=\"{{orderUrl}}\">View order</a></p>"),
        ("cancellation-requested", "Cancellation requested for {{orderNumber}}", "<p>Hello {{name}}, we received your cancellation request for order {{orderNumber}}.</p><p><a href=\"{{orderUrl}}\">View order</a></p>"),
        ("cancellation-approved", "Cancellation approved for {{orderNumber}}", "<p>Hello {{name}}, the cancellation request for order {{orderNumber}} was approved. {{note}}</p><p><a href=\"{{orderUrl}}\">View order</a></p>"),
        ("cancellation-rejected", "Cancellation update for {{orderNumber}}", "<p>Hello {{name}}, the cancellation request for order {{orderNumber}} was not approved. {{note}}</p><p><a href=\"{{orderUrl}}\">View order</a></p>"),
        ("refund-requested", "Refund requested for {{orderNumber}}", "<p>Hello {{name}}, a refund of {{amount}} for order {{orderNumber}} has been requested. You will be notified when it is reviewed.</p><p><a href=\"{{orderUrl}}\">View order</a></p>"),
        ("refund-approved", "Refund approved for {{orderNumber}}", "<p>Hello {{name}}, a refund of {{amount}} for order {{orderNumber}} has been approved and is awaiting processing.</p><p><a href=\"{{orderUrl}}\">View order</a></p>"),
        ("refund-rejected", "Refund request update for {{orderNumber}}", "<p>Hello {{name}}, the refund request of {{amount}} for order {{orderNumber}} was not approved. {{message}}</p><p><a href=\"{{orderUrl}}\">View order</a></p>"),
        ("refund-issued", "Refund issued for {{orderNumber}}", "<p>Hello {{name}}, a refund of {{amount}} for order {{orderNumber}} has been issued.</p><p><a href=\"{{orderUrl}}\">View order</a></p>"),
        ("refund-failed", "Refund processing update for {{orderNumber}}", "<p>Hello {{name}}, we could not complete the refund of {{amount}} for order {{orderNumber}}. {{message}}</p><p><a href=\"{{orderUrl}}\">View order</a></p>"),
        ("order-at-risk", "Order {{orderNumber}} may be at risk", "<p>Order {{orderNumber}} has not reached its expected milestone and is due soon. Current status: {{status}}.</p><p><a href=\"{{orderUrl}}\">Open order</a></p>"),
        ("order-late", "Order {{orderNumber}} is late", "<p>Order {{orderNumber}} has passed its expected milestone. Current status: {{status}}.</p><p><a href=\"{{orderUrl}}\">Open order</a></p>"),
        ("order-updated", "Update to order {{orderNumber}}", "<p>Hello {{name}}, your order {{orderNumber}} has been updated. Current status: {{status}}. {{note}}</p>"),
        ("collection-ready", "Order {{orderNumber}} is ready for pickup", "<p>Hello {{name}}, order {{orderNumber}} has passed collection checks. Your pickup code is {{pickupCode}}.</p><p><a href=\"{{orderUrl}}\">View order</a></p>"),
        ("delivery-eta", "Order {{orderNumber}} is on its way", "<p>Hello {{name}}, order {{orderNumber}} is scheduled for delivery at {{eta}}. Your delivery code is {{deliveryOtp}}.</p>"),
        ("delivery-update", "Delivery update for {{orderNumber}}", "<p>Hello {{name}}, there is an update to your delivery for order {{orderNumber}}. {{note}} New ETA: {{eta}}.</p>"),
        ("welcome", "Welcome to {{tenantName}}", "<p>Welcome {{name}} to {{tenantName}}.</p>"),
        ("joined-business", "You joined {{tenantName}}", "<p>Hello {{name}}, your customer account is now linked to {{tenantName}}.</p>"),
        ("customer-verification", "Your CakeShop verification code", "<p>Hello {{name}}, use code <strong>{{code}}</strong> to verify {{contact}}. It expires in 10 minutes.</p>"),
        ("special-date-reminder", "An upcoming special date", "<p>Hello {{name}}, your {{occasion}} is coming up on {{date}}.</p>")
    ];

    public async Task SeedAllAsync(CancellationToken cancellationToken)
    {
        var tenantIds = await db.Tenants.AsNoTracking().Select(x => x.Id).ToListAsync(cancellationToken);
        foreach (var tenantId in tenantIds)
            await SeedTenantAsync(tenantId, cancellationToken);
        tenant.Dispose();
    }

    public async Task SeedTenantAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        tenant.Set(null, tenantId);
        foreach (var item in Defaults)
        {
            foreach (var channel in new[] { "Email", "Sms", "WhatsApp" })
            {
                if (await db.NotificationTemplates.AnyAsync(x => x.EventKey == item.Key && x.Channel == channel, cancellationToken)) continue;
                var body = channel == "Email" ? item.Body : System.Text.RegularExpressions.Regex.Replace(item.Body, "<[^>]+>", " ");
                db.NotificationTemplates.Add(new NotificationTemplate { EventKey = item.Key, Channel = channel,
                    SubjectTemplate = item.Subject, BodyTemplate = body, IsActive = true });
            }
        }
        foreach (var (key, subject, body) in new[] {
            ("low-stock", "Low stock: {{ingredient}}", "{{ingredient}} at {{branch}} is below its reorder level ({{quantity}} remaining)."),
            ("birthday-reminder", "A birthday is coming up", "Hello {{name}}, {{occasion}} is coming up on {{date}}.") })
        {
            foreach (var channel in new[] { "Email", "Sms", "WhatsApp" })
                if (!await db.NotificationTemplates.AnyAsync(x => x.EventKey == key && x.Channel == channel, cancellationToken))
                    db.NotificationTemplates.Add(new NotificationTemplate { EventKey = key, Channel = channel, SubjectTemplate = subject,
                        BodyTemplate = channel == "Email" ? $"<p>{body}</p>" : body, IsActive = true });
        }
        await db.SaveChangesAsync(cancellationToken);
    }
}
