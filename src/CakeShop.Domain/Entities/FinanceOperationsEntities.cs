using CakeShop.Domain.Common;
using CakeShop.Domain.Enums;

namespace CakeShop.Domain.Entities;

public sealed class ExpenseCategory : TenantEntity
{
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class Expense : TenantEntity, IBranchScoped
{
    public Guid BranchId { get; set; }
    public Guid ExpenseCategoryId { get; set; }
    public decimal Amount { get; set; }
    public DateOnly ExpenseDate { get; set; }
    public string Vendor { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string PaidFrom { get; set; } = "Cash";
    public string? ReceiptStorageKey { get; set; }
    public string? ReceiptUrl { get; set; }
    public string? ReceiptFileName { get; set; }
    public ExpenseStatus Status { get; set; } = ExpenseStatus.Pending;
    public Guid? CreatedByUserId { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public Guid? RejectedByUserId { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public DateTime? RejectedAtUtc { get; set; }
    public string? DecisionNote { get; set; }
}

public sealed class CashUp : TenantEntity, IBranchScoped
{
    public Guid BranchId { get; set; }
    public DateOnly BusinessDate { get; set; }
    public decimal ExpectedCash { get; set; }
    public decimal CountedAmount { get; set; }
    public decimal Variance => decimal.Round(CountedAmount - ExpectedCash, 2, MidpointRounding.AwayFromZero);
    public string Currency { get; set; } = "NGN";
    public string Status { get; set; } = "Closed";
    public Guid? ClosedByUserId { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public DateTime ClosedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ApprovedAtUtc { get; set; }
    public string? ApprovalNote { get; set; }
}
