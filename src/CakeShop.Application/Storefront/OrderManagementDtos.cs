namespace CakeShop.Application.Storefront;

public sealed record AdminOrderQuery(Guid? BranchId = null, string? Status = null, DateOnly? From = null,
    DateOnly? To = null, string? Channel = null, string? FulfilmentType = null, string? Search = null,
    int Page = 1, int PageSize = 20);
public sealed record AdminOrderListItem(Guid Id, string OrderNumber, string? CustomerName, string? CustomerPhone,
    Guid BranchId, string Channel, string FulfilmentType, DateOnly RequestedDate, string Status,
    string PaymentStatus, decimal GrandTotal, decimal AmountPaid, decimal BalanceDue, DateTime CreatedAt);
public sealed record AdminOrderTimelineItem(string? PreviousStatus, string NewStatus, string ActorType,
    string? Reason, DateTime ChangedAtUtc);
public sealed record AdminOrderNote(Guid Id, string Body, bool IsCustomerVisible, Guid? CreatedByUserId, DateTime CreatedAt);
public sealed record AdminOrderAttachment(Guid Id, Guid? OrderItemId, string Url, string Kind, string? FileName, DateTime CreatedAt);
public sealed record AdminOrderLine(Guid Id, Guid ProductId, string ProductName, int Quantity, decimal UnitPrice,
    decimal LineTotal, string? MessageOnCake, string? DesignNotes,
    IReadOnlyList<OrderSnapshotOption> Options, IReadOnlyList<OrderSnapshotAddOn> AddOns);
public sealed record OrderSnapshotOption(string GroupName, string ValueName, string Kind, decimal PriceAdjustment);
public sealed record OrderSnapshotAddOn(string Name, decimal UnitPrice);
public sealed record AdminOrderDetail(Guid Id, string OrderNumber, Guid? CustomerId, string? CustomerName,
    string? CustomerPhone, string? CustomerEmail, Guid BranchId, string Channel, string FulfilmentType,
    Guid? DeliveryZoneId, DateOnly RequestedDate, Guid TimeSlotId, string Status, string PaymentStatus,
    decimal Subtotal, decimal DiscountTotal, decimal DeliveryFee, decimal TaxTotal, decimal GrandTotal,
    decimal AmountPaid, decimal BalanceDue, string? RecipientName, string? RecipientPhone,
    string? DeliveryAddress, string? GiftMessage, string? Notes, DateTime CreatedAt,
    IReadOnlyList<AdminOrderLine> Items, IReadOnlyList<AdminOrderTimelineItem> Timeline,
    IReadOnlyList<AdminOrderNote> OrderNotes, IReadOnlyList<AdminOrderAttachment> Attachments,
    IReadOnlyList<PaymentSummary> Payments);
public sealed record PaymentSummary(Guid Id, string Method, string Provider, string Reference, decimal Amount,
    string Status, DateTime InitiatedAtUtc, DateTime? ConfirmedAtUtc);
public sealed record AssistedCustomerRequest(Guid? CustomerId, string Name, string? Phone, string? Email);
public sealed record OrderCustomerLookupResult(Guid Id, string Name, string? Phone, string? Email, bool HasAccount);
public sealed record AssistedOrderLineRequest(Guid ProductId, IReadOnlyList<Guid> OptionValueIds,
    IReadOnlyList<Guid> AddOnIds, string? MessageOnCake, string? DesignNotes, string? ReferenceImageUrl, int Quantity);
public sealed record AssistedPaymentRequest(string Method, decimal? Amount = null, string? Provider = null, string? Reference = null);
public sealed record AssistedOrderRequest(AssistedCustomerRequest Customer, Guid BranchId, string FulfilmentType,
    Guid? DeliveryZoneId, string? DeliveryAddress, DateOnly RequestedDate, Guid TimeSlotId, string Channel,
    IReadOnlyList<AssistedOrderLineRequest> Items, string? Notes, AssistedPaymentRequest? Payment);
public sealed record AssistedOrderResponse(AdminOrderDetail Order, string? PaymentUrl);
public sealed record TransitionOrderRequest(string Reason);
public sealed record AddOrderNoteRequest(string Body, bool IsCustomerVisible);
public sealed record AddOrderAttachmentRequest(Guid? OrderItemId, string Url, string Kind, string? FileName);
public sealed record EditOrderRequest(string? RecipientName, string? RecipientPhone, string? DeliveryAddress,
    DateOnly? RequestedDate, Guid? TimeSlotId, string? GiftMessage, string? Notes,
    IReadOnlyList<EditOrderItemRequest>? Items, bool ManagerOverride = false, string? OverrideReason = null);
public sealed record EditOrderItemRequest(Guid OrderItemId, string? MessageOnCake, string? DesignNotes);
public sealed record ReassignOrderBranchRequest(Guid BranchId, string Reason);
public sealed record CancelOrderRequest(string Reason);
public sealed record ReviewRefundRequest(string Decision, string? Note);
public sealed record RefundRecordResponse(Guid Id, Guid OrderId, decimal Amount, string Reason, string Status,
    DateTime CreatedAt, Guid? ReviewedByUserId, DateTime? ReviewedAtUtc, string? ReviewNote);
public sealed record AdminOrderPage(IReadOnlyList<AdminOrderListItem> Items, int Page, int PageSize, int TotalCount, int TotalPages);
public sealed record OrderManagementResult<T>(T? Value, string? ErrorCode = null, string? ErrorMessage = null) where T : class
{
    public bool IsSuccess => Value is not null && ErrorCode is null;
    public static OrderManagementResult<T> Success(T value) => new(value);
    public static OrderManagementResult<T> Failure(string code, string message) => new(null, code, message);
}
