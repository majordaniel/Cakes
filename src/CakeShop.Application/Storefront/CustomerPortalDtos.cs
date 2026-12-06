namespace CakeShop.Application.Storefront;

public sealed record CustomerProfileResponse(Guid CustomerId, string Name, string? Email, string? Phone,
    bool EmailVerified, bool PhoneVerified, string? PendingEmail, string? PendingPhone, bool MarketingConsent, bool TwoFactorEnabled,
    string? DevelopmentCode = null);
public sealed record CustomerProfileUpdateRequest(string FullName, bool MarketingConsent);
public sealed record CustomerContactVerificationRequest(string? Value, string? Code);
public sealed record CustomerPasswordChangeRequest(string CurrentPassword, string NewPassword);
public sealed record CustomerTwoFactorRequest(bool Enabled, string? Code = null, string? Password = null);

public sealed record CustomerAddressRequest(string Label, string RecipientName, string Phone, string AddressLine,
    string? Locality, string City, string? State, string? PostalCode, string? DeliveryInstructions,
    Guid? DeliveryZoneId, bool IsDefault);
public sealed record CustomerAddressResponse(Guid Id, string Label, string RecipientName, string Phone, string AddressLine,
    string? Locality, string City, string? State, string? PostalCode, string? DeliveryInstructions, Guid? DeliveryZoneId, bool IsDefault);

public sealed record CustomerSpecialDateRequest(string Label, DateOnly Date, bool IsAnnual, int ReminderDaysBefore);
public sealed record CustomerSpecialDateResponse(Guid Id, string Label, DateOnly Date, bool IsAnnual, int ReminderDaysBefore);
public sealed record CustomerNotificationPreferencesRequest(bool EmailEnabled, bool SmsEnabled, bool WhatsAppEnabled,
    bool InAppEnabled, bool MarketingEnabled);
public sealed record CustomerNotificationPreferencesResponse(bool EmailEnabled, bool SmsEnabled, bool WhatsAppEnabled,
    bool InAppEnabled, bool MarketingEnabled);

public sealed record CustomerReviewRequest(Guid OrderId, Guid ProductId, int Rating, string? Title, string Comment);
public sealed record CustomerReviewResponse(Guid Id, Guid OrderId, Guid? ProductId, int Rating, string? Title, string Comment,
    string Status, string? StaffResponse, DateTime CreatedAtUtc);
public sealed record ReviewModerationRequest(string Decision, string? StaffResponse);
public sealed record StoreProductReviewSummary(decimal AverageRating, int ReviewCount,
    IReadOnlyList<StoreProductReview> Reviews);
public sealed record StoreProductReview(int Rating, string? Title, string Comment, string CustomerName, DateTime CreatedAtUtc);

public sealed record CustomerSupportTicketRequest(Guid? OrderId, string Subject, string Message);
public sealed record CustomerSupportMessageRequest(string Message);
public sealed record CustomerSupportMessageResponse(Guid Id, bool IsStaffMessage, bool IsInternal, string Message, string? AttachmentUrl, DateTime CreatedAtUtc);
public sealed record CustomerSupportTicketResponse(Guid Id, string TicketNumber, Guid? OrderId, string Subject,
    string? CustomerName, string? OrderNumber, string Status, string Priority, DateTime CreatedAtUtc, DateTime? SlaDueAtUtc,
    Guid? AssignedToUserId, DateTime? ResolvedAtUtc, string? ResolutionType, string? ResolutionNote,
    string? IssueType, string? IssueDescription, IReadOnlyList<string> IssuePhotos,
    IReadOnlyList<CustomerSupportMessageResponse> Messages);
public sealed record CustomerIssueReportRequest(string Type, string Description, IReadOnlyList<string>? Photos);
public sealed record IssuePhotoUploadResponse(IReadOnlyList<string> Photos);
public sealed record CustomerSupportTicketUpdateRequest(string? Status, string? Priority, Guid? AssignedToUserId);
public sealed record CustomerSupportInternalNoteRequest(string Message);
public sealed record CustomerSupportResolutionRequest(string Type, string Note, decimal? Amount = null,
    string? Destination = null, Guid? PaymentId = null);

public sealed record CustomerInAppNotificationResponse(Guid Id, string EventKey, string Title, string Body,
    string? LinkUrl, DateTime CreatedAtUtc, DateTime? ReadAtUtc);

public sealed record CustomerLeaveResponse(string Status, string DataPolicy);
public sealed record CustomerPortalResult<T>(T? Value, string? ErrorCode = null, string? ErrorMessage = null) where T : class
{
    public bool IsSuccess => Value is not null && ErrorCode is null;
    public static CustomerPortalResult<T> Success(T value) => new(value);
    public static CustomerPortalResult<T> Failure(string code, string message) => new(null, code, message);
}

public sealed record CustomerPrivacyOrderOption(string GroupName, string ValueName, string Kind, decimal PriceAdjustment);
public sealed record CustomerPrivacyOrderAddOn(string Name, decimal UnitPrice);
public sealed record CustomerPrivacyOrderItem(Guid Id, string ProductName, int Quantity, decimal UnitPrice, decimal LineTotal,
    string? MessageOnCake, string? DesignNotes, IReadOnlyList<CustomerPrivacyOrderOption> Options,
    IReadOnlyList<CustomerPrivacyOrderAddOn> AddOns);
public sealed record CustomerPrivacyOrderStatus(string? PreviousStatus, string Status, DateTime AtUtc);
public sealed record CustomerPrivacyOrderNote(bool CustomerVisible, string Body, DateTime CreatedAtUtc);
public sealed record CustomerPrivacyAttachment(Guid? OrderItemId, string Url, string Kind, string? FileName);
public sealed record CustomerPrivacyDelivery(string Status, DateTime ScheduledAtUtc, DateTime? EtaAtUtc, DateTime? DeliveredAtUtc, string? FailureReason);
public sealed record CustomerPrivacyOrder(Guid Id, string OrderNumber, string Status, string PaymentStatus,
    decimal GrandTotal, decimal AmountPaid, decimal BalanceDue, DateTime CreatedAtUtc,
    Guid BranchId, string FulfilmentType, DateOnly RequestedDate, string? DeliveryAddress,
    IReadOnlyList<CustomerPrivacyOrderItem> Items, IReadOnlyList<CustomerTransactionResponse> Transactions,
    IReadOnlyList<CustomerPrivacyOrderStatus> StatusHistory, IReadOnlyList<CustomerPrivacyOrderNote> Notes,
    IReadOnlyList<CustomerPrivacyAttachment> Attachments, CustomerPrivacyDelivery? Delivery);
public sealed record CustomerDataExportResponse(Guid TenantId, DateTime ExportedAtUtc, CustomerProfileResponse Profile,
    IReadOnlyList<CustomerAddressResponse> Addresses, IReadOnlyList<CustomerSpecialDateResponse> SpecialDates,
    CustomerNotificationPreferencesResponse Preferences, IReadOnlyList<CustomerPrivacyOrder> Orders,
    IReadOnlyList<CustomerReviewResponse> Reviews, IReadOnlyList<CustomerSupportTicketResponse> SupportTickets,
    IReadOnlyList<CustomerInAppNotificationResponse> Notifications, IReadOnlyList<WalletTransactionResponse> WalletTransactions);

public sealed record AdminReviewResponse(Guid Id, Guid CustomerId, Guid OrderId, string OrderNumber,
    Guid? ProductId, string ProductName, string CustomerName, int Rating, string? Title, string Comment,
    string Status, string? StaffResponse, DateTime CreatedAtUtc);
public sealed record CustomerSupportQueueItem(Guid Id, string TicketNumber, Guid CustomerId, Guid? OrderId,
    string Subject, string Status, string Priority, Guid? AssignedToUserId, string? AssignedToName, string? CustomerName,
    DateTime CreatedAtUtc, DateTime? SlaDueAtUtc, bool IsSlaBreached, string? IssueType, string? IssueDescription,
    string? ResolutionType, string? ResolutionNote);
public sealed record CustomerSupportAssignee(Guid Id, string Name, string Email);
