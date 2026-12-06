using System.Net;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace CakeShop.Infrastructure.Seeding;

/// <summary>Writes deterministic SVG demo artwork into local file storage; no remote image URLs are used.</summary>
public sealed class DemoAssetSeeder(AppDbContext db, TenantContext tenant, IHostEnvironment environment,
    IConfiguration configuration, ITenantDomainResolver domains)
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        DemoSeedGuard.RequireDevelopment(environment);
        var localPath = configuration["FileStorage:LocalPath"]
            ?? throw new InvalidOperationException("FileStorage:LocalPath must be configured before seeding demo artwork.");
        var root = Path.GetFullPath(localPath, environment.ContentRootPath);
        var originalHost = tenant.Host;
        var originalTenantId = tenant.TenantId;
        var wasPlatform = tenant.IsPlatformContext;
        var wasHub = tenant.IsCustomerHubContext;
        try
        {
            tenant.Set(null, null, isPlatformContext: true);
            var tenants = await db.Tenants.Where(x => x.Slug == "cakes-cream-demo" || x.Slug == "sugar-bloom-demo").ToListAsync(cancellationToken);
            foreach (var item in tenants)
            {
                var host = item.Slug == "cakes-cream-demo" ? "xyz.localhost" : "abc.localhost";
                tenant.Set(host, item.Id);
                var palette = item.Slug == "cakes-cream-demo" ? (Primary: "#8B2942", Secondary: "#F7E8E5") : (Primary: "#27655A", Secondary: "#E5F1E9");
                var title = item.Slug == "cakes-cream-demo" ? "XYZ Cakes & Pastries" : "ABC Bakery & Confectionery";
                var theme = await db.TenantThemes.SingleOrDefaultAsync(cancellationToken);
                if (theme is null)
                {
                    theme = new TenantTheme { TenantId = item.Id };
                    db.TenantThemes.Add(theme);
                }
                theme.PrimaryColor = palette.Primary;
                theme.SecondaryColor = palette.Secondary;
                theme.LogoUrl = $"/uploads/tenants/{item.Id:N}/theme/logo.svg";
                theme.FaviconUrl = theme.LogoUrl;
                theme.SeoTitle = title;
                theme.SeoDescription = $"Made-to-order celebration cakes and pastries from {title}.";
                var logoPath = Resolve(root, $"tenants/{item.Id:N}/theme/logo.svg");
                Directory.CreateDirectory(Path.GetDirectoryName(logoPath)!);
                await File.WriteAllTextAsync(logoPath, LogoSvg(title, palette.Primary, palette.Secondary), cancellationToken);

                var products = await db.Products.OrderBy(x => x.Sku).ToListAsync(cancellationToken);
                foreach (var product in products)
                {
                    var key = $"tenants/{item.Id:N}/catalog/products/{product.Id:N}/demo.svg";
                    var imagePath = Resolve(root, key);
                    Directory.CreateDirectory(Path.GetDirectoryName(imagePath)!);
                    await File.WriteAllTextAsync(imagePath, ProductSvg(product.Name, palette.Primary, palette.Secondary), cancellationToken);
                    var image = await db.ProductImages.SingleOrDefaultAsync(x => x.ProductId == product.Id && x.IsPrimary, cancellationToken);
                    if (image is null)
                    {
                        image = new ProductImage { TenantId = item.Id, ProductId = product.Id, IsPrimary = true };
                        db.ProductImages.Add(image);
                    }
                    var url = $"/uploads/{key}";
                    image.StorageKey = key;
                    image.ThumbUrl = url;
                    image.MediumUrl = url;
                    image.LargeUrl = url;
                    image.AltText = product.Name;
                }
                await db.SaveChangesAsync(cancellationToken);
                domains.Invalidate(host);
            }
        }
        finally
        {
            tenant.Set(originalHost, originalTenantId, wasPlatform, wasHub);
        }
    }

    private static string Resolve(string root, string key)
    {
        var path = Path.GetFullPath(Path.Combine(root, key.Replace('/', Path.DirectorySeparatorChar)));
        if (!path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Demo artwork path escaped local file storage.");
        return path;
    }

    private static string LogoSvg(string title, string primary, string secondary) => $"""
        <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 520 150" role="img" aria-label="{WebUtility.HtmlEncode(title)}">
          <rect width="520" height="150" rx="28" fill="{secondary}"/><circle cx="76" cy="75" r="50" fill="{primary}"/>
          <path d="M42 91h68l-8-39H50zM52 48h48M57 39h38" fill="none" stroke="#fff" stroke-width="7" stroke-linecap="round"/>
          <text x="145" y="88" font-family="Georgia,serif" font-size="31" font-weight="700" fill="{primary}">{WebUtility.HtmlEncode(title)}</text>
        </svg>
        """;

    private static string ProductSvg(string name, string primary, string secondary) => $"""
        <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 800 600" role="img" aria-label="{WebUtility.HtmlEncode(name)}">
          <defs><linearGradient id="bg" x2="0" y2="1"><stop stop-color="{secondary}"/><stop offset="1" stop-color="#fffaf5"/></linearGradient></defs>
          <rect width="800" height="600" fill="url(#bg)"/><ellipse cx="400" cy="470" rx="245" ry="40" fill="#573a35" opacity=".12"/>
          <path d="M220 365h360l-34 105H254z" fill="{primary}"/><path d="M245 310h310l25 60H220z" fill="#fff4dc"/>
          <path d="M285 300c0-65 51-116 115-116s115 51 115 116" fill="none" stroke="{primary}" stroke-width="23" stroke-linecap="round"/>
          <circle cx="330" cy="320" r="12" fill="#d59163"/><circle cx="400" cy="305" r="13" fill="#bd4763"/><circle cx="468" cy="325" r="11" fill="#d59163"/>
          <text x="400" y="540" text-anchor="middle" font-family="Georgia,serif" font-size="27" fill="{primary}">{WebUtility.HtmlEncode(name)}</text>
        </svg>
        """;
}
