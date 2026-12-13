namespace CakeShop.Application.Notifications;

public sealed record NotificationTemplateDto(Guid Id, string EventKey, string Channel, string SubjectTemplate, string BodyTemplate, bool IsActive);
public sealed record NotificationTemplateRequest(string EventKey, string Channel, string SubjectTemplate, string BodyTemplate, bool IsActive);
public sealed record NotificationPreviewRequest(string SubjectTemplate, string BodyTemplate, IReadOnlyDictionary<string, string?> Values);
public sealed record NotificationTestSendRequest(Guid TemplateId, string Recipient, string RecipientName, IReadOnlyDictionary<string, string?> Values);
public sealed record NotificationLogDto(Guid Id, string EventKey, string Channel, string Recipient, string RecipientName, string Subject,
    string Status, int AttemptCount, int MaxAttempts, DateTime? NextAttemptAtUtc, DateTime? SentAtUtc, string? FailureReason, string? LastError);
public sealed record NotificationChannelFlags(bool SmsEnabled, bool WhatsAppEnabled);
public sealed record NotificationChannelFlagsRequest(bool SmsEnabled, bool WhatsAppEnabled);
public sealed record StaffNotificationPreferencesDto(bool EmailEnabled, bool SmsEnabled, bool WhatsAppEnabled, bool InAppEnabled);
public sealed record StaffNotificationPreferencesRequest(bool EmailEnabled, bool SmsEnabled, bool WhatsAppEnabled, bool InAppEnabled);
