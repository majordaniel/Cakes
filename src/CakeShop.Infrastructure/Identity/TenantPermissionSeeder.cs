using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.Identity;

public sealed class TenantPermissionSeeder(AppDbContext db, TenantContext tenantContext)
{
    public async Task SeedPermissionCatalogAsync(CancellationToken cancellationToken)
    {
        TenantPermissionCatalog.AddMissingPermissions(db);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task SeedDefaultsForTenantAsync(Guid tenantId, string? host, CancellationToken cancellationToken)
    {
        tenantContext.Set(host, tenantId);
        var permissions = await db.Permissions.AsNoTracking().ToDictionaryAsync(x => x.Code, cancellationToken);
        foreach (var defaultRole in TenantPermissionCatalog.DefaultRoles)
        {
            var role = await db.Roles.SingleOrDefaultAsync(x => x.Code == defaultRole.Code, cancellationToken);
            if (role is null)
            {
                role = new Role { TenantId = tenantId, Code = defaultRole.Code, Name = defaultRole.Name, IsSystem = true };
                db.Roles.Add(role);
            }
            foreach (var permissionCode in defaultRole.Permissions)
            {
                if (!permissions.TryGetValue(permissionCode, out var permission))
                    throw new InvalidOperationException($"Permission '{permissionCode}' is missing from the catalog.");
                if (!await db.RolePermissions.AnyAsync(x => x.RoleId == role.Id && x.PermissionId == permission.Id, cancellationToken))
                    db.RolePermissions.Add(new RolePermission { TenantId = tenantId, RoleId = role.Id, PermissionId = permission.Id });
            }
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task SeedDefaultsForAllTenantsAsync(CancellationToken cancellationToken)
    {
        await SeedPermissionCatalogAsync(cancellationToken);
        var tenants = await db.Tenants.AsNoTracking().Select(x => new { x.Id, x.Slug }).ToListAsync(cancellationToken);
        foreach (var tenant in tenants)
            await SeedDefaultsForTenantAsync(tenant.Id, tenant.Slug, cancellationToken);
    }
}
