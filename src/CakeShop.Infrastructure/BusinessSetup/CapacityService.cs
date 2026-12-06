using CakeShop.Application.BusinessSetup;
using CakeShop.Application.Common;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.BusinessSetup;

public sealed class CapacityService(AppDbContext db, BranchScope scope)
{
    public async Task<PagedResult<BranchCapacityResponse>?> GetCapacitiesAsync(Guid branchId, PageQuery page, CancellationToken ct)
    {
        if (!await scope.CanAccessAsync(branchId, ct)) return null;
        var query = db.BranchCapacities.AsNoTracking().Where(item => item.BranchId == branchId)
            .OrderBy(item => item.CapacityDate).ThenBy(item => item.DefaultDayOfWeek);
        var total = await query.LongCountAsync(ct);
        var items = await query.Skip((page.SafePage - 1) * page.SafePageSize).Take(page.SafePageSize)
            .Select(item => new BranchCapacityResponse(item.Id, item.BranchId, item.CapacityDate, item.DefaultDayOfWeek, item.CapacityUnits)).ToListAsync(ct);
        return new(items, page.SafePage, page.SafePageSize, total);
    }

    public async Task<BranchCapacityResponse?> SaveCapacityAsync(Guid branchId, Guid? id, BranchCapacityRequest request, CancellationToken ct)
    {
        if (!await scope.CanManageBranchAsync(branchId, ct)) return null;
        var duplicate = await db.BranchCapacities.AnyAsync(item => item.BranchId == branchId && item.Id != id &&
            (request.CapacityDate.HasValue ? item.CapacityDate == request.CapacityDate : item.DefaultDayOfWeek == request.DefaultDayOfWeek), ct);
        if (duplicate) return null;
        var item = id is Guid key ? await db.BranchCapacities.SingleOrDefaultAsync(x => x.Id == key && x.BranchId == branchId, ct) : null;
        if (id.HasValue && item is null) return null;
        if (item is null) { item = new BranchCapacity { BranchId = branchId }; db.BranchCapacities.Add(item); }
        item.CapacityDate = request.CapacityDate; item.DefaultDayOfWeek = request.DefaultDayOfWeek; item.CapacityUnits = request.CapacityUnits;
        Audit("branch.capacity.saved", item.Id); await db.SaveChangesAsync(ct);
        return new(item.Id, item.BranchId, item.CapacityDate, item.DefaultDayOfWeek, item.CapacityUnits);
    }

    public async Task<bool> DeleteCapacityAsync(Guid branchId, Guid id, CancellationToken ct)
    {
        if (!await scope.CanManageBranchAsync(branchId, ct)) return false;
        var item = await db.BranchCapacities.SingleOrDefaultAsync(x => x.Id == id && x.BranchId == branchId, ct);
        if (item is null) return false;
        db.BranchCapacities.Remove(item); Audit("branch.capacity.deleted", id); await db.SaveChangesAsync(ct); return true;
    }

    public async Task<PagedResult<TimeSlotResponse>?> GetTimeSlotsAsync(Guid branchId, PageQuery page, CancellationToken ct)
    {
        if (!await scope.CanAccessAsync(branchId, ct)) return null;
        var query = db.TimeSlots.AsNoTracking().Where(item => item.BranchId == branchId).OrderBy(item => item.DayOfWeek).ThenBy(item => item.StartsAt);
        var total = await query.LongCountAsync(ct);
        var items = await query.Skip((page.SafePage - 1) * page.SafePageSize).Take(page.SafePageSize)
            .Select(item => new TimeSlotResponse(item.Id, item.BranchId, item.DayOfWeek, item.StartsAt, item.EndsAt, item.MaxOrders, item.IsActive)).ToListAsync(ct);
        return new(items, page.SafePage, page.SafePageSize, total);
    }

    public async Task<TimeSlotResponse?> SaveTimeSlotAsync(Guid branchId, Guid? id, TimeSlotRequest request, CancellationToken ct)
    {
        if (!await scope.CanManageBranchAsync(branchId, ct)) return null;
        var overlap = await db.TimeSlots.AnyAsync(item => item.BranchId == branchId && item.Id != id && item.IsActive && request.IsActive &&
            (item.DayOfWeek == null || request.DayOfWeek == null || item.DayOfWeek == request.DayOfWeek) &&
            item.StartsAt < request.EndsAt && request.StartsAt < item.EndsAt, ct);
        if (overlap) return null;
        var item = id is Guid key ? await db.TimeSlots.SingleOrDefaultAsync(x => x.Id == key && x.BranchId == branchId, ct) : null;
        if (id.HasValue && item is null) return null;
        if (item is null) { item = new TimeSlot { BranchId = branchId }; db.TimeSlots.Add(item); }
        item.DayOfWeek = request.DayOfWeek; item.StartsAt = request.StartsAt; item.EndsAt = request.EndsAt; item.MaxOrders = request.MaxOrders; item.IsActive = request.IsActive;
        Audit("branch.time-slot.saved", item.Id); await db.SaveChangesAsync(ct);
        return new(item.Id, item.BranchId, item.DayOfWeek, item.StartsAt, item.EndsAt, item.MaxOrders, item.IsActive);
    }

    public async Task<bool> DeleteTimeSlotAsync(Guid branchId, Guid id, CancellationToken ct)
    {
        if (!await scope.CanManageBranchAsync(branchId, ct)) return false;
        var item = await db.TimeSlots.SingleOrDefaultAsync(x => x.Id == id && x.BranchId == branchId, ct);
        if (item is null) return false;
        db.TimeSlots.Remove(item); Audit("branch.time-slot.deleted", id); await db.SaveChangesAsync(ct); return true;
    }

    private void Audit(string action, Guid id) => db.AuditLogs.Add(new AuditLog { TenantId = db.CurrentTenantId, Action = action, Entity = "BranchCapacity", EntityId = id, At = DateTime.UtcNow });
}
