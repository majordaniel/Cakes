using CakeShop.Application.Abstractions;
using CakeShop.Application.Storefront;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Storefront;
using CakeShop.Infrastructure.Tenancy;
using CakeShop.Infrastructure.Promotions;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.IntegrationTests.Storefront;

public sealed class CartTests
{
    [Fact]
    public async Task VisitorCouponSurvivesSignInCartMergeAndIsRevalidatedForCustomer()
    {
        var fixture = await Fixture.CreateAsync();
        var coupon = new Coupon { Code = "JOIN10", Name = "Join offer", Type = "Percentage", Value = 10m,
            StartsAtUtc = DateTime.UtcNow.AddDays(-1), EndsAtUtc = DateTime.UtcNow.AddDays(1), PerCustomerUsageLimit = 1 };
        fixture.Db.Coupons.Add(coupon); await fixture.Db.SaveChangesAsync();
        var token = Fixture.Token();
        Assert.True((await fixture.Service.AddItemAsync(null, token, fixture.AddRequest(fixture.Branches[0]), default)).IsSuccess);
        Assert.True((await fixture.Service.ApplyCouponAsync(null, token, coupon.Code, default)).IsSuccess);

        var merged = await fixture.Service.MergeAsync(fixture.Customer.Id, token, null, default);

        Assert.True(merged.IsSuccess, merged.ErrorMessage);
        Assert.Equal(coupon.Code, merged.Value!.CouponCode);
        Assert.Equal(100m, merged.Value.DiscountTotal);
        Assert.Equal(fixture.Customer.Id, (await fixture.Db.Carts.SingleAsync()).CustomerId);
    }

    [Fact]
    public async Task MergeCombinesMatchingVisitorAndCustomerItems()
    {
        var fixture = await Fixture.CreateAsync();
        var visitorToken = Fixture.Token();
        Assert.True((await fixture.Service.AddItemAsync(null, visitorToken, fixture.AddRequest(fixture.Branches[0], quantity: 1), default)).IsSuccess);
        Assert.True((await fixture.Service.AddItemAsync(fixture.Customer.Id, null, fixture.AddRequest(fixture.Branches[0], quantity: 2), default)).IsSuccess);

        var merge = await fixture.Service.MergeAsync(fixture.Customer.Id, visitorToken, null, default);

        Assert.True(merge.IsSuccess);
        var cart = merge.Value!;
        var item = Assert.Single(cart.Items);
        Assert.Equal(3, item.Quantity);
        Assert.Equal(3000m, item.LineTotal);
        Assert.Null(await fixture.Db.Carts.SingleOrDefaultAsync(x => x.VisitorTokenHash == Fixture.Hash(visitorToken)));
    }

    [Fact]
    public async Task MergeReturnsKeepChoiceWhenBranchConflicts()
    {
        var fixture = await Fixture.CreateAsync(branchCount: 2);
        var visitorToken = Fixture.Token();
        await fixture.Service.AddItemAsync(null, visitorToken, fixture.AddRequest(fixture.Branches[0]), default);
        await fixture.Service.AddItemAsync(fixture.Customer.Id, null, fixture.AddRequest(fixture.Branches[1]), default);

        var merge = await fixture.Service.MergeAsync(fixture.Customer.Id, visitorToken, null, default);

        Assert.NotNull(merge.Conflict);
        Assert.Equal(new[] { "visitor", "customer" }, merge.Conflict!.Choices);
        Assert.NotEqual(merge.Conflict.VisitorCart.BranchId, merge.Conflict.CustomerCart.BranchId);
        var kept = await fixture.Service.MergeAsync(fixture.Customer.Id, visitorToken, "visitor", default);
        Assert.True(kept.IsSuccess);
        Assert.Equal(fixture.Branches[0].Id, kept.Value!.BranchId);
        Assert.Contains(kept.Value.Notices, x => x.Code == "VISITOR_CART_KEPT");
    }

    [Fact]
    public async Task ChangingBranchRevalidatesAndNotifiesAboutPriceChange()
    {
        var fixture = await Fixture.CreateAsync(branchCount: 2, branchPrices: [1000m, 1250m]);
        var token = Fixture.Token();
        await fixture.Service.AddItemAsync(null, token, fixture.AddRequest(fixture.Branches[0], quantity: 2), default);

        var updated = await fixture.Service.UpdateContextAsync(null, token,
            new(fixture.Branches[1].Id, "pickup", null, null), default);

        Assert.True(updated.IsSuccess);
        Assert.Contains(updated.Value!.Notices, x => x.Code == "BRANCH_CHANGED");
        var priceNotice = Assert.Single(updated.Value.Notices.Where(x => x.Code == "PRICE_CHANGED"));
        Assert.Equal(1000m, priceNotice.PreviousPrice);
        Assert.Equal(1250m, priceNotice.CurrentPrice);
        var item = Assert.Single(updated.Value.Items);
        Assert.True(item.IsAvailable);
        Assert.Equal(2500m, item.LineTotal);
    }

    [Fact]
    public async Task ChangingFulfilmentReturnsNoticeAndRequiresDeliveryDetails()
    {
        var fixture = await Fixture.CreateAsync();
        var zone = new DeliveryZone { Name = "Central", Code = "CENTRAL", Fee = 1000m };
        fixture.Db.DeliveryZones.Add(zone);
        fixture.Db.BranchDeliveryZones.Add(new BranchDeliveryZone { BranchId = fixture.Branches[0].Id, DeliveryZoneId = zone.Id });
        await fixture.Db.SaveChangesAsync();
        var token = Fixture.Token();
        await fixture.Service.AddItemAsync(null, token, fixture.AddRequest(fixture.Branches[0]), default);

        var missingDetails = await fixture.Service.UpdateContextAsync(null, token,
            new(fixture.Branches[0].Id, "delivery", null, null), default);
        Assert.Equal("DELIVERY_DETAILS_REQUIRED", missingDetails.ErrorCode);

        var updated = await fixture.Service.UpdateContextAsync(null, token,
            new(fixture.Branches[0].Id, "delivery", zone.Id, "12 Example Road"), default);
        Assert.True(updated.IsSuccess);
        Assert.Equal("delivery", updated.Value!.FulfilmentType);
        Assert.Equal(zone.Id, updated.Value.DeliveryZoneId);
        Assert.Contains(updated.Value.Notices, x => x.Code == "FULFILMENT_CHANGED");
    }

    [Fact]
    public async Task CartStoresOptionsAddOnsMessageImageAndQuantityWithValidatedPrice()
    {
        var fixture = await Fixture.CreateAsync();
        fixture.Product.AllowCustomMessage = true;
        fixture.Product.MaxMessageLength = 80;
        fixture.Product.AllowReferenceImage = true;
        var group = new OptionGroup { ProductId = fixture.Product.Id, Kind = CakeShop.Domain.Enums.OptionGroupKind.Variety,
            Name = "Flavour", SelectionType = CakeShop.Domain.Enums.OptionSelectionType.SingleSelect, IsRequired = true };
        var option = new OptionValue { OptionGroupId = group.Id, Label = "Chocolate", PriceDelta = 100m };
        var addon = new AddOn { Name = "Candles", Price = 50m };
        fixture.Db.AddRange(group, option, addon, new ProductAddOn { ProductId = fixture.Product.Id, AddOnId = addon.Id });
        await fixture.Db.SaveChangesAsync();
        var token = Fixture.Token();

        var result = await fixture.Service.AddItemAsync(null, token,
            new(fixture.Branches[0].Id, "pickup", null, null, fixture.Product.Id, [option.Id], [addon.Id],
                "Happy birthday", "/uploads/reference.webp", 2), default);

        Assert.True(result.IsSuccess);
        var item = Assert.Single(result.Value!.Items);
        Assert.Equal(new[] { option.Id }, item.OptionValueIds);
        Assert.Equal(new[] { addon.Id }, item.AddOnIds);
        Assert.Equal("Happy birthday", item.MessageOnCake);
        Assert.Equal("/uploads/reference.webp", item.ReferenceImageUrl);
        Assert.Equal(2, item.Quantity);
        Assert.Equal(1150m, item.UnitPrice);
        Assert.Equal(2300m, item.LineTotal);
    }

    [Fact]
    public async Task CartAndItemsAreIsolatedByTenantQueryFilters()
    {
        var fixture = await Fixture.CreateAsync();
        var token = Fixture.Token();
        var created = await fixture.Service.AddItemAsync(null, token, fixture.AddRequest(fixture.Branches[0]), default);
        Assert.True(created.IsSuccess);
        var tenantAId = fixture.Tenant.TenantId;

        fixture.Tenant.Set("another-store.local", Guid.NewGuid());
        Assert.Empty(await fixture.Db.Carts.ToListAsync());
        Assert.Empty(await fixture.Db.CartItems.ToListAsync());

        fixture.Tenant.Set("store.local", tenantAId);
        Assert.Single(await fixture.Db.Carts.ToListAsync());
        Assert.Single(await fixture.Db.CartItems.ToListAsync());
        Assert.NotEqual(token, (await fixture.Db.Carts.SingleAsync()).VisitorTokenHash);
    }

    private sealed class Fixture
    {
        private Fixture(TenantContext tenant, AppDbContext db, Branch[] branches, Product product, Customer customer)
        {
            Tenant = tenant; Db = db; Branches = branches; Product = product; Customer = customer;
            Service = new CartService(db, new StorefrontCatalogService(db), new StorefrontBranchService(db), new PromotionService(db));
        }

        public TenantContext Tenant { get; }
        public AppDbContext Db { get; }
        public Branch[] Branches { get; }
        public Product Product { get; }
        public Customer Customer { get; }
        public CartService Service { get; }

        public CartItemRequest AddRequest(Branch branch, int quantity = 1) => new(branch.Id, "pickup", null, null,
            Product.Id, [], [], null, null, quantity);

        public static async Task<Fixture> CreateAsync(int branchCount = 1, decimal[]? branchPrices = null)
        {
            var tenantId = Guid.NewGuid();
            var tenant = new TenantContext(); tenant.Set("store.local", tenantId);
            var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"cart-{Guid.NewGuid():N}").Options,
                tenant, new TestCurrentUser());
            var branches = Enumerable.Range(0, branchCount).Select(i => new Branch { Name = $"Branch {i}", Code = $"B{i}" }).ToArray();
            var product = new Product { Name = "Cake", Slug = "cake", BasePrice = 1000m };
            var customer = new Customer { Name = "Buyer", Email = "buyer@example.test" };
            db.AddRange(new Tenant { Id = tenantId, Name = "Store", Slug = "store" }, product, customer);
            db.Branches.AddRange(branches);
            await db.SaveChangesAsync();
            for (var i = 0; i < branches.Length; i++)
                db.BranchProducts.Add(new BranchProduct { BranchId = branches[i].Id, ProductId = product.Id, IsAvailable = true,
                    PriceOverride = branchPrices is not null && i < branchPrices.Length ? branchPrices[i] : null });
            await db.SaveChangesAsync();
            return new(tenant, db, branches, product, customer);
        }

        public static string Token() => Convert.ToBase64String(Guid.NewGuid().ToByteArray()) + Convert.ToBase64String(Guid.NewGuid().ToByteArray());
        public static string Hash(string token) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token)));
    }

    private sealed class TestCurrentUser : ICurrentUser { public string? UserId => null; }
}
