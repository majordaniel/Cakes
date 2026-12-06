using CakeShop.Domain.Common;

namespace CakeShop.Domain.Entities;

public sealed class Branch : TenantEntity
{
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string? Address { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public bool IsActive { get; set; } = true;
    public bool AcceptsPickup { get; set; } = true;
    public bool AcceptsDelivery { get; set; } = true;
}

public sealed class BranchOpeningHours : TenantEntity, IBranchScoped
{
    public Guid BranchId { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeOnly? OpensAt { get; set; }
    public TimeOnly? ClosesAt { get; set; }
    public bool IsClosed { get; set; }
}

public sealed class BranchHoliday : TenantEntity, IBranchScoped
{
    public Guid BranchId { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateOnly StartsOn { get; set; }
    public DateOnly EndsOn { get; set; }
    public string? Note { get; set; }
}

public sealed class BranchCapacity : TenantEntity, IBranchScoped
{
    public Guid BranchId { get; set; }
    public DateOnly? CapacityDate { get; set; }
    public DayOfWeek? DefaultDayOfWeek { get; set; }
    public int CapacityUnits { get; set; }
}

public sealed class DeliveryZone : TenantEntity
{
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public decimal Fee { get; set; }
    public decimal? FreeAbove { get; set; }
    public decimal? MinOrder { get; set; }
    public string? AreasJson { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class BranchDeliveryZone : TenantEntity, IBranchScoped
{
    public Guid BranchId { get; set; }
    public Guid DeliveryZoneId { get; set; }
}

public sealed class TimeSlot : TenantEntity, IBranchScoped
{
    public Guid BranchId { get; set; }
    public DayOfWeek? DayOfWeek { get; set; }
    public TimeOnly StartsAt { get; set; }
    public TimeOnly EndsAt { get; set; }
    public int MaxOrders { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class Brand : TenantEntity
{
    public Guid? ParentBrandId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? LogoUrl { get; set; }
    public bool IsActive { get; set; } = true;
}
