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
    public string? DeduplicationKey { get; set; }
    public string RecipientEmail { get; set; } = string.Empty;
    public string RecipientName { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending";
    public int AttemptCount { get; set; }
    public int MaxAttempts { get; set; } = 5;
    public DateTime? NextAttemptAtUtc { get; set; }
    public DateTime? SentAtUtc { get; set; }
    public string? LastError { get; set; }
}
