using CakeShop.Domain.Common;

namespace CakeShop.Domain.Entities;

public sealed class NotificationTemplate : TenantEntity
{
    public string EventKey { get; set; } = string.Empty;
    public string Channel { get; set; } = "Email";
    public string SubjectTemplate { get; set; } = string.Empty;
    public string BodyTemplate { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public sealed class NotificationLog : TenantEntity
{
    public string EventKey { get; set; } = string.Empty;
    public string Channel { get; set; } = "Email";
    public bool EmailFallbackAllowed { get; set; } = true;
    public string? DeduplicationKey { get; set; }
    public string RecipientEmail { get; set; } = string.Empty;
    public string RecipientAddress { get; set; } = string.Empty;
    public string RecipientName { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending";
    public int AttemptCount { get; set; }
    public int MaxAttempts { get; set; } = 5;
    public DateTime? NextAttemptAtUtc { get; set; }
    public DateTime? SentAtUtc { get; set; }
    public string? LastError { get; set; }
    public string? FailureReason { get; set; }
}

public sealed class StaffNotificationPreference : TenantEntity
{
    public Guid UserId { get; set; }
    public bool EmailEnabled { get; set; } = true;
    public bool SmsEnabled { get; set; }
    public bool WhatsAppEnabled { get; set; }
    public bool InAppEnabled { get; set; } = true;
}
