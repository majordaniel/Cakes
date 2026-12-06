using CakeShop.Application.BusinessSetup;
using CakeShop.Application.Common;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.BusinessSetup;

public sealed class DeliveryZoneService(AppDbContext db, BranchScope scope)
{
    public async Task<PagedResult<DeliveryZoneResponse>> GetZonesAsync(PageQuery page, CancellationToken ct)
    {
        var query = db.DeliveryZones.AsNoTracking();
        if (!scope.CanViewAll && !scope.CanManageAll)
        {
            var branchIds = scope.Apply(db.Branches.AsNoTracking()).Select(branch => branch.Id);
            query = query.Where(zone => db.BranchDeliveryZones.Any(mapping => mapping.DeliveryZoneId == zone.Id && branchIds.Contains(mapping.BranchId)));
        }
        query = query.OrderBy(zone => zone.Name);
        var total = await query.LongCountAsync(ct);
        var items = await query.Skip((page.SafePage - 1) * page.SafePageSize).Take(page.SafePageSize)
            .Select(zone => new DeliveryZoneResponse(zone.Id, zone.Name, zone.Code, zone.Fee, zone.FreeAbove, zone.MinOrder, zone.AreasJson, zone.IsActive)).ToListAsync(ct);
        return new(items, page.SafePage, page.SafePageSize, total);
    }

    public async Task<Result<DeliveryZoneResponse>> CreateZoneAsync(DeliveryZoneRequest request, CancellationToken ct)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.DeliveryZones.AnyAsync(zone => zone.Code == code, ct))
            return Result<DeliveryZoneResponse>.Failure("DELIVERY_ZONE_CODE_EXISTS", "A delivery zone with this code already exists.");
        var zone = new DeliveryZone(); Apply(zone, request, code); db.DeliveryZones.Add(zone);
        Audit("delivery-zone.created", zone.Id); await db.SaveChangesAsync(ct);
        return Result<DeliveryZoneResponse>.Success(ToResponse(zone));
    }

    public async Task<Result<DeliveryZoneResponse>> UpdateZoneAsync(Guid id, DeliveryZoneRequest request, CancellationToken ct)
    {
        var zone = await db.DeliveryZones.SingleOrDefaultAsync(item => item.Id == id, ct);
        if (zone is null || (!scope.CanViewAll && !scope.CanManageAll && !await IsZoneAccessibleAsync(id, ct)))
            return Result<DeliveryZoneResponse>.Failure("NOT_FOUND", "Delivery zone not found.");
        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.DeliveryZones.AnyAsync(item => item.Id != id && item.Code == code, ct))
            return Result<DeliveryZoneResponse>.Failure("DELIVERY_ZONE_CODE_EXISTS", "A delivery zone with this code already exists.");
        Apply(zone, request, code); Audit("delivery-zone.updated", zone.Id); await db.SaveChangesAsync(ct);
        return Result<DeliveryZoneResponse>.Success(ToResponse(zone));
    }

    public async Task<bool> DeleteZoneAsync(Guid id, CancellationToken ct)
    {
        var zone = await db.DeliveryZones.SingleOrDefaultAsync(item => item.Id == id, ct);
        if (zone is null || (!scope.CanViewAll && !scope.CanManageAll && !await IsZoneAccessibleAsync(id, ct))) return false;
        db.DeliveryZones.Remove(zone); Audit("delivery-zone.deleted", id); await db.SaveChangesAsync(ct); return true;
    }

    public async Task<PagedResult<DeliveryZoneResponse>?> GetBranchZonesAsync(Guid branchId, PageQuery page, CancellationToken ct)
    {
        if (!await scope.CanAccessAsync(branchId, ct)) return null;
        var query = from mapping in db.BranchDeliveryZones.AsNoTracking()
                    join zone in db.DeliveryZones.AsNoTracking() on mapping.DeliveryZoneId equals zone.Id
                    where mapping.BranchId == branchId
                    orderby zone.Name
                    select zone;
        var total = await query.LongCountAsync(ct);
        var items = await query.Skip((page.SafePage - 1) * page.SafePageSize).Take(page.SafePageSize)
            .Select(zone => new DeliveryZoneResponse(zone.Id, zone.Name, zone.Code, zone.Fee, zone.FreeAbove, zone.MinOrder, zone.AreasJson, zone.IsActive)).ToListAsync(ct);
        return new(items, page.SafePage, page.SafePageSize, total);
    }

    public async Task<bool> MapZoneToBranchAsync(Guid branchId, Guid zoneId, CancellationToken ct)
    {
        if (!await scope.CanManageBranchAsync(branchId, ct) || !await db.DeliveryZones.AnyAsync(zone => zone.Id == zoneId, ct)) return false;
        if (await db.BranchDeliveryZones.AnyAsync(mapping => mapping.BranchId == branchId && mapping.DeliveryZoneId == zoneId, ct)) return true;
        db.BranchDeliveryZones.Add(new BranchDeliveryZone { BranchId = branchId, DeliveryZoneId = zoneId });
        Audit("delivery-zone.mapped", zoneId); await db.SaveChangesAsync(ct); return true;
    }

    public async Task<bool> UnmapZoneFromBranchAsync(Guid branchId, Guid zoneId, CancellationToken ct)
    {
        if (!await scope.CanManageBranchAsync(branchId, ct)) return false;
        var mapping = await db.BranchDeliveryZones.SingleOrDefaultAsync(item => item.BranchId == branchId && item.DeliveryZoneId == zoneId, ct);
        if (mapping is null) return false;
        db.BranchDeliveryZones.Remove(mapping); Audit("delivery-zone.unmapped", zoneId); await db.SaveChangesAsync(ct); return true;
    }

    private async Task<bool> IsZoneAccessibleAsync(Guid zoneId, CancellationToken ct)
    {
        var branchIds = scope.Apply(db.Branches.AsNoTracking()).Select(branch => branch.Id);
        return await db.BranchDeliveryZones.AnyAsync(mapping => mapping.DeliveryZoneId == zoneId && branchIds.Contains(mapping.BranchId), ct);
    }
    private void Audit(string action, Guid id) => db.AuditLogs.Add(new AuditLog { TenantId = db.CurrentTenantId, Action = action, Entity = "DeliveryZone", EntityId = id, At = DateTime.UtcNow });
    private static void Apply(DeliveryZone zone, DeliveryZoneRequest request, string code)
    { zone.Name = request.Name.Trim(); zone.Code = code; zone.Fee = request.Fee; zone.FreeAbove = request.FreeAbove; zone.MinOrder = request.MinOrder; zone.AreasJson = request.AreasJson; zone.IsActive = request.IsActive; }
    private static DeliveryZoneResponse ToResponse(DeliveryZone zone) => new(zone.Id, zone.Name, zone.Code, zone.Fee, zone.FreeAbove, zone.MinOrder, zone.AreasJson, zone.IsActive);
}
