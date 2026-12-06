using CakeShop.Domain.Common;

namespace CakeShop.Domain.Entities;

public sealed class SavedReport : TenantEntity
{
    public string ReportType { get; set; } = string.Empty;
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public Guid? BranchId { get; set; }
    public string? GroupBy { get; set; }
    public string? Metric { get; set; }
    public string Format { get; set; } = "csv";
    public string Email { get; set; } = string.Empty;
    public DateTime DeliverAtUtc { get; set; }
    public string Status { get; set; } = "Scheduled";
    public string? HangfireJobId { get; set; }
    public string? LastError { get; set; }
    public DateTime? SentAtUtc { get; set; }
    public Guid? CreatedByUserId { get; set; }
}
