using CakeShop.Application.Abstractions;
using CakeShop.Application.Storefront;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Storefront;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Seeding;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;

namespace CakeShop.IntegrationTests.Tenancy;

public sealed class DemoTenantSeederTests
{
    [Fact]
    public async Task SeedsMasterAndTwoDemoTenantsWithNormalizedDomainsIdempotently()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"demo-tenants-{Guid.NewGuid():N}")
            .Options;
        using var tenantContext = new TenantContext();
        await using var db = new AppDbContext(options, tenantContext, new TestCurrentUser());
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var resolver = new TenantDomainResolver(db, cache);
        var seeder = new DemoTenantSeeder(db, tenantContext, resolver, new TestHostEnvironment());

        await seeder.SeedAsync(CancellationToken.None);
        await seeder.SeedAsync(CancellationToken.None);

        var tenantCount = await db.Tenants.CountAsync();
        Assert.Equal(3, tenantCount);
        Assert.Equal(6, await db.Branches.IgnoreQueryFilters().CountAsync());
        Assert.Equal(6, await db.DeliveryZones.IgnoreQueryFilters().CountAsync());
        Assert.Equal(18, await db.TimeSlots.IgnoreQueryFilters().CountAsync());
        Assert.Equal(12, await db.Categories.IgnoreQueryFilters().CountAsync());
        Assert.Equal(48, await db.Products.IgnoreQueryFilters().CountAsync());
        Assert.Equal(48, await db.ProductCategories.IgnoreQueryFilters().GroupBy(mapping => mapping.ProductId).CountAsync());
        // Verify the platform seeder's explicitly documented cross-tenant domain lookup sees both demo domains.
        Assert.Equal(3, await db.TenantDomains.IgnoreQueryFilters().CountAsync());
        var masterTenantId = await resolver.ResolveAsync("LOCALHOST:3000", CancellationToken.None);
        var cakesTenantId = await resolver.ResolveAsync("XYZ.LOCALHOST:3000", CancellationToken.None);
        var sugarTenantId = await resolver.ResolveAsync("AbC.LocalHost:5080", CancellationToken.None);
        Assert.NotNull(masterTenantId);
        Assert.NotNull(cakesTenantId);
        Assert.NotNull(sugarTenantId);
        Assert.NotEqual(masterTenantId, cakesTenantId);
        Assert.NotEqual(masterTenantId, sugarTenantId);
        Assert.NotEqual(cakesTenantId, sugarTenantId);
        Assert.True(await db.Tenants.IgnoreQueryFilters().AnyAsync(x => x.Id == masterTenantId && x.IsMaster));
    }

    [Fact]
    public async Task DemoCatalogsAreCompleteDifferentAndSeederRefusesProduction()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"demo-catalog-{Guid.NewGuid():N}").Options;
        using var tenantContext = new TenantContext();
        await using var db = new AppDbContext(options, tenantContext, new TestCurrentUser());
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var resolver = new TenantDomainResolver(db, cache);
        var hostEnvironment = new TestHostEnvironment { ContentRootPath = Path.Combine(Path.GetTempPath(), $"cake-demo-assets-{Guid.NewGuid():N}") };
        var storefront = new StorefrontCatalogService(db);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["FileStorage:LocalPath"] = "uploads" }).Build();
        await new DemoTenantSeeder(db, tenantContext, resolver, hostEnvironment).SeedAsync(default);
        await new DemoAssetSeeder(db, tenantContext, hostEnvironment, configuration, resolver).SeedAsync(default);
        await new DemoAssetSeeder(db, tenantContext, hostEnvironment, configuration, resolver).SeedAsync(default);

        var tenants = await db.Tenants.IgnoreQueryFilters().Where(x => !x.IsMaster).OrderBy(x => x.Slug).ToListAsync();
        var catalogs = new List<string[]>();
        foreach (var tenant in tenants)
        {
            tenantContext.Set(tenant.Slug == "cakes-cream-demo" ? "xyz.localhost" : "abc.localhost", tenant.Id);
            Assert.Equal(24, await db.Products.CountAsync());
            Assert.Equal(24, await db.ProductImages.CountAsync());
            Assert.Equal(24, await db.Products.Where(p => db.OptionGroups.Count(g => g.ProductId == p.Id) == 3).CountAsync());
            Assert.Equal(6, await db.Categories.CountAsync());
            Assert.Equal(3, await db.Branches.CountAsync());
            Assert.Equal(3, await db.DeliveryZones.CountAsync());
            Assert.Equal(3, await db.AddOns.CountAsync());
            Assert.Equal(72, await db.BranchProducts.CountAsync());
            Assert.Equal(24, await db.Products.Where(p => db.ProductAddOns.Any(a => a.ProductId == p.Id)).CountAsync());
            var theme = await db.TenantThemes.SingleAsync();
            Assert.StartsWith("/uploads/", theme.LogoUrl);
            var image = await db.ProductImages.FirstAsync();
            Assert.StartsWith("/uploads/", image.LargeUrl);
            Assert.True(File.Exists(Path.Combine(hostEnvironment.ContentRootPath, "uploads", image.StorageKey.Replace('/', Path.DirectorySeparatorChar))));
            catalogs.Add(await db.Products.OrderBy(x => x.Sku).Select(x => x.Name).ToArrayAsync());
            var storefrontPage = await storefront.GetProductsAsync(new StoreProductQuery(PageSize: 100), default);
            Assert.Equal(24, storefrontPage.Total);
            Assert.Equal(24, storefrontPage.Items.Count);
            var category = await db.Categories.OrderBy(x => x.SortOrder).FirstAsync();
            var categoryPage = await storefront.GetProductsAsync(new StoreProductQuery(Categories: category.Id.ToString(), PageSize: 100), default);
            Assert.Equal(4, categoryPage.Total);
            var pricePage = await storefront.GetProductsAsync(new StoreProductQuery(MinPrice: 10000m, MaxPrice: 20000m, PageSize: 100), default);
            Assert.All(pricePage.Items, product => Assert.InRange(product.Price, 10000m, 20000m));
        }
        Assert.NotEqual(catalogs[0], catalogs[1]);
        var themes = await db.TenantThemes.IgnoreQueryFilters().OrderBy(x => x.TenantId).Select(x => x.PrimaryColor).ToListAsync();
        Assert.Equal(2, themes.Distinct().Count());

        var production = new TestHostEnvironment { EnvironmentName = "Production" };
        await Assert.ThrowsAsync<InvalidOperationException>(() => new DemoTenantSeeder(db, tenantContext, resolver, production).SeedAsync(default));
        try { Directory.Delete(hostEnvironment.ContentRootPath, recursive: true); } catch (DirectoryNotFoundException) { }
    }

    private sealed class TestCurrentUser : ICurrentUser
    {
        public string? UserId => "integration-test-user";
    }
}
