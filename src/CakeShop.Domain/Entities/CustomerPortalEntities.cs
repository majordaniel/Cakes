using CakeShop.Domain.Common;

namespace CakeShop.Domain.Entities;

public sealed class CustomerAddress : TenantEntity
{
    public Guid CustomerId { get; set; }
    public string Label { get; set; } = string.Empty;
    public string RecipientName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string AddressLine { get; set; } = string.Empty;
    public string? Locality { get; set; }
    public string City { get; set; } = string.Empty;
    public string? State { get; set; }
    public string? PostalCode { get; set; }
    public string? DeliveryInstructions { get; set; }
    public Guid? DeliveryZoneId { get; set; }
    public bool IsDefault { get; set; }
}

public sealed class CustomerSpecialDate : TenantEntity
{
    public Guid CustomerId { get; set; }
    public string Label { get; set; } = string.Empty;
    public DateOnly Date { get; set; }
    public bool IsAnnual { get; set; } = true;
    public int ReminderDaysBefore { get; set; } = 7;
    public int? LastReminderYear { get; set; }
}

public sealed class CustomerNotificationPreference : TenantEntity
{
    public Guid CustomerId { get; set; }
    public bool EmailEnabled { get; set; } = true;
    public bool SmsEnabled { get; set; }
    public bool WhatsAppEnabled { get; set; }
    public bool InAppEnabled { get; set; } = true;
    public bool MarketingEnabled { get; set; }
}

public sealed class CustomerReview : TenantEntity
{
    public Guid CustomerId { get; set; }
    public Guid OrderId { get; set; }
    public Guid? ProductId { get; set; }
    public int Rating { get; set; }
    public string? Title { get; set; }
    public string Comment { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending";
    public string? StaffResponse { get; set; }
    public Guid? ModeratedByUserId { get; set; }
    public DateTime? ModeratedAtUtc { get; set; }
}

public sealed class CustomerSupportTicket : TenantEntity
{
    public Guid CustomerId { get; set; }
    public Guid? OrderId { get; set; }
    public string TicketNumber { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Status { get; set; } = "Open";
    public string Priority { get; set; } = "Normal";
    public Guid? AssignedToUserId { get; set; }
    public DateTime? SlaDueAtUtc { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
    public string? ResolutionType { get; set; }
    public string? ResolutionNote { get; set; }
    public string? ResolutionIdempotencyKey { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
}

public sealed class CustomerSupportMessage : TenantEntity
{
    public Guid TicketId { get; set; }
    public Guid? CustomerId { get; set; }
    public Guid? StaffUserId { get; set; }
    public bool IsStaffMessage { get; set; }
    public bool IsInternal { get; set; }
    public string Body { get; set; } = string.Empty;
    public string? AttachmentUrl { get; set; }
}

public sealed class CustomerInAppNotification : TenantEntity
{
    public Guid CustomerId { get; set; }
    public string EventKey { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string? LinkUrl { get; set; }
    public DateTime? ReadAtUtc { get; set; }
    public string? DeduplicationKey { get; set; }
}
