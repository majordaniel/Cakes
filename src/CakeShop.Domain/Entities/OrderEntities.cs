using CakeShop.Domain.Common;
using CakeShop.Domain.Enums;

namespace CakeShop.Domain.Entities;

public sealed class Order : TenantEntity, IBranchScoped
{
    public string OrderNumber { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public string IdempotencyScopeHash { get; set; } = string.Empty;
    public string CheckoutRequestHash { get; set; } = string.Empty;
    public Guid? CustomerId { get; set; }
    public Guid SourceCartId { get; set; }
    public Guid BranchId { get; set; }
    public string Channel { get; set; } = "Web";
    public string FulfilmentType { get; set; } = "pickup";
    public Guid? DeliveryZoneId { get; set; }
    public DateOnly RequestedDate { get; set; }
    public Guid TimeSlotId { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Draft;
    public OrderPaymentStatus PaymentStatus { get; private set; } = OrderPaymentStatus.Unpaid;
    public decimal Subtotal { get; set; }
    public decimal DiscountTotal { get; set; }
    public Guid? CouponId { get; set; }
    public string? CouponCodeSnapshot { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal GrandTotal { get; set; }
    public decimal AmountPaid { get; private set; }
    public decimal BalanceDue { get; private set; }
    public decimal MinimumDepositAmount { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public string? RecipientName { get; set; }
    public string? RecipientPhone { get; set; }
    public string? DeliveryAddressSnapshot { get; set; }
    public string? GiftMessage { get; set; }
    public string? Notes { get; set; }
    public DateTime? PaymentExpiresAtUtc { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    public string? CancelledBy { get; set; }
    public DateTime? ClosedAt { get; set; }
    public string? ClosedBy { get; set; }
    public DateTime? AutoCloseAt { get; set; }
    public bool HasOpenIssue { get; set; }

    public void ApplyConfirmedPaymentTotal(decimal confirmedAmount)
    {
        if (confirmedAmount < 0 || confirmedAmount > GrandTotal)
            throw new ArgumentOutOfRangeException(nameof(confirmedAmount), "Confirmed payments must be between zero and the order total.");
        AmountPaid = decimal.Round(confirmedAmount, 2, MidpointRounding.AwayFromZero);
        BalanceDue = decimal.Round(GrandTotal - AmountPaid, 2, MidpointRounding.AwayFromZero);
        PaymentStatus = AmountPaid == 0m ? OrderPaymentStatus.Unpaid :
            BalanceDue == 0m ? OrderPaymentStatus.Paid : OrderPaymentStatus.PartPaid;
    }

    public void ApplyPaymentTotals(decimal confirmedAmount, decimal refundedAmount)
    {
        ApplyConfirmedPaymentTotal(confirmedAmount);
        if (confirmedAmount > 0m && refundedAmount >= confirmedAmount) PaymentStatus = OrderPaymentStatus.Refunded;
        else if (refundedAmount > 0m) PaymentStatus = OrderPaymentStatus.PartRefunded;
    }
}

public sealed class OrderItem : TenantEntity
{
    public Guid OrderId { get; set; }
    public Guid ProductId { get; set; }
    public string ProductNameSnapshot { get; set; } = string.Empty;
    public string ProductSlugSnapshot { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPriceSnapshot { get; set; }
    public decimal LineTotalSnapshot { get; set; }
    public decimal DepositPercentSnapshot { get; set; }
    public string? MessageOnCake { get; set; }
    public string? DesignNotes { get; set; }
}

public sealed class OrderItemOption : TenantEntity
{
    public Guid OrderItemId { get; set; }
    public Guid? OptionValueId { get; set; }
    public string GroupNameSnapshot { get; set; } = string.Empty;
    public string ValueNameSnapshot { get; set; } = string.Empty;
    public string KindSnapshot { get; set; } = string.Empty;
    public decimal PriceAdjustmentSnapshot { get; set; }
    public int ProductionUnitsDeltaSnapshot { get; set; }
}

public sealed class OrderItemAddOn : TenantEntity
{
    public Guid OrderItemId { get; set; }
    public Guid? AddOnId { get; set; }
    public string NameSnapshot { get; set; } = string.Empty;
    public decimal UnitPriceSnapshot { get; set; }
}

public sealed class OrderAttachment : TenantEntity
{
    public Guid OrderId { get; set; }
    public Guid? OrderItemId { get; set; }
    public string Url { get; set; } = string.Empty;
    public string Kind { get; set; } = "ReferenceImage";
    public string? FileName { get; set; }
}

public sealed class OrderStatusHistory : TenantEntity
{
    public Guid OrderId { get; set; }
    public OrderStatus? PreviousStatus { get; set; }
    public OrderStatus NewStatus { get; set; }
    public Guid? ChangedByUserId { get; set; }
    public Guid? ChangedByCustomerId { get; set; }
    public string ActorType { get; set; } = "System";
    public string? Reason { get; set; }
    public DateTime ChangedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class OrderNote : TenantEntity
{
    public Guid OrderId { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public Guid? CreatedByCustomerId { get; set; }
    public bool IsCustomerVisible { get; set; }
    public string Body { get; set; } = string.Empty;
}

public sealed class Sequence : TenantEntity
{
    public string Name { get; set; } = string.Empty;
    public int PeriodYear { get; set; }
    public long NextValue { get; set; } = 1;
}

public sealed class RefundRecord : TenantEntity
{
    public Guid OrderId { get; set; }
    public Guid? PaymentId { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Destination { get; set; } = "OriginalPaymentMethod";
    public RefundRecordStatus Status { get; set; } = RefundRecordStatus.Requested;
    public Guid? RequestedByUserId { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public Guid? ReviewedByUserId { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public string? ReviewNote { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public string RequestHash { get; set; } = string.Empty;
    public string? DecisionIdempotencyKey { get; set; }
    public string? ExecutionIdempotencyKey { get; set; }
    public string? ExecutionMethod { get; set; }
    public string? ExecutionReference { get; set; }
    public string? FailureReason { get; set; }
    public DateTime? ProcessedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class OrderCancellationRequest : TenantEntity
{
    public Guid OrderId { get; set; }
    public Guid CustomerId { get; set; }
    public string RequestKind { get; set; } = "Request";
    public string Reason { get; set; } = string.Empty;
    public decimal QuotedRefundAmount { get; set; }
    public decimal QuotedFeeAmount { get; set; }
    public string RefundDestination { get; set; } = "OriginalPaymentMethod";
    public string PolicySnapshot { get; set; } = "Full";
    public string Status { get; set; } = "Pending";
    public string IdempotencyKey { get; set; } = string.Empty;
    public string RequestHash { get; set; } = string.Empty;
    public string? DecisionIdempotencyKey { get; set; }
    public Guid? RefundRecordId { get; set; }
    public Guid? DecidedByUserId { get; set; }
    public DateTime? DecidedAtUtc { get; set; }
    public string? DecisionNote { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class OrderChangeRequest : TenantEntity
{
    public Guid OrderId { get; set; }
    public Guid CustomerId { get; set; }
    public string Details { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending";
    public string IdempotencyKey { get; set; } = string.Empty;
    public string RequestHash { get; set; } = string.Empty;
    public string? DecisionIdempotencyKey { get; set; }
    public Guid? DecidedByUserId { get; set; }
    public DateTime? DecidedAtUtc { get; set; }
    public string? DecisionNote { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class OrderIssueReport : TenantEntity
{
    public Guid OrderId { get; set; }
    public Guid CustomerId { get; set; }
    public Guid? SupportTicketId { get; set; }
    public string Type { get; set; } = "Other";
    public string Description { get; set; } = string.Empty;
    public string PhotosJson { get; set; } = "[]";
    public string Status { get; set; } = "Open";
    public Guid? ResolvedByUserId { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
    public string? Resolution { get; set; }
}

