namespace CakeShop.Application.Abstractions;

public interface IReportScheduler
{
    string Schedule(Guid tenantId, Guid reportId, DateTime deliverAtUtc);
    bool Cancel(string jobId);
}
