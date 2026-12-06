using CakeShop.Domain.Common;
using CakeShop.Domain.Enums;

namespace CakeShop.Domain.Entities;

public sealed class Payment : TenantEntity
{
    public Guid? OrderId { get; set; }
    public Guid? CustomerId { get; set; }
    public PaymentMethod Method { get; set; }
    public string Provider { get; set; } = string.Empty;
    public string Reference { get; set; } = string.Empty;
    public string? PayerReference { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public string IdempotencyScopeHash { get; set; } = string.Empty;
    public string RequestHash { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "NGN";
    public PaymentState Status { get; set; } = PaymentState.Pending;
    public string? PaymentUrl { get; set; }
    public string? AccessCode { get; set; }
    public string? ProofUrl { get; set; }
    public string? FailureReason { get; set; }
    public Guid? ReceivedByUserId { get; set; }
    public Guid? ConfirmedByUserId { get; set; }
    public Guid? ReviewedByUserId { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public DateTime InitiatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ExpiresAtUtc { get; set; }
    public DateTime? ConfirmedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class PaymentTransaction : TenantEntity
{
    public Guid? PaymentId { get; set; }
    public string Provider { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public string? ProviderReference { get; set; }
    public decimal? Amount { get; set; }
    public string? Currency { get; set; }
    public string RawPayload { get; set; } = string.Empty;
    public PaymentTransactionState State { get; set; } = PaymentTransactionState.Received;
    public string? ResultCode { get; set; }
    public DateTime ReceivedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ProcessedAtUtc { get; set; }
}

public sealed class Receipt : TenantEntity
{
    public Guid PaymentId { get; set; }
    public Guid? OrderId { get; set; }
    public string ReceiptNumber { get; set; } = string.Empty;
    public string OrderNumberSnapshot { get; set; } = string.Empty;
    public string CustomerNameSnapshot { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "NGN";
    public string PaymentMethodSnapshot { get; set; } = string.Empty;
    public string PaymentReferenceSnapshot { get; set; } = string.Empty;
    public DateTime IssuedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class Invoice : TenantEntity
{
    public Guid OrderId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public string OrderNumberSnapshot { get; set; } = string.Empty;
    public decimal Subtotal { get; set; }
    public decimal DiscountTotal { get; set; }
    public string? CouponCodeSnapshot { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal GrandTotal { get; set; }
    public string Currency { get; set; } = "NGN";
    public DateTime IssuedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class BankAccount : TenantEntity
{
    public string BankName { get; set; } = string.Empty;
    public string AccountName { get; set; } = string.Empty;
    public string AccountNumber { get; set; } = string.Empty;
    public string? BankCode { get; set; }
    public string Currency { get; set; } = "NGN";
    public string? Instructions { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class WalletAccount : TenantEntity
{
    public Guid CustomerId { get; set; }
    public decimal Balance { get; set; }
    public string Currency { get; set; } = "NGN";
    public byte[] RowVersion { get; set; } = [];
}

public sealed class WalletTransaction : TenantEntity
{
    public Guid WalletAccountId { get; set; }
    public Guid CustomerId { get; set; }
    public string Type { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public decimal BalanceAfter { get; set; }
    public string Reference { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public string RequestHash { get; set; } = string.Empty;
    public Guid? OrderId { get; set; }
    public Guid? RefundRecordId { get; set; }
    public Guid? PaymentId { get; set; }
}
