using System.Diagnostics;
using CakeShop.Application.Storefront;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Storefront;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.IntegrationTests.Storefront;

public sealed class StorefrontCatalogTests
{
    [Fact]
    public async Task ProductFiltersCombineCategoryPriceSearchBrandAndBranchAvailability()
    {
        using var tenant = NewTenant();
        await using var db = Context(tenant);
        var categoryA = new Category { Name = "Cakes", Slug = "cakes" };
        var categoryB = new Category { Name = "Celebration", Slug = "celebration" };
        var branch = new Branch { Name = "Ikeja", Code = "IKEJA" };
        var brand = new Brand { Name = "House", Slug = "house" };
        db.AddRange(categoryA, categoryB, branch, brand);
        await db.SaveChangesAsync();
        var included = new Product { Name = "Chocolate celebration cake", Slug = "chocolate-celebration", BasePrice = 18000m, BrandId = brand.Id };
        var wrongPrice = new Product { Name = "Vanilla celebration cake", Slug = "vanilla-celebration", BasePrice = 6000m, BrandId = brand.Id };
        var wrongBranch = new Product { Name = "Chocolate party cake", Slug = "chocolate-party", BasePrice = 19000m, BrandId = brand.Id };
        var inactive = new Product { Name = "Chocolate old cake", Slug = "chocolate-old", BasePrice = 18000m, BrandId = brand.Id, IsActive = false };
        db.AddRange(included, wrongPrice, wrongBranch, inactive);
        await db.SaveChangesAsync();
        db.ProductCategories.AddRange(
            new ProductCategory { ProductId = included.Id, CategoryId = categoryA.Id },
            new ProductCategory { ProductId = wrongPrice.Id, CategoryId = categoryB.Id },
            new ProductCategory { ProductId = wrongBranch.Id, CategoryId = categoryA.Id },
            new ProductCategory { ProductId = inactive.Id, CategoryId = categoryA.Id });
        db.BranchProducts.AddRange(
            new BranchProduct { BranchId = branch.Id, ProductId = included.Id, IsAvailable = true, PriceOverride = 20000m },
            new BranchProduct { BranchId = branch.Id, ProductId = wrongPrice.Id, IsAvailable = true },
            new BranchProduct { BranchId = branch.Id, ProductId = wrongBranch.Id, IsAvailable = false },
            new BranchProduct { BranchId = branch.Id, ProductId = inactive.Id, IsAvailable = true });
        db.ProductImages.Add(new ProductImage { ProductId = included.Id, ThumbUrl = "thumb.webp", MediumUrl = "medium.webp", LargeUrl = "large.webp", StorageKey = "key", IsPrimary = true });
        await db.SaveChangesAsync();

        var page = await new StorefrontCatalogService(db).GetProductsAsync(new StoreProductQuery(
            Categories: $"{categoryA.Id},{categoryB.Id}", MinPrice: 19000m, MaxPrice: 21000m,
            Search: "chocolate", Page: 1, PageSize: 10, BranchId: branch.Id, BrandId: brand.Id, Sort: "price-desc"), CancellationToken.None);

        var product = Assert.Single(page.Items);
        Assert.Equal(included.Id, product.Id);
        Assert.Equal(20000m, product.Price);
        Assert.Equal(1, page.Total);
        Assert.Equal("thumb.webp", product.PrimaryImageUrl);
    }

    [Fact]
    public async Task ProductCatalogQueryHandlesTenThousandRowsWithinRegressionBudget()
    {
        using var tenant = NewTenant();
        await using var db = Context(tenant);
        var products = Enumerable.Range(0, 10_000).Select(i => new Product
        {
            Name = $"Chocolate cake {i:D5}", Slug = $"chocolate-cake-{i:D5}", BasePrice = 1000m + i,
            IsActive = i % 10 != 0
        }).ToArray();
        db.Products.AddRange(products);
        await db.SaveChangesAsync();

        var timer = Stopwatch.StartNew();
        var page = await new StorefrontCatalogService(db).GetProductsAsync(new StoreProductQuery(
            MinPrice: 5000m, MaxPrice: 8000m, Search: "chocolate", Sort: "price", Page: 4, PageSize: 25), CancellationToken.None);
        timer.Stop();

        Assert.Equal(2700, page.Total);
        Assert.Equal(25, page.Items.Count);
        Assert.True(timer.Elapsed < TimeSpan.FromSeconds(10), $"10k product query took {timer.Elapsed}.");
    }

    [Fact]
    public async Task DeliveryOptionsRequireFulfilmentZoneAndAvailabilityForEveryProduct()
    {
        using var tenant = NewTenant();
        await using var db = Context(tenant);
        var pickupOnly = new Branch { Name = "Pickup only", Code = "PICKUP", AcceptsPickup = true, AcceptsDelivery = false };
        var eligible = new Branch { Name = "Eligible", Code = "ELIGIBLE", AcceptsDelivery = true };
        var partial = new Branch { Name = "Partial", Code = "PARTIAL", AcceptsDelivery = true };
        var zone = new DeliveryZone { Name = "Ikeja", Code = "IKEJA", Fee = 1500m, MinOrder = 5000m, AreasJson = "[\"Ikeja\"]" };
        var cakeA = new Product { Name = "Cake A", Slug = "cake-a", BasePrice = 10000m };
        var cakeB = new Product { Name = "Cake B", Slug = "cake-b", BasePrice = 12000m };
        db.AddRange(pickupOnly, eligible, partial, zone, cakeA, cakeB);
        await db.SaveChangesAsync();
        db.BranchDeliveryZones.AddRange(
            new BranchDeliveryZone { BranchId = eligible.Id, DeliveryZoneId = zone.Id },
            new BranchDeliveryZone { BranchId = partial.Id, DeliveryZoneId = zone.Id });
        db.BranchProducts.AddRange(
            new BranchProduct { BranchId = eligible.Id, ProductId = cakeA.Id, IsAvailable = true },
            new BranchProduct { BranchId = eligible.Id, ProductId = cakeB.Id, IsAvailable = true },
            new BranchProduct { BranchId = partial.Id, ProductId = cakeA.Id, IsAvailable = true });
        await db.SaveChangesAsync();

        var branchService = new StorefrontBranchService(db);
        var options = await branchService.GetOptionsAsync(new StoreBranchOptionsQuery(
            "delivery", $"{cakeA.Id},{cakeB.Id}", Address: "12 Allen Avenue, Ikeja"), CancellationToken.None);
        var result = Assert.Single(options);
        Assert.Equal(eligible.Id, result.Id);

        var quote = await new StorefrontDeliveryService(branchService).QuoteAsync(
            new StoreDeliveryQuoteRequest("12 Allen Avenue", "Ikeja", null, [cakeA.Id, cakeB.Id], 4000m), CancellationToken.None);
        Assert.True(quote.IsSuccess);
        Assert.Equal(1500m, quote.Value!.Fee);
        Assert.False(quote.Value.MeetsMinimumOrder);
        Assert.Single(quote.Value.EligibleBranches);
    }

    [Fact]
    public async Task ProductDetailsExposeOptionsAndPriceQuoteUsesBranchOverrideAndAddOns()
    {
        using var tenant = NewTenant();
        await using var db = Context(tenant);
        var branch = new Branch { Name = "Ikeja", Code = "IKEJA" };
        var product = new Product { Name = "Celebration cake", Slug = "celebration-cake", BasePrice = 10000m, LeadTimeHours = 24 };
        var group = new OptionGroup { ProductId = product.Id, Kind = OptionGroupKind.Variety, Name = "Flavour",
            SelectionType = OptionSelectionType.SingleSelect, DisplayStyle = OptionDisplayStyle.Chips, IsRequired = true };
        var value = new OptionValue { OptionGroupId = group.Id, Label = "Chocolate", PriceDelta = 1500m, ProductionUnitsDelta = 1 };
        var addOn = new AddOn { Name = "Candles", Price = 500m };
        db.AddRange(branch, product, group, value, addOn);
        db.BranchProducts.Add(new BranchProduct { BranchId = branch.Id, ProductId = product.Id, IsAvailable = true, PriceOverride = 12000m });
        db.ProductAddOns.Add(new ProductAddOn { ProductId = product.Id, AddOnId = addOn.Id, IsAvailable = true });
        await db.SaveChangesAsync();
        var service = new StorefrontCatalogService(db);

        var detail = await service.GetProductAsync(product.Slug, CancellationToken.None);
        Assert.NotNull(detail);
        Assert.Equal(24, detail.LeadTimeHours);
        Assert.Equal("Chocolate", Assert.Single(Assert.Single(detail.OptionGroups).Values).Label);
        Assert.Equal("Candles", Assert.Single(detail.AddOns).Name);

        var missing = await service.QuoteAsync(product.Slug,
            new StorePriceQuoteRequest(branch.Id, [], []), CancellationToken.None);
        Assert.Equal("OPTION_REQUIRED", missing.ErrorCode);
        var quote = await service.QuoteAsync(product.Slug,
            new StorePriceQuoteRequest(branch.Id, [value.Id], [addOn.Id]), CancellationToken.None);
        Assert.True(quote.IsSuccess);
        Assert.Equal(14000m, quote.Value!.Total);
        Assert.Equal(2, quote.Value.ProductionUnits);
    }

    private static TenantContext NewTenant()
    {
        var context = new TenantContext();
        context.Set("storefront.local", Guid.NewGuid());
        return context;
    }

    private static AppDbContext Context(TenantContext tenant) => new(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"storefront-{Guid.NewGuid():N}").Options,
        tenant, new TestCurrentUser());

    private sealed class TestCurrentUser : CakeShop.Application.Abstractions.ICurrentUser
    {
        public string? UserId => null;
    }
}
