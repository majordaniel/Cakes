namespace CakeShop.Application.Storefront;

public sealed record CustomerDashboardResponse(string CustomerName, int ActiveOrders, int UpcomingOrders,
    decimal OutstandingBalance, IReadOnlyList<CustomerOrderListItem> RecentOrders);

public sealed record CustomerOrderListItem(Guid Id, string OrderNumber, DateTime CreatedAtUtc, string Status,
    string StatusLabel, string FulfilmentType, string BranchName, DateOnly RequestedDate, decimal GrandTotal,
    decimal BalanceDue, string PaymentStatus, int ItemCount, string? ThumbnailUrl, IReadOnlyList<string> AvailableActions);

public sealed record CustomerOrderListResponse(IReadOnlyList<CustomerOrderListItem> Items, int Page, int PageSize,
    int TotalCount, int TotalPages);

public sealed record CustomerOrderDetailResponse(Guid Id, string OrderNumber, DateTime CreatedAtUtc,
    string Status, string StatusLabel, string PaymentStatus, string FulfilmentType, string BranchName,
    string? BranchAddress, string? BranchPhone, string? DeliveryAddress, DateOnly RequestedDate,
    string SlotStartsAt, string SlotEndsAt, decimal Subtotal, decimal DiscountTotal, decimal DeliveryFee,
    decimal TaxTotal, decimal GrandTotal, decimal AmountPaid, decimal BalanceDue,
    IReadOnlyList<CustomerOrderLineResponse> Items, IReadOnlyList<CustomerOrderTimelineEntry> Timeline,
    IReadOnlyList<CustomerOrderPaymentResponse> Payments, IReadOnlyList<string> AvailableActions);

public sealed record CustomerOrderLineResponse(Guid Id, Guid ProductId, string Name, int Quantity, decimal UnitPrice,
    decimal LineTotal, string? MessageOnCake, IReadOnlyList<string> Options, IReadOnlyList<string> AddOns,
    IReadOnlyList<string> Attachments);

public sealed record CustomerOrderTimelineEntry(string Status, string Label, DateTime AtUtc, string? Note);

public sealed record CustomerOrderPaymentResponse(Guid Id, decimal Amount, string Currency, string Method,
    string Provider, string Reference, string Status, string? ProofUrl, DateTime InitiatedAtUtc,
    DateTime? ConfirmedAtUtc);

public sealed record PublicOrderTrackingRequest(string OrderNumber, string Contact);
public sealed record PublicOrderTrackingResponse(string OrderNumber, string Status, string StatusLabel,
    DateTime LastUpdatedAtUtc);

public sealed record CustomerCancellationQuoteResponse(Guid OrderId, string OrderNumber, decimal AmountPaid,
    decimal RefundAmount, decimal FeeAmount, string Destination, string Policy);
public sealed record CustomerOrderActionRequest(string Reason);
public sealed record CustomerOrderChangeRequest(string Details);
public sealed record CustomerOrderActionResponse(Guid OrderId, string OrderNumber, string Status,
    string RequestStatus, Guid? RefundRecordId = null, decimal? RefundAmount = null);
public sealed record TenantCancellationSettingsResponse(int CancellationCutoffHours, string RefundPolicy,
    decimal CancellationFeePercentage);
public sealed record TenantCancellationSettingsRequest(int CancellationCutoffHours, string RefundPolicy,
    decimal CancellationFeePercentage);
public sealed record CustomerOrderRequestQueueItem(Guid Id, Guid OrderId, string OrderNumber, Guid CustomerId,
    string? CustomerName, string? CustomerPhone, string Reason, string? ChangeDetails, string Status,
    string? RequestKind, decimal? QuotedRefundAmount, decimal? QuotedFeeAmount, string? RefundDestination,
    string? Policy, DateTime CreatedAtUtc, DateTime? DecidedAtUtc, string? DecisionNote);
public sealed record CustomerOrderRequestDecision(string Decision, string? Note);

public sealed record CustomerOrderOperationResult<T>(T? Value, string? ErrorCode = null, string? ErrorMessage = null)
    where T : class
{
    public bool IsSuccess => Value is not null && ErrorCode is null;
    public static CustomerOrderOperationResult<T> Success(T value) => new(value);
    public static CustomerOrderOperationResult<T> Failure(string code, string message) => new(null, code, message);
}
