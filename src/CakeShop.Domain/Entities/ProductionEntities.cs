using CakeShop.Domain.Common;
using CakeShop.Domain.Enums;

namespace CakeShop.Domain.Entities;

public sealed class ProductionTicket : TenantEntity, IBranchScoped
{
    public Guid OrderId { get; set; }
    public Guid OrderItemId { get; set; }
    public Guid ProductId { get; set; }
    public Guid BranchId { get; set; }
    public Guid? AssignedBakerUserId { get; set; }
    public Guid? AssignedDecoratorUserId { get; set; }
    public string OrderNumberSnapshot { get; set; } = string.Empty;
    public string ProductNameSnapshot { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public DateOnly DueDate { get; set; }
    public TimeOnly DueTime { get; set; }
    public ProductionStatus Status { get; set; } = ProductionStatus.Queued;
    public ProductionPriority Priority { get; set; } = ProductionPriority.Normal;
    public bool IsUrgent { get; set; }
    public string OptionsJson { get; set; } = "[]";
    public string? MessageOnCake { get; set; }
    public string? DesignNotes { get; set; }
    public string? Allergens { get; set; }
    public string ReferenceImagesJson { get; set; } = "[]";
}

public sealed class ProductionStatusHistory : TenantEntity
{
    public Guid ProductionTicketId { get; set; }
    public ProductionStatus? PreviousStatus { get; set; }
    public ProductionStatus NewStatus { get; set; }
    public Guid? ChangedByUserId { get; set; }
    public string? Reason { get; set; }
    public DateTime ChangedAtUtc { get; set; } = DateTime.UtcNow;
}
