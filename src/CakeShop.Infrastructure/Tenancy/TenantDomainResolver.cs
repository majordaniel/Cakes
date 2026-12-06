using CakeShop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;

namespace CakeShop.Infrastructure.Tenancy;

public interface ITenantDomainResolver
{
    Task<Guid?> ResolveAsync(string host, CancellationToken cancellationToken);
    Task<TenantDomainResolution?> ResolveDomainAsync(string host, CancellationToken cancellationToken);
    void Invalidate(string host);
}

public sealed record TenantDomainResolution(Guid TenantId, bool IsMaster, bool IsSuspended);

public sealed class TenantDomainResolver(AppDbContext db, IMemoryCache cache, IConfiguration? configuration = null) : ITenantDomainResolver
{
    public async Task<Guid?> ResolveAsync(string host, CancellationToken cancellationToken) =>
        (await ResolveDomainAsync(host, cancellationToken))?.TenantId;

    public Task<TenantDomainResolution?> ResolveDomainAsync(string host, CancellationToken cancellationToken)
    {
        var normalizedHost = TenantHost.Normalize(host);
        if (normalizedHost is null) return Task.FromResult<TenantDomainResolution?>(null);

        return cache.GetOrCreateAsync<TenantDomainResolution?>(CacheKey(normalizedHost), async entry =>
        {
            var cacheSeconds = configuration?.GetValue<int>("Tenancy:HostCacheSeconds") ?? 60;
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(cacheSeconds > 0 ? cacheSeconds : 60);
            // Platform-level lookup: the host must be found before a tenant context exists.
            var resolved = await (
                from domain in db.TenantDomains.IgnoreQueryFilters().AsNoTracking()
                join tenant in db.Tenants.IgnoreQueryFilters().AsNoTracking() on domain.TenantId equals tenant.Id
                where domain.Host == normalizedHost && domain.IsVerified && !domain.IsDeleted && !tenant.IsDeleted
                select new { domain.TenantId, tenant.IsMaster, tenant.Status })
                .SingleOrDefaultAsync(cancellationToken);
            return resolved is null ? null : new TenantDomainResolution(resolved.TenantId, resolved.IsMaster, resolved.Status == "Suspended");
        })!;
    }

    public void Invalidate(string host)
    {
        var normalizedHost = TenantHost.Normalize(host);
        if (normalizedHost is not null) cache.Remove(CacheKey(normalizedHost));
    }

    private static string CacheKey(string host) => $"tenant-domain:{host}";
}
