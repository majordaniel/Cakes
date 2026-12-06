namespace CakeShop.Application.Abstractions;

public sealed record NotificationEmail(string To, string ToName, string Subject, string Body,
    byte[]? AttachmentContent = null, string? AttachmentName = null, string? AttachmentContentType = null);
public sealed record NotificationMessage(string To, string ToName, string Subject, string Body);

public interface INotificationSender
{
    Task SendAsync(NotificationEmail email, CancellationToken cancellationToken);
}

public interface ISmsNotificationSender
{
    Task SendAsync(NotificationMessage message, CancellationToken cancellationToken);
}

public interface IWhatsAppNotificationSender
{
    Task SendAsync(NotificationMessage message, CancellationToken cancellationToken);
}

public interface INotificationQueue
{
    Task QueueAsync(string eventKey, string? email, string? name, IReadOnlyDictionary<string, string?> values,
        CancellationToken cancellationToken, string? deduplicationKey = null);
}

public interface INotificationScheduler
{
    Task ScheduleAsync(Guid tenantId, Guid notificationId, TimeSpan delay, CancellationToken cancellationToken);
}
