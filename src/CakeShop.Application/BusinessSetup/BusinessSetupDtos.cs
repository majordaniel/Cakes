namespace CakeShop.Application.BusinessSetup;

public sealed record PageQuery(int Page = 1, int PageSize = 20)
{
    public int SafePage => Math.Max(1, Page);
    public int SafePageSize => Math.Clamp(PageSize, 1, 100);
}

public sealed record BranchRequest(string Name, string Code, string? Address, decimal? Latitude, decimal? Longitude,
    string? Phone, string? Email, bool IsActive, bool AcceptsPickup, bool AcceptsDelivery);
public sealed record BranchResponse(Guid Id, string Name, string Code, string? Address, decimal? Latitude,
    decimal? Longitude, string? Phone, string? Email, bool IsActive, bool AcceptsPickup, bool AcceptsDelivery);

public sealed record OpeningHoursRequest(DayOfWeek DayOfWeek, TimeOnly? OpensAt, TimeOnly? ClosesAt, bool IsClosed);
public sealed record OpeningHoursResponse(Guid Id, Guid BranchId, DayOfWeek DayOfWeek, TimeOnly? OpensAt, TimeOnly? ClosesAt, bool IsClosed);
public sealed record BranchHolidayRequest(string Name, DateOnly StartsOn, DateOnly EndsOn, string? Note);
public sealed record BranchHolidayResponse(Guid Id, Guid BranchId, string Name, DateOnly StartsOn, DateOnly EndsOn, string? Note);
public sealed record BranchCapacityRequest(DateOnly? CapacityDate, DayOfWeek? DefaultDayOfWeek, int CapacityUnits);
public sealed record BranchCapacityResponse(Guid Id, Guid BranchId, DateOnly? CapacityDate, DayOfWeek? DefaultDayOfWeek, int CapacityUnits);
public sealed record TimeSlotRequest(DayOfWeek? DayOfWeek, TimeOnly StartsAt, TimeOnly EndsAt, int MaxOrders, bool IsActive);
public sealed record TimeSlotResponse(Guid Id, Guid BranchId, DayOfWeek? DayOfWeek, TimeOnly StartsAt, TimeOnly EndsAt, int MaxOrders, bool IsActive);

public sealed record DeliveryZoneRequest(string Name, string Code, decimal Fee, decimal? FreeAbove, decimal? MinOrder, string? AreasJson, bool IsActive);
public sealed record DeliveryZoneResponse(Guid Id, string Name, string Code, decimal Fee, decimal? FreeAbove, decimal? MinOrder, string? AreasJson, bool IsActive);
public sealed record BranchDeliveryZoneRequest(Guid DeliveryZoneId);

public sealed record BrandRequest(Guid? ParentBrandId, string Name, string Slug, string? Description, string? LogoUrl, bool IsActive);
public sealed record BrandResponse(Guid Id, Guid? ParentBrandId, string Name, string Slug, string? Description, string? LogoUrl, bool IsActive);
