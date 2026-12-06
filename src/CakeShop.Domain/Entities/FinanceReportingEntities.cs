using CakeShop.Domain.Common;

namespace CakeShop.Domain.Entities;

public sealed class FinancePeriod : TenantEntity
{
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public bool IsLocked { get; set; } = true;
    public Guid? ClosedByUserId { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public Guid? ReopenedByUserId { get; set; }
    public DateTime? ReopenedAtUtc { get; set; }
    public string? ReopenReason { get; set; }
}

public sealed class BankStatementImport : TenantEntity
{
    public string Kind { get; set; } = "Bank";
    public string FileName { get; set; } = string.Empty;
    public string FileHash { get; set; } = string.Empty;
    public Guid? ImportedByUserId { get; set; }
    public DateTime ImportedAtUtc { get; set; } = DateTime.UtcNow;
    public ICollection<BankStatementLine> Lines { get; set; } = new List<BankStatementLine>();
}

public sealed class BankStatementLine : TenantEntity
{
    public Guid ImportId { get; set; }
    public DateOnly StatementDate { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "NGN";
    public string Reference { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Status { get; set; } = "Unmatched";
    public Guid? MatchedPaymentId { get; set; }
    public Guid? MatchedLedgerEntryId { get; set; }
    public DateTime? MatchedAtUtc { get; set; }
    public Guid? MatchedByUserId { get; set; }
}
