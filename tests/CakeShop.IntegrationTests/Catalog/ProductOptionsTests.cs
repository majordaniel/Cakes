using System.Security.Claims;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Catalog;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure.Catalog;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.IntegrationTests.Catalog;

public sealed class ProductOptionsTests
{
    [Fact]
    public async Task PricingUsesBranchOverrideAndRequiresEachRequiredOptionGroup()
    {
        var f = await Fixture.CreateAsync();
        var service = f.Pricing();
        var missing = await service.CalculateAsync(f.Product.Id, new(f.BranchA.Id, [], []), CancellationToken.None);
        Assert.False(missing.IsSuccess);
        Assert.Equal("OPTION_REQUIRED", missing.ErrorCode);

        var quote = await service.CalculateAsync(f.Product.Id, new(f.BranchA.Id, [f.Value.Id], []), CancellationToken.None);
        Assert.True(quote.IsSuccess);
        Assert.Equal(1200m, quote.Value!.BasePrice);
        Assert.Equal(150m, quote.Value.OptionTotal);
        Assert.Equal(1350m, quote.Value.TotalPrice);
    }

    [Fact]
    public async Task ProductAndRestrictedOptionCanBeUnavailableAtSpecificBranch()
    {
        var f = await Fixture.CreateAsync();
        f.BranchProductB.IsAvailable = false;
        await f.Db.SaveChangesAsync();
        var unavailableProduct = await f.Pricing().CalculateAsync(f.Product.Id, new(f.BranchB.Id, [f.Value.Id], []), CancellationToken.None);
        Assert.Equal("PRODUCT_UNAVAILABLE_AT_BRANCH", unavailableProduct.ErrorCode);

        f.BranchProductB.IsAvailable = true;
        f.Db.OptionValueBranches.Add(new OptionValueBranch { OptionValueId = f.Value.Id, BranchId = f.BranchA.Id });
        await f.Db.SaveChangesAsync();
        var unavailableOption = await f.Pricing().CalculateAsync(f.Product.Id, new(f.BranchB.Id, [f.Value.Id], []), CancellationToken.None);
        Assert.Equal("OPTION_UNAVAILABLE_AT_BRANCH", unavailableOption.ErrorCode);
    }

    [Fact]
    public async Task SelectedAddOnAndAbsolutePriceAreAppliedToBranchStartingPrice()
    {
        var f = await Fixture.CreateAsync();
        f.Value.AbsolutePrice = 2000m;
        f.Value.PriceDelta = null;
        var addon = new AddOn { Name = "Candle", Price = 75m };
        f.Db.AddOns.Add(addon);
        f.Db.ProductAddOns.Add(new ProductAddOn { ProductId = f.Product.Id, AddOnId = addon.Id, PriceOverride = 50m, IsAvailable = true });
        await f.Db.SaveChangesAsync();
        var quote = await f.Pricing().CalculateAsync(f.Product.Id, new(f.BranchA.Id, [f.Value.Id], [addon.Id]), CancellationToken.None);
        Assert.True(quote.IsSuccess);
        Assert.Equal(2000m, quote.Value!.BasePrice);
        Assert.Equal(50m, quote.Value.AddOnTotal);
        Assert.Equal(2050m, quote.Value.TotalPrice);
    }

    [Fact]
    public async Task EveryNewTenantOwnedOptionEntityHasGlobalTenantFilter()
    {
        var f = await Fixture.CreateAsync();
        foreach (var type in new[] { typeof(OptionGroup), typeof(OptionValue), typeof(OptionValueBranch), typeof(AddOn), typeof(ProductAddOn), typeof(BranchProduct) })
        {
            var entityType = f.Db.Model.FindEntityType(type)!;
            Assert.NotNull(entityType.GetQueryFilter());
            Assert.Contains("TenantId", entityType.GetQueryFilter()!.ToString());
        }
    }

    private sealed class Fixture
    {
        private Fixture(AppDbContext db, Guid tenantId, Product product, Branch branchA, Branch branchB,
            BranchProduct branchProductB, OptionValue value, Guid userId)
        { Db = db; TenantId = tenantId; Product = product; BranchA = branchA; BranchB = branchB; BranchProductB = branchProductB; Value = value; UserId = userId; }
        public AppDbContext Db { get; }
        public Guid TenantId { get; }
        public Product Product { get; }
        public Branch BranchA { get; }
        public Branch BranchB { get; }
        public BranchProduct BranchProductB { get; }
        public OptionValue Value { get; }
        public Guid UserId { get; }

        public PricingService Pricing()
        {
            var user = new TestCurrentUser(UserId.ToString());
            var identity = new ClaimsIdentity(new[] { new Claim("permission", "branches.view-all") }, "test");
            var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) } };
            return new PricingService(Db, new BranchScope(Db, user, accessor));
        }

        public static async Task<Fixture> CreateAsync()
        {
            var tenantId = Guid.NewGuid();
            var tenant = new TenantContext(); tenant.Set("options.local", tenantId);
            var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"options-{Guid.NewGuid():N}").Options;
            var db = new AppDbContext(options, tenant, new TestCurrentUser(null));
            var product = new Product { Name = "Cake", Slug = "cake", BasePrice = 1000m, ProductionUnits = 1, IsActive = true };
            var a = new Branch { Name = "A", Code = "A" };
            var b = new Branch { Name = "B", Code = "B" };
            db.AddRange(product, a, b); await db.SaveChangesAsync();
            var group = new OptionGroup { ProductId = product.Id, Name = "Size", Kind = OptionGroupKind.Size,
                SelectionType = OptionSelectionType.SingleSelect, DisplayStyle = OptionDisplayStyle.Chips, IsRequired = true };
            var value = new OptionValue { OptionGroupId = group.Id, Label = "Large", PriceDelta = 150m };
            var branchProductA = new BranchProduct { ProductId = product.Id, BranchId = a.Id, IsAvailable = true, PriceOverride = 1200m };
            var branchProductB = new BranchProduct { ProductId = product.Id, BranchId = b.Id, IsAvailable = true };
            db.AddRange(group, value, branchProductA, branchProductB); await db.SaveChangesAsync();
            return new Fixture(db, tenantId, product, a, b, branchProductB, value, Guid.NewGuid());
        }
    }

    private sealed class TestCurrentUser(string? userId) : ICurrentUser { public string? UserId => userId; }
}
