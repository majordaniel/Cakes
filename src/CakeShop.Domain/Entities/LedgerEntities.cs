using CakeShop.Domain.Common;

namespace CakeShop.Domain.Entities;

public sealed class LedgerAccount : TenantEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public bool IsSystem { get; set; } = true;
    public bool IsActive { get; set; } = true;
}

public sealed class LedgerEntry : TenantEntity
{
    public Guid LedgerAccountId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? OrderId { get; set; }
    public Guid? PaymentId { get; set; }
    public Guid? RefundRecordId { get; set; }
    public Guid? ExpenseId { get; set; }
    public Guid? WalletTransactionId { get; set; }
    public Guid? ReversalOfEntryId { get; set; }
    public string SourceType { get; set; } = string.Empty;
    public Guid SourceId { get; set; }
    public string PostingKey { get; set; } = string.Empty;
    public int PostingLine { get; set; }
    public string Memo { get; set; } = string.Empty;
    public DateOnly EntryDate { get; set; }
    public string Currency { get; set; } = "NGN";
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
}
