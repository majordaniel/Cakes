using System.Globalization;
using CakeShop.Application.Abstractions;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CakeShop.Infrastructure.Storefront;

public sealed class ReviewRequestJob(IServiceScopeFactory scopeFactory)
{
    public async Task<int> SendAllTenantsAsync(CancellationToken ct = default)
    {
        await using var first = scopeFactory.CreateAsyncScope();
        var db = first.ServiceProvider.GetRequiredService<AppDbContext>();
        var tenantIds = await db.Tenants.AsNoTracking().Select(x => x.Id).ToListAsync(ct);
        var total = 0;
        foreach (var tenantId in tenantIds)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<TenantContext>().Set(null, tenantId);
            total += await SendCurrentTenantAsync(scope.ServiceProvider, ct);
        }
        return total;
    }

    private static async Task<int> SendCurrentTenantAsync(IServiceProvider services, CancellationToken ct)
    {
        var db = services.GetRequiredService<AppDbContext>();
        var notifications = services.GetRequiredService<INotificationQueue>();
        var rows = await (from order in db.Orders
                          join customer in db.Customers on order.CustomerId equals customer.Id
                          where order.Status == OrderStatus.Completed && order.CustomerId != null
                          select new { order.Id, order.OrderNumber, customer.Name, customer.Email })
            .ToListAsync(ct);
        var sent = 0;
        foreach (var row in rows.Where(x => !string.IsNullOrWhiteSpace(x.Email)))
        {
            var before = await db.NotificationLogs.AnyAsync(x => x.DeduplicationKey == $"review-request:{row.Id:N}", ct);
            await notifications.QueueAsync("review-request", row.Email, row.Name,
                new Dictionary<string, string?>
                {
                    ["name"] = row.Name, ["orderNumber"] = row.OrderNumber,
                    ["orderUrl"] = $"/account/orders/{row.Id}"
                }, ct, $"review-request:{row.Id:N}");
            if (!before) sent++;
        }
        return sent;
    }
}

public sealed class LowStockAlertJob(IServiceScopeFactory scopeFactory)
{
    public async Task<int> AlertAllTenantsAsync(CancellationToken ct = default)
    {
        await using var first = scopeFactory.CreateAsyncScope();
        var root = first.ServiceProvider.GetRequiredService<AppDbContext>();
        var tenantIds = await root.Tenants.AsNoTracking().Select(x => x.Id).ToListAsync(ct);
        var total = 0;
        foreach (var tenantId in tenantIds)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<TenantContext>().Set(null, tenantId);
            total += await AlertCurrentTenantAsync(scope.ServiceProvider, ct);
        }
        return total;
    }

    private static async Task<int> AlertCurrentTenantAsync(IServiceProvider services, CancellationToken ct)
    {
        var db = services.GetRequiredService<AppDbContext>();
        var notifications = services.GetRequiredService<INotificationQueue>();
        var rows = await (from stock in db.IngredientStocks
                          join ingredient in db.Ingredients on stock.IngredientId equals ingredient.Id
                          join branch in db.Branches on stock.BranchId equals branch.Id
                          where ingredient.IsActive && stock.Quantity <= ingredient.ReorderLevel
                          select new { stock.BranchId, stock.IngredientId, stock.Quantity, ingredient.Name, ingredient.ReorderLevel, BranchName = branch.Name })
            .ToListAsync(ct);
        var roleIds = await db.Roles.Where(x => x.Code == "business-owner" || x.Code == "branch-manager")
            .Select(x => new { x.Id, x.Code }).ToListAsync(ct);
        var ownerRoleIds = roleIds.Where(x => x.Code == "business-owner").Select(x => x.Id).ToArray();
        var managerRoleIds = roleIds.Where(x => x.Code == "branch-manager").Select(x => x.Id).ToArray();
        var ownerIds = await db.UserRoles.Where(x => ownerRoleIds.Contains(x.RoleId)).Select(x => x.UserId).ToArrayAsync(ct);
        var managerRows = await (from link in db.UserBranches
                                 join userRole in db.UserRoles on link.UserId equals userRole.UserId
                                 where managerRoleIds.Contains(userRole.RoleId)
                                 select new { link.BranchId, link.UserId }).Distinct().ToListAsync(ct);
        var users = await db.Users.Where(x => x.IsActive && (ownerIds.Contains(x.Id) || managerRows.Select(m => m.UserId).Contains(x.Id)))
            .Select(x => new { x.Id, x.Email, x.FullName }).ToListAsync(ct);
        var day = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        var queued = 0;
        foreach (var row in rows)
        {
            foreach (var user in users.Where(x => ownerIds.Contains(x.Id) || managerRows.Any(m => m.UserId == x.Id && m.BranchId == row.BranchId)))
            {
                if (string.IsNullOrWhiteSpace(user.Email)) continue;
                var key = $"low-stock:{row.BranchId:N}:{row.IngredientId:N}:{day}:{user.Email.ToLowerInvariant()}";
                var before = await db.NotificationLogs.AnyAsync(x => x.DeduplicationKey == key, ct);
                await notifications.QueueAsync("low-stock", user.Email, user.FullName,
                    new Dictionary<string, string?>
                    {
                        ["ingredient"] = row.Name, ["branch"] = row.BranchName,
                        ["quantity"] = row.Quantity.ToString("0.###", CultureInfo.InvariantCulture),
                        ["reorderLevel"] = row.ReorderLevel.ToString("0.###", CultureInfo.InvariantCulture)
                    }, ct, key);
                if (!before) queued++;
            }
        }
        return queued;
    }
}

public sealed class OrderAutoCloseJob(IServiceScopeFactory scopeFactory)
{
    public async Task<int> CloseAllTenantsAsync(CancellationToken ct = default)
    {
        await using var first = scopeFactory.CreateAsyncScope();
        var root = first.ServiceProvider.GetRequiredService<AppDbContext>();
        var tenantIds = await root.Tenants.AsNoTracking().Select(x => x.Id).ToListAsync(ct);
        var total = 0;
        foreach (var tenantId in tenantIds)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<TenantContext>().Set(null, tenantId);
            total += await scope.ServiceProvider.GetRequiredService<OrderService>().AutoCloseAsync(tenantId, ct);
        }
        return total;
    }
}

public sealed class AbandonedCartReminderJob(IServiceScopeFactory scopeFactory)
{
    public async Task<int> SendAllTenantsAsync(CancellationToken ct = default)
    {
        await using var first = scopeFactory.CreateAsyncScope();
        var root = first.ServiceProvider.GetRequiredService<AppDbContext>();
        var tenantIds = await root.Tenants.AsNoTracking().Select(x => x.Id).ToListAsync(ct);
        var total = 0;
        foreach (var tenantId in tenantIds)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<TenantContext>().Set(null, tenantId);
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var enabled = await db.TenantSettings.Where(x => x.Key == "Notifications.AbandonedCartRemindersEnabled")
                .Select(x => x.Value).FirstOrDefaultAsync(ct);
            if (!bool.TryParse(enabled, out var isEnabled) || !isEnabled) continue;
            var hoursText = await db.TenantSettings.Where(x => x.Key == "Notifications.AbandonedCartReminderAfterHours")
                .Select(x => x.Value).FirstOrDefaultAsync(ct);
            var hours = int.TryParse(hoursText, out var parsed) ? Math.Clamp(parsed, 1, 168) : 24;
            var cutoff = DateTime.UtcNow.AddHours(-hours);
            var carts = await db.Carts.Where(x => x.CustomerId != null && x.CreatedAt <= cutoff &&
                (x.ExpiresAtUtc == null || x.ExpiresAtUtc > DateTime.UtcNow) && db.CartItems.Any(item => item.CartId == x.Id))
                .Select(x => new { x.Id, CustomerId = x.CustomerId!.Value }).ToListAsync(ct);
            var portal = scope.ServiceProvider.GetRequiredService<CustomerPortalService>();
            var notifications = scope.ServiceProvider.GetRequiredService<INotificationQueue>();
            foreach (var cart in carts)
            {
                var customer = await db.Customers.Where(x => x.Id == cart.CustomerId).Select(x => new { x.Name, x.Email }).SingleOrDefaultAsync(ct);
                if (customer is null || string.IsNullOrWhiteSpace(customer.Email)) continue;
                var key = $"abandoned-cart:{cart.Id:N}";
                await portal.AddInAppAsync(cart.CustomerId, "abandoned-cart", "Your cake order is waiting", "Complete your order whenever you are ready.", "/cart", key, ct);
                await notifications.QueueAsync("abandoned-cart", customer.Email, customer.Name,
                    new Dictionary<string, string?> { ["name"] = customer.Name, ["cartUrl"] = "/cart" }, ct, key);
                total++;
            }
        }
        return total;
    }
}
