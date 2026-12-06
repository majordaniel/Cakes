using CakeShop.Application.Abstractions;
using CakeShop.Application.Promotions;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Promotions;
using CakeShop.Infrastructure.Tenancy;
using CakeShop.Infrastructure.Storefront;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.IntegrationTests.Promotions;

public sealed class PromotionServiceTests
{
    [Fact]
    public async Task PercentageFixedAndFreeDeliveryRulesCalculateAndCapDiscount()
    {
        var f = await Fixture.CreateAsync();
        var percentage = f.Coupon("TENPCT", "Percentage", 20m, maximum: 100m);
        var fixedCoupon = f.Coupon("FIXED", "Fixed", 250m);
        var delivery = f.Coupon("SHIP", "FreeDelivery", 0m);
        f.Db.AddRange(percentage, fixedCoupon, delivery); await f.Db.SaveChangesAsync();

        var pct = await f.Service.EvaluateAsync(percentage.Code, null, null, f.Branch.Id, "pickup", 1000m, 0m, [new(f.Product.Id, 1000m)], default);
        var fixedResult = await f.Service.EvaluateAsync(fixedCoupon.Code, null, null, f.Branch.Id, "pickup", 1000m, 0m, [new(f.Product.Id, 1000m)], default);
        var shipping = await f.Service.EvaluateAsync(delivery.Code, null, null, f.Branch.Id, "delivery", 1000m, 500m, [new(f.Product.Id, 1000m)], default);
        var pickup = await f.Service.EvaluateAsync(delivery.Code, null, null, f.Branch.Id, "pickup", 1000m, 0m, [new(f.Product.Id, 1000m)], default);

        Assert.Equal(100m, pct.DiscountAmount);
        Assert.Equal(250m, fixedResult.DiscountAmount);
        Assert.True(shipping.FreeDelivery); Assert.Equal(500m, shipping.DiscountAmount);
        Assert.False(pickup.IsValid); Assert.Equal("COUPON_DELIVERY_ONLY", pickup.Code);
    }

    [Fact]
    public async Task ValidityMinimumAndUsageLimitsRejectAtTheirBoundaries()
    {
        var f = await Fixture.CreateAsync();
        var coupon = f.Coupon("LIMITED", "Fixed", 100m, minimum: 500m, globalLimit: 1, customerLimit: 1);
        f.Db.Coupons.Add(coupon); await f.Db.SaveChangesAsync();
        var belowMinimum = await f.Service.EvaluateAsync(coupon.Code, null, f.Customer.Id, f.Branch.Id, "pickup", 499.99m, 0m, [new(f.Product.Id, 499.99m)], default);
        Assert.Equal("COUPON_MINIMUM_NOT_MET", belowMinimum.Code);
        var first = await f.Service.EvaluateAsync(coupon.Code, null, f.Customer.Id, f.Branch.Id, "pickup", 500m, 0m, [new(f.Product.Id, 500m)], default);
        Assert.True(first.IsValid);
        coupon.GlobalRedemptionCount = 1; await f.Db.SaveChangesAsync();
        Assert.Equal("COUPON_GLOBAL_LIMIT", (await f.Service.EvaluateAsync(coupon.Code, null, null, f.Branch.Id, "pickup", 500m, 0m, [new(f.Product.Id, 500m)], default)).Code);

        coupon.GlobalRedemptionCount = 0; coupon.GlobalUsageLimit = null; f.Db.CouponRedemptions.Add(new CouponRedemption { CouponId = coupon.Id, CustomerId = f.Customer.Id,
            OrderId = Guid.NewGuid(), CodeSnapshot = coupon.Code, DiscountAmount = 100m }); await f.Db.SaveChangesAsync();
        Assert.Equal("COUPON_CUSTOMER_LIMIT", (await f.Service.EvaluateAsync(coupon.Code, null, f.Customer.Id, f.Branch.Id, "pickup", 500m, 0m, [new(f.Product.Id, 500m)], default)).Code);

        coupon.StartsAtUtc = DateTime.UtcNow.AddDays(-3); coupon.EndsAtUtc = DateTime.UtcNow.AddDays(-1); await f.Db.SaveChangesAsync();
        Assert.Equal("COUPON_OUTSIDE_VALIDITY", (await f.Service.EvaluateAsync(coupon.Code, null, null, f.Branch.Id, "pickup", 500m, 0m, [new(f.Product.Id, 500m)], default)).Code);
    }

    [Fact]
    public async Task ProductCategoryAndBranchScopesRestrictEligibleLines()
    {
        var f = await Fixture.CreateAsync();
        var other = new Product { Name = "Other", Slug = "other", BasePrice = 500m };
        var outside = new Product { Name = "Outside", Slug = "outside", BasePrice = 100m };
        var category = new Category { Name = "Celebration", Slug = "celebration" };
        var otherBranch = new Branch { Name = "West", Code = "WEST" };
        var coupon = f.Coupon("SCOPED", "Percentage", 50m);
        f.Db.AddRange(other, outside, category, otherBranch, coupon);
        f.Db.ProductCategories.Add(new ProductCategory { ProductId = f.Product.Id, CategoryId = category.Id });
        f.Db.CouponScopes.AddRange(new CouponScope { CouponId = coupon.Id, ScopeType = "Category", ScopeId = category.Id },
            new CouponScope { CouponId = coupon.Id, ScopeType = "Product", ScopeId = other.Id },
            new CouponScope { CouponId = coupon.Id, ScopeType = "Branch", ScopeId = f.Branch.Id });
        await f.Db.SaveChangesAsync();
        var valid = await f.Service.EvaluateAsync(coupon.Code, null, null, f.Branch.Id, "pickup", 1500m, 0m,
            [new(f.Product.Id, 1000m), new(other.Id, 500m)], default);
        var wrongBranch = await f.Service.EvaluateAsync(coupon.Code, null, null, otherBranch.Id, "pickup", 1000m, 0m, [new(f.Product.Id, 1000m)], default);
        var wrongProduct = await f.Service.EvaluateAsync(coupon.Code, null, null, f.Branch.Id, "pickup", 100m, 0m, [new(outside.Id, 100m)], default);
        Assert.Equal(750m, valid.DiscountAmount);
        Assert.Equal("COUPON_BRANCH_SCOPE", wrongBranch.Code);
        Assert.Equal("COUPON_PRODUCT_SCOPE", wrongProduct.Code);
    }

    [Fact]
    public async Task AutoApplyCouponIsRevalidatedAndCanBeRemovedFromCart()
    {
        var f = await Fixture.CreateAsync();
        var coupon = f.Coupon("AUTO10", "Percentage", 10m);
        coupon.IsAutoApply = true; coupon.BannerText = "A welcome discount";
        f.Db.Coupons.Add(coupon);
        await f.Db.SaveChangesAsync();
        var cartService = new CartService(f.Db, new StorefrontCatalogService(f.Db), new StorefrontBranchService(f.Db), f.Service);
        var token = Convert.ToBase64String(Guid.NewGuid().ToByteArray()) + Convert.ToBase64String(Guid.NewGuid().ToByteArray());
        var added = await cartService.AddItemAsync(null, token, new(f.Branch.Id, "pickup", null, null, f.Product.Id, [], [], null, null, 1), default);

        Assert.True(added.IsSuccess, added.ErrorMessage);
        Assert.Equal(coupon.Code, added.Value!.CouponCode);
        Assert.Equal("A welcome discount", added.Value.CouponBannerText);
        Assert.Equal(100m, added.Value.DiscountTotal);
        var removed = await cartService.RemoveCouponAsync(null, token, default);
        var reloaded = await cartService.GetAsync(null, token, default);
        Assert.Null(removed.Value!.CouponCode);
        Assert.Null(reloaded.Value!.CouponCode);
    }

    [Fact]
    public async Task CouponLookupAndRedemptionAreTenantIsolated()
    {
        var f = await Fixture.CreateAsync(); var coupon = f.Coupon("TENANT", "Fixed", 50m);
        f.Db.Coupons.Add(coupon); await f.Db.SaveChangesAsync();
        f.Tenant.Set("other.local", Guid.NewGuid());
        var otherTenant = await f.Service.EvaluateAsync("TENANT", null, null, f.Branch.Id, "pickup", 500m, 0m, [new(f.Product.Id, 500m)], default);
        Assert.Equal("COUPON_NOT_FOUND", otherTenant.Code);
        Assert.Empty(await f.Db.CouponRedemptions.ToListAsync());
    }

    private sealed class Fixture
    {
        private Fixture(TenantContext tenant, AppDbContext db, Product product, Branch branch, Customer customer)
        { Tenant = tenant; Db = db; Product = product; Branch = branch; Customer = customer; Service = new PromotionService(db); }
        public TenantContext Tenant { get; }
        public AppDbContext Db { get; }
        public PromotionService Service { get; }
        public Product Product { get; }
        public Branch Branch { get; }
        public Customer Customer { get; }
        public Coupon Coupon(string code, string type, decimal value, decimal? maximum = null, decimal minimum = 0m,
            int? globalLimit = null, int? customerLimit = null) => new() { Code = code, Name = code, Type = type, Value = value,
            MaximumDiscount = maximum, MinimumOrder = minimum, StartsAtUtc = DateTime.UtcNow.AddDays(-1), EndsAtUtc = DateTime.UtcNow.AddDays(1),
            GlobalUsageLimit = globalLimit, PerCustomerUsageLimit = customerLimit };

        public static async Task<Fixture> CreateAsync()
        {
            var tenantId = Guid.NewGuid(); var tenant = new TenantContext(); tenant.Set("promo.local", tenantId);
            var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"promo-{Guid.NewGuid():N}").Options, tenant, new TestUser());
            var product = new Product { Name = "Cake", Slug = "cake", BasePrice = 1000m };
            var branch = new Branch { Name = "Central", Code = "CENTRAL" };
            var customer = new Customer { Name = "Buyer", Email = "buyer@example.test" };
            db.AddRange(new Tenant { Id = tenantId, Name = "Promotions", Slug = "promotions" }, product, branch, customer);
            db.BranchProducts.Add(new BranchProduct { BranchId = branch.Id, ProductId = product.Id, IsAvailable = true });
            await db.SaveChangesAsync(); return new(tenant, db, product, branch, customer);
        }
    }

    private sealed class TestUser : ICurrentUser { public string? UserId => null; }
}
