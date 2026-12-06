using CakeShop.Application.Abstractions;
using CakeShop.Infrastructure.Reports;
using Hangfire;

namespace CakeShop.Api;

public sealed class HangfireReportScheduler(IBackgroundJobClient jobs) : IReportScheduler
{
    public string Schedule(Guid tenantId, Guid reportId, DateTime deliverAtUtc) => jobs.Schedule<SavedReportDeliveryJob>(
        job => job.SendAsync(tenantId, reportId, CancellationToken.None), deliverAtUtc - DateTime.UtcNow);

    public bool Cancel(string jobId) => jobs.Delete(jobId);
}
