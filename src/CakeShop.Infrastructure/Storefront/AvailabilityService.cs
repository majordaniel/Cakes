using CakeShop.Application.Storefront;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Collections.Concurrent;
using Microsoft.Extensions.Configuration;

namespace CakeShop.Infrastructure.Storefront;

public sealed class AvailabilityService(AppDbContext db, IConfiguration configuration)
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> ReservationLocks = new();
    public async Task<StoreAvailabilityResponse?> GetAvailabilityAsync(StoreAvailabilityQuery query, CancellationToken ct)
    {
        var productIds = ParseIds(query.ProductIds);
        var optionIds = ParseIds(query.OptionValueIds);
        if (productIds.Length == 0) return null;
        var products = await db.Products.AsNoTracking().Where(x => productIds.Contains(x.Id) && x.IsActive).ToListAsync(ct);
        if (products.Count != productIds.Length) return null;
        var branch = await db.Branches.AsNoTracking().SingleOrDefaultAsync(x => x.Id == query.BranchId && x.IsActive, ct);
        if (branch is null) return null;
        var branchProducts = await db.BranchProducts.AsNoTracking().Where(x => x.BranchId == branch.Id && productIds.Contains(x.ProductId)).ToListAsync(ct);
        if (branchProducts.Count != productIds.Length || branchProducts.Any(x => !x.IsAvailable)) return null;
        var selectedOptions = await db.OptionValues.AsNoTracking().Where(x => optionIds.Contains(x.Id) && x.IsActive)
            .Join(db.OptionGroups.AsNoTracking().Where(x => productIds.Contains(x.ProductId) && x.IsActive), v => v.OptionGroupId, g => g.Id,
                (v, g) => new { v, g.ProductId }).ToListAsync(ct);
        if (selectedOptions.Count != optionIds.Length) return null;
        var selectedGroups = selectedOptions.Select(x => x.v.OptionGroupId).ToHashSet();
        var requiredGroups = await db.OptionGroups.AsNoTracking().Where(x => productIds.Contains(x.ProductId) && x.IsActive && x.IsRequired)
            .Select(x => new { x.Id, x.SelectionType }).ToListAsync(ct);
        if (requiredGroups.Any(x => !selectedGroups.Contains(x.Id)) ||
            requiredGroups.Any(x => x.SelectionType == OptionSelectionType.SingleSelect && selectedOptions.Count(y => y.v.OptionGroupId == x.Id) > 1)) return null;
        var restrictions = await db.OptionValueBranches.AsNoTracking().Where(x => optionIds.Contains(x.OptionValueId))
            .Select(x => new { x.OptionValueId, x.BranchId }).ToListAsync(ct);
        if (optionIds.Any(id => restrictions.Any(x => x.OptionValueId == id) && !restrictions.Any(x => x.OptionValueId == id && x.BranchId == query.BranchId)))
            return null;
        var unitsByProduct = products.ToDictionary(p => p.Id, p => p.ProductionUnits);
        foreach (var option in selectedOptions)
            unitsByProduct[option.ProductId] = unitsByProduct[option.ProductId] + option.v.ProductionUnitsDelta;
        if (unitsByProduct.Values.Any(x => x < 1)) return null;
        var requiredUnits = unitsByProduct.Values.Sum();
        var leadHours = products.Max(x => x.LeadTimeHours);
        var tenant = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(x => x.Id == db.CurrentTenantId, ct);
        if (tenant is null) return null;
        var timezone = TimeZoneInfo.FindSystemTimeZoneById(tenant.TimeZone);
        var nowLocal = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, timezone);
        var earliestFulfilment = nowLocal.AddHours(leadHours);
        var configuredCutoff = await db.TenantSettings.AsNoTracking().Where(x => x.Key == "OrderCutoffTime").Select(x => x.Value).FirstOrDefaultAsync(ct);
        var cutoff = TimeOnly.TryParse(configuredCutoff, out var parsedCutoff) ? parsedCutoff : new TimeOnly(14, 0);
        var first = query.Date ?? DateOnly.FromDateTime(nowLocal);
        if (first < DateOnly.FromDateTime(nowLocal)) first = DateOnly.FromDateTime(nowLocal);
        var hours = await db.BranchOpeningHours.AsNoTracking().Where(x => x.BranchId == branch.Id).ToListAsync(ct);
        var holidays = await db.BranchHolidays.AsNoTracking().Where(x => x.BranchId == branch.Id).ToListAsync(ct);
        var capacities = await db.BranchCapacities.AsNoTracking().Where(x => x.BranchId == branch.Id).ToListAsync(ct);
        var slots = await db.TimeSlots.AsNoTracking().Where(x => x.BranchId == branch.Id && x.IsActive).OrderBy(x => x.StartsAt).ToListAsync(ct);
        var existing = await db.CapacityReservations.AsNoTracking().Where(x => x.BranchId == branch.Id && x.Status != CapacityReservationStatus.Released)
            .Where(x => x.Status == CapacityReservationStatus.Confirmed || x.ExpiresAtUtc > DateTime.UtcNow).ToListAsync(ct);
        var days = new List<AvailableDay>();
        for (var date = first; date < first.AddDays(30); date = date.AddDays(1))
        {
            if (date == DateOnly.FromDateTime(nowLocal) && nowLocal.TimeOfDay >= cutoff.ToTimeSpan()) continue;
            if (date < DateOnly.FromDateTime(earliestFulfilment)) continue;
            if (holidays.Any(h => h.StartsOn <= date && h.EndsOn >= date)) continue;
            var open = hours.SingleOrDefault(x => x.DayOfWeek == date.DayOfWeek);
            if (open is null || open.IsClosed || !open.OpensAt.HasValue || !open.ClosesAt.HasValue) continue;
            var daily = capacities.SingleOrDefault(x => x.CapacityDate == date)?.CapacityUnits ??
                capacities.SingleOrDefault(x => !x.CapacityDate.HasValue && x.DefaultDayOfWeek == date.DayOfWeek)?.CapacityUnits ?? 0;
            if (daily < requiredUnits) continue;
            var forDay = new List<AvailableTimeSlot>();
            foreach (var slot in slots.Where(s => (s.DayOfWeek is null || s.DayOfWeek == date.DayOfWeek) && s.StartsAt >= open.OpensAt && s.EndsAt <= open.ClosesAt))
            {
                if (date.ToDateTime(slot.StartsAt) < earliestFulfilment) continue;
                var usage = existing.Where(r => r.RequestedDate == date && r.TimeSlotId == slot.Id).ToArray();
                var usedUnits = usage.Sum(x => x.ProductionUnits);
                var usedOrders = usage.Sum(x => x.OrderCount);
                var dayUnits = existing.Where(r => r.RequestedDate == date).Sum(x => x.ProductionUnits);
                var remainingUnits = Math.Min(daily - dayUnits, daily - usedUnits);
                var remainingOrders = slot.MaxOrders - usedOrders;
                if (remainingUnits >= requiredUnits && remainingOrders > 0)
                    forDay.Add(new(slot.Id, slot.StartsAt, slot.EndsAt, remainingOrders, remainingUnits));
            }
            if (forDay.Count > 0) days.Add(new(date, forDay));
        }
        return new(branch.Id, first, first.AddDays(29), days);
    }

    public async Task<CapacityReservationResponse?> ReserveAsync(CapacityReservationRequest request, CancellationToken ct)
    {
        if (request.OrderCount < 1) return null;
        var availability = await GetAvailabilityAsync(new(request.BranchId, request.ProductIds, request.RequestedDate, request.OptionValueIds), ct);
        if (availability?.Dates.SingleOrDefault(x => x.Date == request.RequestedDate)?.TimeSlots.All(x => x.Id != request.TimeSlotId) != false) return null;
        var ids = ParseIds(request.ProductIds); var optionIds = ParseIds(request.OptionValueIds);
        var products = await db.Products.Where(x => ids.Contains(x.Id)).ToListAsync(ct);
        if (ids.Length == 0 || products.Count != ids.Length) return null;
        var values = await db.OptionValues.Where(x => optionIds.Contains(x.Id)).ToListAsync(ct);
        if (values.Count != optionIds.Length) return null;
        var units = products.Sum(x => x.ProductionUnits) + values.Sum(x => x.ProductionUnitsDelta);
        if (units < 1) return null;
        return await CreateReservationAsync(request.BranchId, request.RequestedDate, request.TimeSlotId, units, request.OrderCount, null, null, ct);
    }

    public async Task<CapacityReservationResponse?> ReserveForOrderAsync(CapacityReservationRequest request, Guid orderId,
        int productionUnits, CancellationToken ct)
    {
        if (request.OrderCount < 1 || productionUnits < 1 || orderId == Guid.Empty) return null;
        var availability = await GetAvailabilityAsync(new(request.BranchId, request.ProductIds, request.RequestedDate, request.OptionValueIds), ct);
        if (availability?.Dates.SingleOrDefault(x => x.Date == request.RequestedDate)?.TimeSlots.All(x => x.Id != request.TimeSlotId) != false) return null;
        return await CreateReservationAsync(request.BranchId, request.RequestedDate, request.TimeSlotId, productionUnits,
            request.OrderCount, orderId, null, ct);
    }

    private async Task<CapacityReservationResponse?> CreateReservationAsync(Guid branchId, DateOnly date, Guid timeSlotId,
        int units, int orderCount, Guid? orderId, DateTime? expiresAtUtc, CancellationToken ct)
    {
        var timeout = Math.Clamp(configuration.GetValue<int?>("Availability:ReservationMinutes") ?? 15, 1, 120);
        var key = $"{db.CurrentTenantId}:{branchId}:{date}:{timeSlotId}";
        var gate = ReservationLocks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            await using var transaction = db.Database.IsRelational() && db.Database.CurrentTransaction is null
                ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
            var slot = await db.TimeSlots.SingleOrDefaultAsync(x => x.Id == timeSlotId && x.BranchId == branchId && x.IsActive &&
                (x.DayOfWeek == null || x.DayOfWeek == date.DayOfWeek), ct);
            var opening = await db.BranchOpeningHours.SingleOrDefaultAsync(x => x.BranchId == branchId && x.DayOfWeek == date.DayOfWeek, ct);
            var holiday = await db.BranchHolidays.AnyAsync(x => x.BranchId == branchId && x.StartsOn <= date && x.EndsOn >= date, ct);
            var capacity = await db.BranchCapacities.Where(x => x.BranchId == branchId &&
                (x.CapacityDate == date || (!x.CapacityDate.HasValue && x.DefaultDayOfWeek == date.DayOfWeek)))
                .OrderByDescending(x => x.CapacityDate.HasValue).Select(x => (int?)x.CapacityUnits).FirstOrDefaultAsync(ct) ?? 0;
            if (slot is null || opening is null || opening.IsClosed || holiday || !opening.OpensAt.HasValue || !opening.ClosesAt.HasValue ||
                slot.StartsAt < opening.OpensAt || slot.EndsAt > opening.ClosesAt || capacity < units) return null;
            var current = await db.CapacityReservations.Where(x => x.BranchId == branchId && x.RequestedDate == date &&
                (x.Status == CapacityReservationStatus.Confirmed || (x.Status == CapacityReservationStatus.Active && x.ExpiresAtUtc > DateTime.UtcNow))).ToListAsync(ct);
            if (current.Sum(x => x.ProductionUnits) + units > capacity ||
                current.Where(x => x.TimeSlotId == timeSlotId).Sum(x => x.OrderCount) + orderCount > slot.MaxOrders) return null;
            var reservation = new CapacityReservation { BranchId = branchId, RequestedDate = date, TimeSlotId = timeSlotId,
                ProductionUnits = units, OrderCount = orderCount, OrderId = orderId, ExpiresAtUtc = expiresAtUtc ?? DateTime.UtcNow.AddMinutes(timeout) };
            db.CapacityReservations.Add(reservation);
            await db.SaveChangesAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
            return new(reservation.Id, reservation.ExpiresAtUtc, units);
        }
        finally { gate.Release(); }
    }

    public async Task<bool> ReleaseAsync(Guid id, CancellationToken ct)
    {
        var item = await db.CapacityReservations.SingleOrDefaultAsync(x => x.Id == id && x.Status == CapacityReservationStatus.Active, ct);
        if (item is null) return false;
        item.Status = CapacityReservationStatus.Released; await db.SaveChangesAsync(ct); return true;
    }

    public async Task<bool> ConfirmAsync(Guid id, Guid orderId, CancellationToken ct)
    {
        var item = await db.CapacityReservations.SingleOrDefaultAsync(x => x.Id == id && x.Status == CapacityReservationStatus.Active && x.ExpiresAtUtc > DateTime.UtcNow, ct);
        if (item is null) return false;
        item.Status = CapacityReservationStatus.Confirmed; item.OrderId = orderId; item.ConfirmedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct); return true;
    }

    public async Task<int> ReleaseExpiredAsync(Guid tenantId, CancellationToken ct)
    {
        var expired = await db.CapacityReservations.Where(x => x.TenantId == tenantId && x.Status == CapacityReservationStatus.Active && x.ExpiresAtUtc <= DateTime.UtcNow).ToListAsync(ct);
        foreach (var item in expired) item.Status = CapacityReservationStatus.Released;
        await db.SaveChangesAsync(ct); return expired.Count;
    }

    private static Guid[] ParseIds(string? values) => string.IsNullOrWhiteSpace(values) ? [] : values.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(v => Guid.TryParse(v, out var id) ? (Guid?)id : null).Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToArray();
}
