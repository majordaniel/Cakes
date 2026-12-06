namespace CakeShop.Application.Storefront;

public sealed record StoreAvailabilityQuery(Guid BranchId, string ProductIds, DateOnly? Date = null, string? OptionValueIds = null);
public sealed record AvailableDay(DateOnly Date, IReadOnlyList<AvailableTimeSlot> TimeSlots);
public sealed record AvailableTimeSlot(Guid Id, TimeOnly StartsAt, TimeOnly EndsAt, int RemainingOrders, int RemainingProductionUnits);
public sealed record StoreAvailabilityResponse(Guid BranchId, DateOnly FromDate, DateOnly ThroughDate, IReadOnlyList<AvailableDay> Dates);
public sealed record CapacityReservationRequest(Guid BranchId, DateOnly RequestedDate, Guid TimeSlotId, string ProductIds,
    string? OptionValueIds = null, int OrderCount = 1);
public sealed record CapacityReservationResponse(Guid Id, DateTime ExpiresAtUtc, int ProductionUnits);
