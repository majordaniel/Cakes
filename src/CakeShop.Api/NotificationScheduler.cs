using CakeShop.Application.Abstractions;
using CakeShop.Infrastructure;
using Hangfire;

namespace CakeShop.Api;

public sealed class HangfireNotificationScheduler(IBackgroundJobClient client) : INotificationScheduler
{
    public Task ScheduleAsync(Guid tenantId, Guid notificationId, TimeSpan delay, CancellationToken cancellationToken)
    {
        client.Schedule<NotificationDeliveryJob>(job => job.SendAsync(tenantId, notificationId, CancellationToken.None), delay);
        return Task.CompletedTask;
    }
}
