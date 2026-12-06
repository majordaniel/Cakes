using CakeShop.Domain.Common;

namespace CakeShop.Domain.Entities;

public enum CapacityReservationStatus { Active, Released, Confirmed }

public sealed class CapacityReservation : TenantEntity, IBranchScoped
{
    public Guid BranchId { get; set; }
    public DateOnly RequestedDate { get; set; }
    public Guid TimeSlotId { get; set; }
    public int ProductionUnits { get; set; }
    public int OrderCount { get; set; } = 1;
    public DateTime ExpiresAtUtc { get; set; }
    public CapacityReservationStatus Status { get; set; } = CapacityReservationStatus.Active;
    public Guid? OrderId { get; set; }
    public DateTime? ConfirmedAtUtc { get; set; }
}
