using CakeShop.Domain.Enums;

namespace CakeShop.Application.Storefront;

public sealed record ProductionTicketQuery(Guid? BranchId = null, ProductionStatus? Status = null,
    DateOnly? DueDate = null, int Page = 1, int PageSize = 50);
public sealed record ProductionAssignmentRequest(Guid? BakerUserId, Guid? DecoratorUserId);
public sealed record ProductionStatusRequest(ProductionStatus Status, string? Reason);
public sealed record ProductionUrgencyRequest(bool IsUrgent);
public sealed record ProductionOptionDto(string Group, string Value, string Kind, decimal PriceAdjustment);
public sealed record ProductionStatusHistoryDto(Guid Id, ProductionStatus? PreviousStatus, ProductionStatus NewStatus,
    Guid? ChangedByUserId, DateTime ChangedAtUtc, string? Reason);
public sealed record ProductionTicketDto(Guid Id, Guid OrderId, string OrderNumber, Guid OrderItemId, Guid ProductId,
    string ProductName, int Quantity, Guid BranchId, Guid? AssignedBakerUserId, Guid? AssignedDecoratorUserId,
    DateOnly DueDate, TimeOnly DueTime, ProductionStatus Status, ProductionPriority Priority, bool IsUrgent,
    IReadOnlyList<ProductionOptionDto> Options, string? MessageOnCake, string? DesignNotes, string? Allergens,
    IReadOnlyList<string> ReferenceImages, IReadOnlyList<ProductionStatusHistoryDto> History);
public sealed record ProductionTicketPage(IReadOnlyList<ProductionTicketDto> Items, int Page, int PageSize, long TotalCount);
public sealed record DailyBakeSheetLine(Guid ProductId, string ProductName, string? Size, string? Variety,
    int TicketCount, int TotalQuantity, bool HasUrgentTicket);
public sealed record ProductionCapacitySummary(Guid BranchId, DateOnly Date, int CapacityUnits, int BookedUnits, int AvailableUnits);
public sealed record ProductionAssigneeDto(Guid Id, string FullName, string? Email);
