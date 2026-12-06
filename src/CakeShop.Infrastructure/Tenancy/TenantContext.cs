using CakeShop.Application.Abstractions;

namespace CakeShop.Infrastructure.Tenancy;

public sealed class TenantContext : ITenantProvider, IDisposable
{
    public Guid? TenantId { get; private set; }
    public string? Host { get; private set; }
    public bool IsPlatformContext { get; private set; }
    public bool IsCustomerHubContext { get; private set; }

    public void Set(string? host, Guid? tenantId, bool isPlatformContext = false, bool isCustomerHubContext = false)
    {
        Host = host;
        TenantId = tenantId;
        IsPlatformContext = isPlatformContext;
        IsCustomerHubContext = isCustomerHubContext;
    }

    public void Dispose()
    {
        Host = null;
        TenantId = null;
        IsPlatformContext = false;
        IsCustomerHubContext = false;
    }
}
