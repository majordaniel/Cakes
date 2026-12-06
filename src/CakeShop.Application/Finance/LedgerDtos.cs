namespace CakeShop.Application.Finance;

public sealed record LedgerEntryResponse(Guid Id, DateOnly EntryDate, Guid? BranchId, string AccountCode,
    string AccountName, decimal Debit, decimal Credit, string Currency, string SourceType, Guid SourceId,
    string Memo, string? OrderNumber, string? PaymentReference, string? RefundReason, Guid? ExpenseId, Guid? ReversalOfEntryId);

public sealed record LedgerPage(IReadOnlyList<LedgerEntryResponse> Items, int Page, int PageSize, int TotalCount);

public sealed record LedgerAccountResponse(Guid Id, string Code, string Name, string Category, bool IsActive);

public sealed record LedgerPostResult(bool IsSuccess, string? ErrorCode = null, string? ErrorMessage = null)
{
    public static LedgerPostResult Success() => new(true);
    public static LedgerPostResult Failure(string code, string message) => new(false, code, message);
}
