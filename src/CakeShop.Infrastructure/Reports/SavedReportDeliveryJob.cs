using CakeShop.Application.Abstractions;
using CakeShop.Application.Reports;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CakeShop.Infrastructure.Reports;

public sealed class SavedReportDeliveryJob(IServiceScopeFactory scopeFactory)
{
    public async Task SendAsync(Guid tenantId, Guid reportId, CancellationToken cancellationToken = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Set(null, tenantId);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var saved = await db.SavedReports.SingleOrDefaultAsync(x => x.Id == reportId, cancellationToken);
        if (saved is null || saved.Status is not ("Scheduled" or "Failed")) return;
        saved.Status = "Sending";
        await db.SaveChangesAsync(cancellationToken);
        try
        {
            var service = scope.ServiceProvider.GetRequiredService<ReportService>();
            var result = await service.GetScheduledAsync(saved.ReportType, new(saved.From, saved.To, saved.BranchId, 1, 200, saved.GroupBy, saved.Metric), cancellationToken)
                ?? throw new InvalidOperationException("Saved report access is no longer valid.");
            var all = result.Items.ToList();
            for (var page = 2; all.Count < result.TotalCount; page++)
            {
                var next = await service.GetScheduledAsync(saved.ReportType, new(saved.From, saved.To, saved.BranchId, page, 200, saved.GroupBy, saved.Metric), cancellationToken)
                    ?? throw new InvalidOperationException("Saved report access is no longer valid.");
                all.AddRange(next.Items);
            }
            var bytes = ReportExport.Build(result with { Items = all, PageSize = all.Count }, saved.Format);
            var ext = saved.Format;
            await scope.ServiceProvider.GetRequiredService<INotificationSender>().SendAsync(new(saved.Email, "", $"CakeShop {saved.ReportType} report",
                $"Your scheduled {saved.ReportType} report for {saved.From:yyyy-MM-dd} to {saved.To:yyyy-MM-dd} is attached.",
                bytes, $"{saved.ReportType}-{saved.From:yyyyMMdd}-{saved.To:yyyyMMdd}.{ext}", saved.Format == "pdf" ? "application/pdf" : saved.Format == "xlsx" ? "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" : "text/csv"), cancellationToken);
            saved.Status = "Sent"; saved.SentAtUtc = DateTime.UtcNow; saved.LastError = null;
        }
        catch (Exception ex)
        {
            saved.Status = "Failed"; saved.LastError = ex.Message.Length > 1000 ? ex.Message[..1000] : ex.Message;
            throw;
        }
        finally { await db.SaveChangesAsync(cancellationToken); }
    }
}
