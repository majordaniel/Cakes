using CakeShop.Domain.Enums;

namespace CakeShop.Application.Finance;

public sealed record ExpenseCategoryRequest(string Name, string Code, string? Description, bool IsActive = true);
public sealed record ExpenseCategoryResponse(Guid Id, string Name, string Code, string? Description, bool IsActive);
public sealed record ExpenseRequest(Guid BranchId, Guid ExpenseCategoryId, decimal Amount, DateOnly ExpenseDate,
    string Vendor, string? Description, string PaidFrom = "Cash");
public sealed record ExpenseResponse(Guid Id, Guid BranchId, Guid ExpenseCategoryId, string CategoryName,
    decimal Amount, DateOnly ExpenseDate, string Vendor, string? Description, string PaidFrom,
    string? ReceiptUrl, string? ReceiptFileName, ExpenseStatus Status, Guid? CreatedByUserId,
    Guid? ApprovedByUserId, Guid? RejectedByUserId, DateTime? ApprovedAtUtc, DateTime? RejectedAtUtc,
    string? DecisionNote);
public sealed record ExpenseDecisionRequest(string? Note);
public sealed record ExpenseApprovalLimitRequest(decimal Amount);
public sealed record ExpenseApprovalLimitResponse(decimal Amount);

public sealed record CashUpRequest(Guid BranchId, DateOnly BusinessDate, decimal CountedAmount);
public sealed record CashUpResponse(Guid Id, Guid BranchId, DateOnly BusinessDate, decimal ExpectedCash,
    decimal CountedAmount, decimal Variance, string Currency, string Status, Guid? ClosedByUserId,
    Guid? ApprovedByUserId, DateTime ClosedAtUtc, DateTime? ApprovedAtUtc, string? ApprovalNote);
public sealed record CashUpDecisionRequest(string? Note);
public sealed record CashUpVarianceThresholdRequest(decimal Amount);
public sealed record CashUpVarianceThresholdResponse(decimal Amount);
