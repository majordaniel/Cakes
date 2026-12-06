using CakeShop.Api.Controllers;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Store;
using CakeShop.Domain.Common;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace CakeShop.IntegrationTests.Tenancy;

public sealed class TenantIsolationTests
{
    private readonly string _databaseName = $"tenant-isolation-{Guid.NewGuid():N}";

    [Fact]
    public async Task EveryTenantEntityHasAGlobalQueryFilter()
    {
        using var tenant = new TenantContext();
        await using var db = CreateContext(tenant);

        var tenantEntityTypes = db.Model.GetEntityTypes()
            .Where(entityType => typeof(ITenantEntity).IsAssignableFrom(entityType.ClrType))
            .ToArray();

        Assert.NotEmpty(tenantEntityTypes);
        Assert.All(tenantEntityTypes, entityType => Assert.NotNull(entityType.GetQueryFilter()));
    }

    [Fact]
    public void EveryBusinessSetupTenantEntityHasAGlobalQueryFilter()
    {
        using var tenant = new TenantContext();
        using var db = CreateContext(tenant);
        var entityTypes = new[]
        {
            typeof(Branch), typeof(BranchOpeningHours), typeof(BranchHoliday), typeof(BranchCapacity),
            typeof(DeliveryZone), typeof(BranchDeliveryZone), typeof(TimeSlot), typeof(Brand)
        };

        Assert.All(entityTypes, type => Assert.NotNull(db.Model.FindEntityType(type)?.GetQueryFilter()));
    }

    [Fact]
    public void EveryCatalogTenantEntityHasAGlobalQueryFilter()
    {
        using var tenant = new TenantContext();
        using var db = CreateContext(tenant);
        var types = new[] { typeof(Category), typeof(Product), typeof(ProductImage), typeof(ProductCategory) };
        Assert.All(types, type => Assert.NotNull(db.Model.FindEntityType(type)?.GetQueryFilter()));
    }

    [Fact]
    public async Task CatalogEntitiesCannotBeReadOrWrittenAcrossTenants()
    {
        var tenantA = new Tenant { Name = "Catalog A", Slug = "catalog-a" };
        var tenantB = new Tenant { Name = "Catalog B", Slug = "catalog-b" };
        using (var root = new TenantContext())
        {
            await using var rootDb = CreateContext(root);
            rootDb.Tenants.AddRange(tenantA, tenantB);
            await rootDb.SaveChangesAsync();
        }

        var category = new Category { TenantId = tenantB.Id, Name = "Private category", Slug = "private-category" };
        var product = new Product { TenantId = tenantB.Id, Name = "Private cake", Slug = "private-cake", BasePrice = 100m };
        using (var scopeB = new TenantContext())
        {
            scopeB.Set("catalog-b.local", tenantB.Id);
            await using var dbB = CreateContext(scopeB);
            dbB.Categories.Add(category);
            dbB.Products.Add(product);
            dbB.ProductCategories.Add(new ProductCategory { TenantId = tenantB.Id, ProductId = product.Id, CategoryId = category.Id });
            dbB.ProductImages.Add(new ProductImage { TenantId = tenantB.Id, ProductId = product.Id,
                ThumbUrl = "/thumb.webp", MediumUrl = "/medium.webp", LargeUrl = "/large.webp", StorageKey = "test-key" });
            await dbB.SaveChangesAsync();
        }

        using var scopeA = new TenantContext();
        scopeA.Set("catalog-a.local", tenantA.Id);
        await using var dbA = CreateContext(scopeA);
        Assert.Empty(await dbA.Categories.ToListAsync());
        Assert.Empty(await dbA.Products.ToListAsync());
        Assert.Empty(await dbA.ProductImages.ToListAsync());
        Assert.Empty(await dbA.ProductCategories.ToListAsync());
        dbA.Categories.Add(new Category { TenantId = tenantB.Id, Name = "Forged", Slug = "forged" });
        await Assert.ThrowsAsync<InvalidOperationException>(() => dbA.SaveChangesAsync());
    }

    [Fact]
    public async Task BusinessSetupReadsAndWritesAreTenantScoped()
    {
        var tenantA = new Tenant { Name = "Branch Tenant A", Slug = "branch-a" };
        var tenantB = new Tenant { Name = "Branch Tenant B", Slug = "branch-b" };
        using (var root = new TenantContext())
        {
            await using var rootDb = CreateContext(root);
            rootDb.Tenants.AddRange(tenantA, tenantB);
            await rootDb.SaveChangesAsync();
        }

        var foreignBranch = new Branch { TenantId = tenantB.Id, Name = "Foreign", Code = "foreign" };
        using (var scopeB = new TenantContext())
        {
            scopeB.Set("branch-b.local", tenantB.Id);
            await using var dbB = CreateContext(scopeB);
            dbB.Branches.Add(foreignBranch);
            dbB.DeliveryZones.Add(new DeliveryZone { Name = "Foreign zone", Code = "foreign-zone" });
            dbB.Brands.Add(new Brand { Name = "Foreign brand", Slug = "foreign-brand" });
            await dbB.SaveChangesAsync();
        }

        using var scopeA = new TenantContext();
        scopeA.Set("branch-a.local", tenantA.Id);
        await using var dbA = CreateContext(scopeA);
        Assert.Empty(await dbA.Branches.ToListAsync());
        Assert.Empty(await dbA.DeliveryZones.ToListAsync());
        Assert.Empty(await dbA.Brands.ToListAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            dbA.Branches.Add(new Branch { TenantId = tenantB.Id, Name = "Forged", Code = "forged" });
            await dbA.SaveChangesAsync();
        });
    }

    [Fact]
    public async Task TenantQueriesAndStoreConfigDoNotExposeOtherTenantDataById()
    {
        var (tenantA, tenantB, settingA, settingB) = await SeedOverlappingTenantDataAsync();

        using (var contextA = new TenantContext())
        {
            contextA.Set("cakesandcream.local", tenantA.Id);
            await using var dbA = CreateContext(contextA);
            var visible = await dbA.TenantSettings.AsNoTracking().ToListAsync();
            Assert.Single(visible);
            Assert.Equal("Tenant A storefront", visible[0].Value);

            var guessedForeignId = await dbA.TenantSettings.AsNoTracking()
                .SingleOrDefaultAsync(setting => setting.Id == settingB.Id);
            Assert.Null(guessedForeignId);

            var service = new StoreConfigService(dbA, contextA);
            var controller = new StoreConfigController(service);
            var response = Assert.IsType<OkObjectResult>(await controller.Get(CancellationToken.None));
            var config = Assert.IsType<StoreConfigDto>(response.Value);
            Assert.Equal(tenantA.Id, config.TenantId);
            Assert.Equal("Cakes & Cream", config.TenantName);
            Assert.Equal("#8B2942", config.Theme.PrimaryColor);
            Assert.Equal("Tenant A storefront", config.Settings["StorefrontName"]);
            Assert.DoesNotContain("Tenant B", config.Settings.Values);
        }

        using (var contextB = new TenantContext())
        {
            contextB.Set("sugarbloom.local", tenantB.Id);
            await using var dbB = CreateContext(contextB);
            var service = new StoreConfigService(dbB, contextB);
            var controller = new StoreConfigController(service);
            var response = Assert.IsType<OkObjectResult>(await controller.Get(CancellationToken.None));
            var config = Assert.IsType<StoreConfigDto>(response.Value);
            Assert.Equal(tenantB.Id, config.TenantId);
            Assert.Equal("Sugar Bloom", config.TenantName);
            Assert.Equal("#6A4C93", config.Theme.PrimaryColor);
            Assert.Equal("Tenant B storefront", config.Settings["StorefrontName"]);
            Assert.NotEqual(settingA.Id, settingB.Id);
        }
    }

    [Fact]
    public async Task SaveChangesStampsTenantAndRejectsForeignTenantWrites()
    {
        var tenantA = new Tenant { Name = "Tenant A", Slug = "tenant-a" };
        var tenantB = new Tenant { Name = "Tenant B", Slug = "tenant-b" };
        using (var rootContext = new TenantContext())
        {
            await using var db = CreateContext(rootContext);
            db.Tenants.AddRange(tenantA, tenantB);
            await db.SaveChangesAsync();
        }

        using var contextA = new TenantContext();
        contextA.Set("tenant-a.local", tenantA.Id);
        await using var dbA = CreateContext(contextA);
        var stamped = new TenantSetting { Key = "stamped", Value = "yes" };
        dbA.TenantSettings.Add(stamped);
        await dbA.SaveChangesAsync();
        Assert.Equal(tenantA.Id, stamped.TenantId);
        Assert.Equal("integration-test-user", stamped.CreatedBy);

        dbA.TenantSettings.Add(new TenantSetting { TenantId = tenantB.Id, Key = "forged", Value = "no" });
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => dbA.SaveChangesAsync());
        Assert.Contains("does not match the current tenant", exception.Message);
    }

    [Fact]
    public async Task StoreConfigReturnsNotFoundWhenRequestHasNoResolvedTenant()
    {
        using var context = new TenantContext();
        await using var db = CreateContext(context);
        var controller = new StoreConfigController(new StoreConfigService(db, context));

        Assert.IsType<NotFoundObjectResult>(await controller.Get(CancellationToken.None));
    }

    [Fact]
    public async Task DomainResolutionUsesCacheAndCanBeInvalidated()
    {
        var tenant = new Tenant { Name = "Cache Cake", Slug = "cache-cake" };
        using (var tenantScope = new TenantContext())
        {
            await using var db = CreateContext(tenantScope);
            db.Tenants.Add(tenant);
            await db.SaveChangesAsync();
            tenantScope.Set("cache.local", tenant.Id);
            db.TenantDomains.Add(new TenantDomain { Host = "cache.local", IsVerified = true, IsPrimary = true });
            await db.SaveChangesAsync();
        }

        using var rootScope = new TenantContext();
        await using var rootDb = CreateContext(rootScope);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var resolver = new TenantDomainResolver(rootDb, cache);
        Assert.Equal(tenant.Id, await resolver.ResolveAsync("cache.local", CancellationToken.None));

        using (var tenantScope = new TenantContext())
        {
            tenantScope.Set("cache.local", tenant.Id);
            await using var db = CreateContext(tenantScope);
            var domain = await db.TenantDomains.SingleAsync();
            domain.IsVerified = false;
            await db.SaveChangesAsync();
        }

        Assert.Equal(tenant.Id, await resolver.ResolveAsync("cache.local", CancellationToken.None));
        resolver.Invalidate("cache.local");
        Assert.Null(await resolver.ResolveAsync("cache.local", CancellationToken.None));
    }

    private async Task<(Tenant TenantA, Tenant TenantB, TenantSetting SettingA, TenantSetting SettingB)> SeedOverlappingTenantDataAsync()
    {
        var tenantA = new Tenant { Name = "Cakes & Cream", Slug = "cakes-cream" };
        var tenantB = new Tenant { Name = "Sugar Bloom", Slug = "sugar-bloom" };
        using (var root = new TenantContext())
        {
            await using var db = CreateContext(root);
            db.Tenants.AddRange(tenantA, tenantB);
            await db.SaveChangesAsync();
        }

        var settingA = new TenantSetting { Key = "StorefrontName", Value = "Tenant A storefront" };
        using (var contextA = new TenantContext())
        {
            contextA.Set("cakesandcream.local", tenantA.Id);
            await using var db = CreateContext(contextA);
            db.TenantSettings.Add(settingA);
            db.TenantThemes.Add(new TenantTheme { PrimaryColor = "#8B2942", SecondaryColor = "#F7E8E5" });
            await db.SaveChangesAsync();
        }

        var settingB = new TenantSetting { Key = "StorefrontName", Value = "Tenant B storefront" };
        using (var contextB = new TenantContext())
        {
            contextB.Set("sugarbloom.local", tenantB.Id);
            await using var db = CreateContext(contextB);
            db.TenantSettings.Add(settingB);
            db.TenantThemes.Add(new TenantTheme { PrimaryColor = "#6A4C93", SecondaryColor = "#EFE8F7" });
            await db.SaveChangesAsync();
        }

        return (tenantA, tenantB, settingA, settingB);
    }

    private AppDbContext CreateContext(ITenantProvider tenantProvider)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(_databaseName)
            .Options;
        return new AppDbContext(options, tenantProvider, new TestCurrentUser());
    }

    private sealed class TestCurrentUser : ICurrentUser
    {
        public string? UserId => "integration-test-user";
    }
}
