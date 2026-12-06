using CakeShop.Application.Abstractions;
using CakeShop.Application.Store;
using CakeShop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.Tenancy;

public sealed class StoreConfigService(AppDbContext db, ITenantProvider tenantProvider)
{
    public async Task<StoreConfigDto?> GetAsync(CancellationToken cancellationToken)
    {
        if (tenantProvider.TenantId is not Guid tenantId) return null;
        var tenant = await db.Tenants.AsNoTracking()
            .Where(item => item.Id == tenantId && item.Status == "Active")
            .Select(item => new { item.Id, item.Name, item.Currency, item.TimeZone })
            .SingleOrDefaultAsync(cancellationToken);
        if (tenant is null) return null;

        var theme = await db.TenantThemes.AsNoTracking().SingleOrDefaultAsync(cancellationToken);
        var settings = await db.TenantSettings.AsNoTracking()
            .ToDictionaryAsync(setting => setting.Key, setting => setting.Value, StringComparer.OrdinalIgnoreCase, cancellationToken);
        return new StoreConfigDto(tenant.Id, tenant.Name, tenant.Currency, tenant.TimeZone,
            new StoreThemeDto(theme?.LogoUrl, theme?.FaviconUrl, theme?.PrimaryColor ?? "#7B263A",
                theme?.SecondaryColor ?? "#F5E9E3", theme?.HeadingFont, theme?.BodyFont, theme?.SeoTitle,
                theme?.SeoDescription, theme?.ContactEmail, theme?.ContactPhone, theme?.SocialLinksJson), settings);
    }
}
