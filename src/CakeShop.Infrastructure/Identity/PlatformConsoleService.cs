using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using CakeShop.Application.Tenants;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.Identity;

public sealed class PlatformConsoleService(
    AppDbContext db,
    TenantContext tenantContext,
    IHttpContextAccessor httpContextAccessor,
    ITenantDomainResolver tenantDomainResolver)
{
    public async Task<PlatformDashboardResponse> GetDashboardAsync(CancellationToken cancellationToken)
    {
        EnsurePlatformContext();
        var tenants = db.Tenants.IgnoreQueryFilters().AsNoTracking().Where(tenant => !tenant.IsDeleted && !tenant.IsMaster);
        var active = await tenants.CountAsync(tenant => tenant.Status == "Active", cancellationToken);
        var suspended = await tenants.CountAsync(tenant => tenant.Status == "Suspended", cancellationToken);
        var databaseReachable = false;
        try
        {
            databaseReachable = await db.Database.CanConnectAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            databaseReachable = false;
        }

        var version = typeof(PlatformConsoleService).Assembly.GetName().Version?.ToString() ?? "unknown";
        return new PlatformDashboardResponse(active, suspended, databaseReachable, version);
    }

    public async Task<IReadOnlyList<PlatformTenantResponse>> GetTenantsAsync(CancellationToken cancellationToken)
    {
        EnsurePlatformContext();
        var tenants = await db.Tenants.IgnoreQueryFilters().AsNoTracking()
            .Where(tenant => !tenant.IsDeleted && !tenant.IsMaster)
            .OrderBy(tenant => tenant.Name)
            .ToListAsync(cancellationToken);
        var tenantIds = tenants.Select(tenant => tenant.Id).ToArray();
        var domains = await db.TenantDomains.IgnoreQueryFilters().AsNoTracking()
            .Where(domain => tenantIds.Contains(domain.TenantId) && !domain.IsDeleted && domain.IsPrimary)
            .ToDictionaryAsync(domain => domain.TenantId, cancellationToken);

        return tenants.Select(tenant => ToTenantResponse(tenant, domains.GetValueOrDefault(tenant.Id)?.Host)).ToArray();
    }

    public async Task<PlatformTenantResponse?> GetTenantAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        EnsurePlatformContext();
        var tenant = await db.Tenants.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == tenantId && !item.IsDeleted && !item.IsMaster, cancellationToken);
        if (tenant is null) return null;
        var host = await db.TenantDomains.IgnoreQueryFilters().AsNoTracking()
            .Where(domain => domain.TenantId == tenantId && !domain.IsDeleted && domain.IsPrimary)
            .Select(domain => domain.Host).FirstOrDefaultAsync(cancellationToken);
        return ToTenantResponse(tenant, host);
    }

    public async Task<PlatformTenantResponse?> UpdateTenantAsync(Guid tenantId, UpdatePlatformTenantRequest request, CancellationToken cancellationToken)
    {
        EnsurePlatformContext();
        var tenant = await db.Tenants.IgnoreQueryFilters()
            .SingleOrDefaultAsync(item => item.Id == tenantId && !item.IsDeleted && !item.IsMaster, cancellationToken);
        if (tenant is null) return null;
        if (request.Currency.Trim().Length != 3) throw new ArgumentException("Currency must be a three-letter code.", nameof(request));

        tenant.Name = request.Name.Trim();
        tenant.TimeZone = request.TimeZone.Trim();
        tenant.Currency = request.Currency.Trim().ToUpperInvariant();
        AddAudit("platform.tenant.updated", "Tenant", tenant.Id);
        await db.SaveChangesAsync(cancellationToken);
        return await GetTenantAsync(tenant.Id, cancellationToken);
    }

    public async Task<bool> SetTenantStatusAsync(Guid tenantId, bool suspended, CancellationToken cancellationToken)
    {
        EnsurePlatformContext();
        var tenant = await db.Tenants.IgnoreQueryFilters()
            .SingleOrDefaultAsync(item => item.Id == tenantId && !item.IsDeleted && !item.IsMaster, cancellationToken);
        if (tenant is null) return false;
        var status = suspended ? "Suspended" : "Active";
        if (tenant.Status == status) return true;
        tenant.Status = status;
        AddAudit(suspended ? "platform.tenant.suspended" : "platform.tenant.reactivated", "Tenant", tenant.Id);
        var hosts = await db.TenantDomains.IgnoreQueryFilters().Where(domain => domain.TenantId == tenantId && !domain.IsDeleted)
            .Select(domain => domain.Host).ToListAsync(cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        foreach (var host in hosts) tenantDomainResolver.Invalidate(host);
        return true;
    }

    public async Task<bool> DeleteTenantAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        EnsurePlatformContext();
        var tenant = await db.Tenants.IgnoreQueryFilters()
            .SingleOrDefaultAsync(item => item.Id == tenantId && !item.IsDeleted && !item.IsMaster, cancellationToken);
        if (tenant is null) return false;

        var now = DateTime.UtcNow;
        var domains = await db.TenantDomains.IgnoreQueryFilters()
            .Where(domain => domain.TenantId == tenantId && !domain.IsDeleted)
            .ToListAsync(cancellationToken);
        var masterHost = tenantContext.Host ?? "localhost";
        if (domains.Count > 0)
        {
            tenantContext.Set(domains[0].Host, tenantId);
            try
            {
                foreach (var domain in domains)
                {
                    domain.IsDeleted = true;
                    domain.DeletedAt = now;
                }
                await db.SaveChangesAsync(cancellationToken);
            }
            finally
            {
                tenantContext.Set(masterHost, null, isPlatformContext: true);
            }
        }

        tenant.IsDeleted = true;
        tenant.DeletedAt = now;
        tenant.Status = "Deleted";
        AddAudit("platform.tenant.deleted", "Tenant", tenant.Id);
        await db.SaveChangesAsync(cancellationToken);
        foreach (var domain in domains) tenantDomainResolver.Invalidate(domain.Host);
        return true;
    }

    public async Task<IReadOnlyList<PlatformDomainResponse>> GetDomainsAsync(CancellationToken cancellationToken)
    {
        EnsurePlatformContext();
        return await (from domain in db.TenantDomains.IgnoreQueryFilters().AsNoTracking()
                      join tenant in db.Tenants.IgnoreQueryFilters().AsNoTracking() on domain.TenantId equals tenant.Id
                      where !domain.IsDeleted && !tenant.IsDeleted && !tenant.IsMaster
                      orderby tenant.Name, domain.Host
                      select new PlatformDomainResponse(domain.Id, tenant.Id, tenant.Name, domain.Host,
                          domain.IsPrimary, domain.IsVerified, domain.SslStatus, domain.VerificationMethod,
                          domain.IsVerified ? null : domain.VerificationToken, domain.VerifiedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<PlatformDomainResponse?> GetDomainAsync(Guid domainId, CancellationToken cancellationToken)
    {
        EnsurePlatformContext();
        return await (from domain in db.TenantDomains.IgnoreQueryFilters().AsNoTracking()
                      join tenant in db.Tenants.IgnoreQueryFilters().AsNoTracking() on domain.TenantId equals tenant.Id
                      where domain.Id == domainId && !domain.IsDeleted && !tenant.IsDeleted && !tenant.IsMaster
                      select new PlatformDomainResponse(domain.Id, tenant.Id, tenant.Name, domain.Host,
                          domain.IsPrimary, domain.IsVerified, domain.SslStatus, domain.VerificationMethod,
                          domain.IsVerified ? null : domain.VerificationToken, domain.VerifiedAt))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<PlatformDomainResponse?> AddDomainAsync(Guid tenantId, AttachPlatformDomainRequest request, CancellationToken cancellationToken)
    {
        EnsurePlatformContext();
        var masterHost = tenantContext.Host ?? "localhost";
        var tenant = await db.Tenants.IgnoreQueryFilters()
            .SingleOrDefaultAsync(item => item.Id == tenantId && !item.IsDeleted && !item.IsMaster, cancellationToken);
        if (tenant is null) return null;
        var host = TenantHost.Normalize(request.Host);
        if (host is null || await db.TenantDomains.IgnoreQueryFilters().AnyAsync(domain => domain.Host == host && !domain.IsDeleted, cancellationToken))
            throw new InvalidOperationException("The domain is invalid or already assigned.");

        if (request.IsPrimary)
        {
            var currentPrimary = await db.TenantDomains.IgnoreQueryFilters()
                .Where(domain => domain.TenantId == tenantId && domain.IsPrimary && !domain.IsDeleted)
                .ToListAsync(cancellationToken);
            foreach (var current in currentPrimary) current.IsPrimary = false;
        }
        var isLocalDomain = host.EndsWith(".localhost", StringComparison.Ordinal) || host == "localhost";
        tenantContext.Set(host, tenantId);
        var domain = new TenantDomain
        {
            TenantId = tenantId,
            Host = host,
            IsPrimary = request.IsPrimary,
            IsVerified = isLocalDomain,
            SslStatus = isLocalDomain ? "Active" : "Pending",
            VerificationToken = CreateVerificationToken(),
            VerificationMethod = isLocalDomain ? "LocalDevelopment" : "HttpChallenge",
            VerifiedAt = isLocalDomain ? DateTime.UtcNow : null
        };
        try
        {
            db.TenantDomains.Add(domain);
            AddAudit("platform.domain.added", "TenantDomain", domain.Id);
            await db.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            tenantContext.Set(masterHost, null, isPlatformContext: true);
        }
        tenantDomainResolver.Invalidate(host);
        return new PlatformDomainResponse(domain.Id, tenantId, tenant.Name, domain.Host, domain.IsPrimary, domain.IsVerified,
            domain.SslStatus, domain.VerificationMethod, domain.IsVerified ? null : domain.VerificationToken, domain.VerifiedAt);
    }

    public async Task<PlatformDomainResponse?> VerifyDomainAsync(Guid domainId, VerifyPlatformDomainRequest request, CancellationToken cancellationToken)
    {
        EnsurePlatformContext();
        var masterHost = tenantContext.Host ?? "localhost";
        var domain = await db.TenantDomains.IgnoreQueryFilters()
            .SingleOrDefaultAsync(item => item.Id == domainId && !item.IsDeleted, cancellationToken);
        if (domain is null) return null;
        var tenant = await db.Tenants.IgnoreQueryFilters()
            .SingleOrDefaultAsync(item => item.Id == domain.TenantId && !item.IsDeleted && !item.IsMaster, cancellationToken);
        if (tenant is null) return null;
        if (!CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(domain.VerificationToken),
                Encoding.UTF8.GetBytes(request.VerificationToken.Trim())))
            throw new InvalidOperationException("The verification token does not match the pending domain challenge.");

        try
        {
            tenantContext.Set(domain.Host, tenant.Id);
            domain.IsVerified = true;
            domain.SslStatus = "Active";
            domain.VerifiedAt = DateTime.UtcNow;
            AddAudit("platform.domain.verified", "TenantDomain", domain.Id);
            await db.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            tenantContext.Set(masterHost, null, isPlatformContext: true);
        }
        tenantDomainResolver.Invalidate(domain.Host);
        return new PlatformDomainResponse(domain.Id, tenant.Id, tenant.Name, domain.Host, domain.IsPrimary, domain.IsVerified,
            domain.SslStatus, domain.VerificationMethod, null, domain.VerifiedAt);
    }

    private void EnsurePlatformContext()
    {
        if (!tenantContext.IsPlatformContext || tenantContext.TenantId.HasValue)
            throw new UnauthorizedAccessException("Platform console operations require the master host context.");
    }

    private void AddAudit(string action, string entity, Guid entityId)
    {
        var actorId = Guid.TryParse(httpContextAccessor.HttpContext?.User.FindFirstValue("sub"), out var parsed) ? parsed : (Guid?)null;
        db.AuditLogs.Add(new AuditLog
        {
            Action = action,
            Entity = entity,
            EntityId = entityId,
            UserId = actorId,
            IpAddress = httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString(),
            At = DateTime.UtcNow
        });
    }

    private static PlatformTenantResponse ToTenantResponse(Tenant tenant, string? primaryHost) =>
        new(tenant.Id, tenant.Name, tenant.Slug, tenant.Status, tenant.TimeZone, tenant.Currency, primaryHost);

    private static string CreateVerificationToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
}
