using CakeShop.Domain.Common;
using CakeShop.Domain.Enums;

namespace CakeShop.Domain.Entities;

public sealed class CollectionRecord : TenantEntity, IBranchScoped
{
    public Guid OrderId { get; set; }
    public Guid BranchId { get; set; }
    public CollectionCheckOutcome Outcome { get; set; }
    public string ChecklistJson { get; set; } = "[]";
    public string? Reason { get; set; }
    public Guid CheckedByUserId { get; set; }
    public DateTime CheckedAtUtc { get; set; } = DateTime.UtcNow;
    public Guid? SignedOutByUserId { get; set; }
    public DateTime? SignedOutAtUtc { get; set; }
    public string? PickupCodeHash { get; set; }
    public Guid? PickupReleasedByUserId { get; set; }
    public DateTime? PickupReleasedAtUtc { get; set; }
}

public sealed class CollectionSlipPrintLog : TenantEntity, IBranchScoped
{
    public Guid CollectionRecordId { get; set; }
    public Guid OrderId { get; set; }
    public Guid BranchId { get; set; }
    public Guid PrintedByUserId { get; set; }
    public DateTime PrintedAtUtc { get; set; } = DateTime.UtcNow;
    public string Format { get; set; } = "A5";
}
