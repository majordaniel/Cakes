using CakeShop.Domain.Common;
using CakeShop.Domain.Enums;

namespace CakeShop.Domain.Entities;

public sealed class Delivery : TenantEntity, IBranchScoped
{
    public Guid OrderId { get; set; }
    public Guid BranchId { get; set; }
    public Guid? ZoneId { get; set; }
    public Guid RiderUserId { get; set; }
    public DeliveryStatus Status { get; set; } = DeliveryStatus.Assigned;
    public DateTime ScheduledAtUtc { get; set; }
    public DateTime EtaAtUtc { get; set; }
    public string DeliveryOtpHash { get; set; } = string.Empty;
    public DeliveryProofType? ProofType { get; set; }
    public string? ProofUrl { get; set; }
    public DateTime? DeliveredAtUtc { get; set; }
    public string? FailureReason { get; set; }
    public DateTime? FailedAtUtc { get; set; }
    public string? RescheduleReason { get; set; }
    public DateTime? RescheduledAtUtc { get; set; }
}

public sealed class DeliveryStatusHistory : TenantEntity
{
    public Guid DeliveryId { get; set; }
    public DeliveryStatus? PreviousStatus { get; set; }
    public DeliveryStatus NewStatus { get; set; }
    public Guid? ChangedByUserId { get; set; }
    public DateTime ChangedAtUtc { get; set; } = DateTime.UtcNow;
    public string? Reason { get; set; }
}
