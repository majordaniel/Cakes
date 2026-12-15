using CakeShop.Application.BusinessSetup;
using CakeShop.Application.Common;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using CakeShop.Infrastructure.Plans;

namespace CakeShop.Infrastructure.BusinessSetup;

public sealed class BranchService(AppDbContext db, BranchScope scope, PlanLimitService? planLimits = null)
{
    public async Task<PagedResult<BranchResponse>> GetBranchesAsync(PageQuery page, CancellationToken ct)
    {
        var query = scope.Apply(db.Branches.AsNoTracking()).OrderBy(branch => branch.Name);
        var total = await query.LongCountAsync(ct);
        var items = await query.Skip((page.SafePage - 1) * page.SafePageSize).Take(page.SafePageSize)
            .Select(branch => ToResponse(branch)).ToListAsync(ct);
        return new(items, page.SafePage, page.SafePageSize, total);
    }

    public async Task<BranchResponse?> GetBranchAsync(Guid id, CancellationToken ct)
    {
        var branch = await scope.Apply(db.Branches.AsNoTracking()).SingleOrDefaultAsync(item => item.Id == id, ct);
        return branch is null ? null : ToResponse(branch);
    }

    public async Task<Result<BranchResponse>> CreateBranchAsync(BranchRequest request, CancellationToken ct)
    {
        if (db.CurrentTenantId is Guid tenantId && planLimits is not null)
        {
            var limit = await planLimits.CheckAsync(tenantId, "branches", ct);
            if (!limit.Allowed) return Result<BranchResponse>.Failure(limit.Code, limit.Message);
        }
        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.Branches.AnyAsync(branch => branch.Code == code, ct))
            return Result<BranchResponse>.Failure("BRANCH_CODE_EXISTS", "A branch with this code already exists.");
        var branch = new Branch();
        Apply(branch, request, code);
        db.Branches.Add(branch);
        AddAudit("branch.created", branch.Id);
        await db.SaveChangesAsync(ct);
        return Result<BranchResponse>.Success(ToResponse(branch));
    }

    public async Task<Result<BranchResponse>> UpdateBranchAsync(Guid id, BranchRequest request, CancellationToken ct)
    {
        var branch = await db.Branches.SingleOrDefaultAsync(item => item.Id == id, ct);
        if (branch is null || !await scope.CanAccessAsync(id, ct)) return Result<BranchResponse>.Failure("NOT_FOUND", "Branch not found.");
        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.Branches.AnyAsync(item => item.Id != id && item.Code == code, ct))
            return Result<BranchResponse>.Failure("BRANCH_CODE_EXISTS", "A branch with this code already exists.");
        if (branch.IsActive && !request.IsActive && await HasOpenOrdersAsync(id, ct))
            return Result<BranchResponse>.Failure("BRANCH_HAS_OPEN_ORDERS", "A branch with open orders cannot be deactivated.");
        Apply(branch, request, code);
        AddAudit("branch.updated", branch.Id);
        await db.SaveChangesAsync(ct);
        return Result<BranchResponse>.Success(ToResponse(branch));
    }

    public async Task<Result<BranchResponse>> SetActiveAsync(Guid id, bool isActive, CancellationToken ct)
    {
        var branch = await db.Branches.SingleOrDefaultAsync(item => item.Id == id, ct);
        if (branch is null || !await scope.CanAccessAsync(id, ct)) return Result<BranchResponse>.Failure("NOT_FOUND", "Branch not found.");
        if (branch.IsActive && !isActive && await HasOpenOrdersAsync(id, ct))
            return Result<BranchResponse>.Failure("BRANCH_HAS_OPEN_ORDERS", "A branch with open orders cannot be deactivated.");
        branch.IsActive = isActive;
        AddAudit(isActive ? "branch.activated" : "branch.deactivated", branch.Id);
        await db.SaveChangesAsync(ct);
        return Result<BranchResponse>.Success(ToResponse(branch));
    }

    public async Task<bool> DeleteBranchAsync(Guid id, CancellationToken ct)
    {
        var branch = await db.Branches.SingleOrDefaultAsync(item => item.Id == id, ct);
        if (branch is null || !await scope.CanAccessAsync(id, ct)) return false;
        if (branch.IsActive && await HasOpenOrdersAsync(id, ct)) return false;
        db.Branches.Remove(branch);
        AddAudit("branch.deleted", branch.Id);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<PagedResult<OpeningHoursResponse>?> GetOpeningHoursAsync(Guid branchId, PageQuery page, CancellationToken ct)
    {
        if (!await scope.CanAccessAsync(branchId, ct)) return null;
        var query = db.BranchOpeningHours.AsNoTracking().Where(item => item.BranchId == branchId).OrderBy(item => item.DayOfWeek);
        var total = await query.LongCountAsync(ct);
        var items = await query.Skip((page.SafePage - 1) * page.SafePageSize).Take(page.SafePageSize)
            .Select(item => new OpeningHoursResponse(item.Id, item.BranchId, item.DayOfWeek, item.OpensAt, item.ClosesAt, item.IsClosed)).ToListAsync(ct);
        return new(items, page.SafePage, page.SafePageSize, total);
    }

    public async Task<OpeningHoursResponse?> SaveOpeningHoursAsync(Guid branchId, OpeningHoursRequest request, CancellationToken ct)
    {
        if (!await scope.CanManageBranchAsync(branchId, ct)) return null;
        var item = await db.BranchOpeningHours.SingleOrDefaultAsync(x => x.BranchId == branchId && x.DayOfWeek == request.DayOfWeek, ct);
        if (item is null) { item = new BranchOpeningHours { BranchId = branchId, DayOfWeek = request.DayOfWeek }; db.BranchOpeningHours.Add(item); }
        item.IsClosed = request.IsClosed; item.OpensAt = request.IsClosed ? null : request.OpensAt; item.ClosesAt = request.IsClosed ? null : request.ClosesAt;
        AddAudit("branch.opening-hours.updated", item.Id);
        await db.SaveChangesAsync(ct);
        return new(item.Id, item.BranchId, item.DayOfWeek, item.OpensAt, item.ClosesAt, item.IsClosed);
    }

    public async Task<PagedResult<BranchHolidayResponse>?> GetHolidaysAsync(Guid branchId, PageQuery page, CancellationToken ct)
    {
        if (!await scope.CanAccessAsync(branchId, ct)) return null;
        var query = db.BranchHolidays.AsNoTracking().Where(item => item.BranchId == branchId).OrderBy(item => item.StartsOn);
        var total = await query.LongCountAsync(ct);
        var items = await query.Skip((page.SafePage - 1) * page.SafePageSize).Take(page.SafePageSize)
            .Select(item => new BranchHolidayResponse(item.Id, item.BranchId, item.Name, item.StartsOn, item.EndsOn, item.Note)).ToListAsync(ct);
        return new(items, page.SafePage, page.SafePageSize, total);
    }

    public async Task<BranchHolidayResponse?> CreateHolidayAsync(Guid branchId, BranchHolidayRequest request, CancellationToken ct)
    {
        if (!await scope.CanManageBranchAsync(branchId, ct)) return null;
        var item = new BranchHoliday { BranchId = branchId, Name = request.Name.Trim(), StartsOn = request.StartsOn, EndsOn = request.EndsOn, Note = request.Note?.Trim() };
        db.BranchHolidays.Add(item); AddAudit("branch.holiday.created", item.Id); await db.SaveChangesAsync(ct);
        return new(item.Id, item.BranchId, item.Name, item.StartsOn, item.EndsOn, item.Note);
    }

    public async Task<bool> DeleteHolidayAsync(Guid branchId, Guid holidayId, CancellationToken ct)
    {
        if (!await scope.CanManageBranchAsync(branchId, ct)) return false;
        var item = await db.BranchHolidays.SingleOrDefaultAsync(x => x.Id == holidayId && x.BranchId == branchId, ct);
        if (item is null) return false;
        db.BranchHolidays.Remove(item); AddAudit("branch.holiday.deleted", item.Id); await db.SaveChangesAsync(ct); return true;
    }

    private Task<bool> HasOpenOrdersAsync(Guid branchId, CancellationToken ct) =>
        db.Orders.AnyAsync(order => order.BranchId == branchId &&
            order.Status != OrderStatus.Completed &&
            order.Status != OrderStatus.Cancelled &&
            order.Status != OrderStatus.Refunded, ct);

    private void AddAudit(string action, Guid entityId) => db.AuditLogs.Add(new AuditLog
    { TenantId = db.CurrentTenantId, Action = action, Entity = "Branch", EntityId = entityId, At = DateTime.UtcNow });

    private static void Apply(Branch branch, BranchRequest request, string code)
    {
        branch.Name = request.Name.Trim(); branch.Code = code; branch.Address = request.Address?.Trim();
        branch.Latitude = request.Latitude; branch.Longitude = request.Longitude; branch.Phone = request.Phone?.Trim();
        branch.Email = request.Email?.Trim(); branch.IsActive = request.IsActive;
        branch.AcceptsPickup = request.AcceptsPickup; branch.AcceptsDelivery = request.AcceptsDelivery;
    }

    private static BranchResponse ToResponse(Branch item) => new(item.Id, item.Name, item.Code, item.Address, item.Latitude,
        item.Longitude, item.Phone, item.Email, item.IsActive, item.AcceptsPickup, item.AcceptsDelivery);
}
