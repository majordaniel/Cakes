using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CakeShop.Infrastructure.Storefront;

public sealed class ExpiredCapacityReservationJob(IServiceScopeFactory scopeFactory)
{
    public async Task ExecuteAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var tenant = scope.ServiceProvider.GetRequiredService<TenantContext>();
        tenant.Set(null, tenantId);
        var service = scope.ServiceProvider.GetRequiredService<AvailabilityService>();
        await service.ReleaseExpiredAsync(tenantId, cancellationToken);
    }

    public async Task ReleaseAllTenantsAsync(CancellationToken cancellationToken = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var tenants = await db.Tenants.AsNoTracking().Select(x => x.Id).ToListAsync(cancellationToken);
        foreach (var tenantId in tenants)
            await ExecuteAsync(tenantId, cancellationToken);
    }
}
