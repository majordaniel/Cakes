namespace CakeShop.Application.Finance;

public sealed class FinancePeriodLockedException(string message) : InvalidOperationException(message);

public sealed record ReconciliationLineResponse(Guid Id, DateOnly Date, decimal Amount, string Currency,
    string Reference, string Description, string Status, string Kind, Guid? PaymentId, Guid? LedgerEntryId);
public sealed record ReconciliationPage(IReadOnlyList<ReconciliationLineResponse> Items, int Page, int PageSize, long TotalCount);
public sealed record ReconciliationSuggestion(Guid TargetId, string TargetType, DateOnly Date, decimal Amount,
    string Currency, string Reference, int DateDistanceDays, bool ReferenceMatch);
public sealed record TaxBranchTotal(Guid? BranchId, decimal TaxCollected, string Currency);
public sealed record TaxSummaryResponse(DateOnly From, DateOnly To, bool TaxEnabled, decimal ConfiguredRate,
    bool PricesIncludeTax, decimal TaxCollected, string Currency, IReadOnlyList<TaxBranchTotal> Branches);
public sealed record OutstandingOrderResponse(Guid OrderId, string OrderNumber, string Customer, Guid BranchId,
    DateOnly OrderedDate, int AgeDays, decimal BalanceDue, string Currency, string AgeBucket);
public sealed record OutstandingSummaryResponse(decimal TotalOutstanding, string Currency,
    IReadOnlyDictionary<string, decimal> Buckets, IReadOnlyList<OutstandingOrderResponse> Orders);
public sealed record FinancePeriodResponse(Guid Id, DateOnly StartDate, DateOnly EndDate, bool IsLocked,
    Guid? ClosedByUserId, DateTime? ClosedAtUtc, Guid? ReopenedByUserId, DateTime? ReopenedAtUtc, string? ReopenReason);
public sealed record FinancePeriodRequest(DateOnly StartDate, DateOnly EndDate);
public sealed record FinancePeriodReopenRequest(string Reason);
