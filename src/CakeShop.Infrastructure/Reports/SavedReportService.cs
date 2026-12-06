using CakeShop.Application.Abstractions;
using CakeShop.Application.Reports;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.Reports;

public sealed class SavedReportService(AppDbContext db, ReportService reports, IReportScheduler jobs, ICurrentUser user)
{
    public async Task<IReadOnlyList<SavedReportResponse>> ListAsync(CancellationToken ct)
    {
        var items = await db.SavedReports.AsNoTracking().OrderByDescending(x => x.DeliverAtUtc).ToListAsync(ct);
        var visible = new List<SavedReportResponse>();
        foreach (var x in items)
            if (reports.CanView(x.ReportType) && (!x.BranchId.HasValue || await reports.CanAccessBranchAsync(x.BranchId.Value, ct)))
                visible.Add(ToResponse(x));
        return visible;
    }

    public async Task<(SavedReportResponse? Report, string? Error)> ScheduleAsync(SavedReportRequest request, CancellationToken ct)
    {
        if (request.From > request.To || request.DeliverAtUtc <= DateTime.UtcNow ||
            !System.Net.Mail.MailAddress.TryCreate(request.Email, out _) ||
            request.Format.ToLowerInvariant() is not ("csv" or "xlsx" or "pdf")) return (null, "INVALID_SAVED_REPORT");
        if (!reports.CanView(request.ReportType)) return (null, "FORBIDDEN");
        if (request.BranchId.HasValue && !await reports.CanAccessBranchAsync(request.BranchId.Value, ct)) return (null, "BRANCH_NOT_FOUND");
        var tenantId = db.CurrentTenantId;
        if (!tenantId.HasValue) return (null, "TENANT_REQUIRED");
        var reportType = request.ReportType.Trim().ToLowerInvariant();
        if (await reports.GetAsync(reportType, new(request.From, request.To, request.BranchId, 1, 1, request.GroupBy, request.Metric), ct) is null)
            return (null, "INVALID_REPORT");
        var entity = new SavedReport { ReportType = reportType, From = request.From, To = request.To, BranchId = request.BranchId,
            GroupBy = request.GroupBy, Metric = request.Metric, Format = request.Format.ToLowerInvariant(), Email = request.Email.Trim(),
            DeliverAtUtc = DateTime.SpecifyKind(request.DeliverAtUtc, DateTimeKind.Utc),
            CreatedByUserId = Guid.TryParse(user.UserId, out var actor) ? actor : null };
        db.SavedReports.Add(entity);
        await db.SaveChangesAsync(ct);
        entity.HangfireJobId = jobs.Schedule(tenantId.Value, entity.Id, entity.DeliverAtUtc);
        await db.SaveChangesAsync(ct);
        return (ToResponse(entity), null);
    }

    public async Task<(bool Success, string? Error)> CancelAsync(Guid id, CancellationToken ct)
    {
        var report = await db.SavedReports.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (report is null || !reports.CanView(report.ReportType) ||
            (report.BranchId.HasValue && !await reports.CanAccessBranchAsync(report.BranchId.Value, ct))) return (false, "NOT_FOUND");
        if (report.Status is "Sent" or "Cancelled") return (report.Status == "Cancelled", null);
        if (report.HangfireJobId is not null) jobs.Cancel(report.HangfireJobId);
        report.Status = "Cancelled";
        await db.SaveChangesAsync(ct);
        return (true, null);
    }

    private static SavedReportResponse ToResponse(SavedReport x) => new(x.Id, x.ReportType, x.From, x.To, x.BranchId,
        x.GroupBy, x.Metric, x.Format, x.Email, x.DeliverAtUtc, x.Status, x.LastError, x.SentAtUtc);
}
