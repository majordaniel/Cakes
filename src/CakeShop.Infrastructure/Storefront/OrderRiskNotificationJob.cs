using CakeShop.Application.Abstractions;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CakeShop.Infrastructure.Storefront;

public sealed class OrderRiskNotificationService(AppDbContext db, INotificationQueue notifications)
{
    public async Task<int> AlertCurrentTenantAsync(CancellationToken ct)
    {
        if (db.CurrentTenantId is not Guid tenantId) return 0;
        var tenant = await db.Tenants.AsNoTracking().SingleAsync(x => x.Id == tenantId, ct);
        var timezone = TimeZoneInfo.FindSystemTimeZoneById(tenant.TimeZone);
        var orders = await db.Orders.Where(x => x.Status == OrderStatus.Confirmed || x.Status == OrderStatus.InProduction ||
            x.Status == OrderStatus.QualityCheck || x.Status == OrderStatus.ReadyForCollection || x.Status == OrderStatus.OutForDelivery).ToListAsync(ct);
        if (orders.Count == 0) return 0;
        var slotIds = orders.Select(x => x.TimeSlotId).Distinct().ToArray();
        var slots = await db.TimeSlots.AsNoTracking().Where(x => slotIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var branchIds = orders.Select(x => x.BranchId).Distinct().ToArray();
        var managerRoleIds = await db.Roles.Where(x => x.Code == "branch-manager").Select(x => x.Id).ToArrayAsync(ct);
        var managerRows = await db.Users.AsNoTracking().Where(user => user.IsActive && user.UserType == UserType.Staff &&
                db.UserRoles.Any(role => role.UserId == user.Id && managerRoleIds.Contains(role.RoleId)) &&
                db.UserBranches.Any(branch => branch.UserId == user.Id && branchIds.Contains(branch.BranchId)))
            .Select(user => new { user.Id, user.FullName, user.Email })
            .ToListAsync(ct);
        var managerIds = managerRows.Select(x => x.Id).ToArray();
        var assignments = await db.UserBranches.AsNoTracking().Where(x => managerIds.Contains(x.UserId) && branchIds.Contains(x.BranchId))
            .Select(x => new { x.UserId, x.BranchId }).ToListAsync(ct);
        var primaryHost = await db.TenantDomains.AsNoTracking().Where(x => x.IsPrimary).Select(x => x.Host).FirstOrDefaultAsync(ct);
        var origin = !string.IsNullOrWhiteSpace(primaryHost) ? $"https://{primaryHost}" : "http://localhost:3000";
        var now = DateTime.UtcNow;
        var queued = 0;
        foreach (var order in orders)
        {
            if (!slots.TryGetValue(order.TimeSlotId, out var slot)) continue;
            var dueLocal = DateTime.SpecifyKind(order.RequestedDate.ToDateTime(slot.EndsAt), DateTimeKind.Unspecified);
            var dueUtc = TimeZoneInfo.ConvertTimeToUtc(dueLocal, timezone);
            var isDelivery = string.Equals(order.FulfilmentType, "delivery", StringComparison.OrdinalIgnoreCase);
            var milestoneReached = isDelivery
                ? order.Status is OrderStatus.Delivered or OrderStatus.Completed
                : order.Status is OrderStatus.ReadyForCollection or OrderStatus.Collected or OrderStatus.Completed;
            string? eventKey = null;
            string? alertType = null;
            if (!milestoneReached && now >= dueUtc)
            {
                eventKey = "order-late";
                alertType = "late";
            }
            else if (!milestoneReached && now >= dueUtc.AddHours(-24))
            {
                eventKey = "order-at-risk";
                alertType = "at-risk";
            }
            if (eventKey is null || alertType is null) continue;
            foreach (var manager in managerRows.Where(x => assignments.Any(assignment => assignment.UserId == x.Id && assignment.BranchId == order.BranchId)))
            {
                await notifications.QueueAsync(eventKey, manager.Email, manager.FullName,
                    new Dictionary<string, string?> { ["name"] = manager.FullName, ["orderNumber"] = order.OrderNumber,
                        ["status"] = order.Status.ToString(), ["orderUrl"] = $"{origin}/account/orders/{order.Id}" },
                    ct, $"order-risk:{order.Id:N}:{alertType}:{manager.Id:N}");
                queued++;
            }
        }
        return queued;
    }
}

public sealed class OrderRiskNotificationJob(IServiceScopeFactory scopeFactory)
{
    public async Task<int> AlertAllTenantsAsync(CancellationToken ct)
    {
        await using var firstScope = scopeFactory.CreateAsyncScope();
        var firstDb = firstScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var tenantIds = await firstDb.Tenants.AsNoTracking().Select(x => x.Id).ToListAsync(ct);
        var total = 0;
        foreach (var tenantId in tenantIds)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<TenantContext>().Set(null, tenantId);
            total += await scope.ServiceProvider.GetRequiredService<OrderRiskNotificationService>().AlertCurrentTenantAsync(ct);
        }
        return total;
    }
}
