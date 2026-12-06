namespace CakeShop.Application.Reports;

public sealed record ReportQuery(DateOnly From, DateOnly To, Guid? BranchId = null, int Page = 1, int PageSize = 50,
    string? GroupBy = null, string? Metric = null);

public sealed record ReportRow(string Key, decimal Value, int Count, string? Label = null, Guid? BranchId = null,
    Guid? EntityId = null, decimal? SecondaryValue = null, string? Detail = null);

public sealed record ReportResult(string ReportType, DateOnly From, DateOnly To, Guid? BranchId,
    IReadOnlyDictionary<string, decimal> Summary, IReadOnlyList<ReportRow> Items, int Page, int PageSize, long TotalCount,
    string? Message = null);

public sealed record SavedReportRequest(string ReportType, DateOnly From, DateOnly To, Guid? BranchId,
    string? GroupBy, string? Metric, string Format, string Email, DateTime DeliverAtUtc);

public sealed record SavedReportResponse(Guid Id, string ReportType, DateOnly From, DateOnly To, Guid? BranchId,
    string? GroupBy, string? Metric, string Format, string Email, DateTime DeliverAtUtc,
    string Status, string? LastError, DateTime? SentAtUtc);
