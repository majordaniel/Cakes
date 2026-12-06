using CakeShop.Application.Abstractions;
using CakeShop.Application.Storefront;
using CakeShop.Domain.Common;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Storefront;
using CakeShop.Infrastructure.Tenancy;
using CakeShop.Infrastructure.Promotions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CakeShop.IntegrationTests.Storefront;

public sealed class OrderCreationTests
{
    [Fact]
    public async Task CouponDiscountIsSnapshottedOnOrderInvoiceAndRedemptionOnceOnRetry()
    {
        var fixture = await Fixture.CreateAsync();
        var coupon = new Coupon { Code = "CAKE20", Name = "Cake 20", Type = "Percentage", Value = 20m,
            StartsAtUtc = DateTime.UtcNow.AddDays(-1), EndsAtUtc = DateTime.UtcNow.AddDays(1), PerCustomerUsageLimit = 1 };
        fixture.Db.Coupons.Add(coupon); await fixture.Db.SaveChangesAsync();
        var customer = fixture.Customers[0];
        Assert.True((await fixture.Carts.AddItemAsync(customer.Id, null, fixture.AddRequest(), default)).IsSuccess);
        var applied = await fixture.Carts.ApplyCouponAsync(customer.Id, null, coupon.Code, default);
        Assert.True(applied.IsSuccess, applied.ErrorMessage);
        Assert.Equal(200m, applied.Value!.DiscountTotal);

        var first = await fixture.Orders.CheckoutAsync(customer.Id, null, "promo-checkout", fixture.Request, default);
        var retry = await fixture.Orders.CheckoutAsync(customer.Id, null, "promo-checkout", fixture.Request, default);

        Assert.True(first.IsSuccess, first.ErrorMessage);
        Assert.True(retry.IsSuccess, retry.ErrorMessage);
        Assert.Equal(first.Value!.Id, retry.Value!.Id);
        var order = await fixture.Db.Orders.SingleAsync();
        Assert.Equal(200m, order.DiscountTotal); Assert.Equal(coupon.Code, order.CouponCodeSnapshot);
        Assert.Equal(800m, order.GrandTotal);
        var invoice = await fixture.Db.Invoices.SingleAsync();
        Assert.Equal(200m, invoice.DiscountTotal); Assert.Equal(coupon.Code, invoice.CouponCodeSnapshot);
        Assert.Equal(1, await fixture.Db.CouponRedemptions.CountAsync());
        Assert.Equal(1, coupon.GlobalRedemptionCount);
    }

    [Fact]
    public async Task ConcurrentCheckoutsCannotExceedGlobalCouponLimit()
    {
        var fixture = await Fixture.CreateAsync(customerCount: 2);
        var coupon = new Coupon { Code = "ONCE", Name = "One use", Type = "Fixed", Value = 100m,
            StartsAtUtc = DateTime.UtcNow.AddDays(-1), EndsAtUtc = DateTime.UtcNow.AddDays(1), GlobalUsageLimit = 1 };
        fixture.Db.Coupons.Add(coupon); await fixture.Db.SaveChangesAsync();
        foreach (var customer in fixture.Customers)
        {
            Assert.True((await fixture.Carts.AddItemAsync(customer.Id, null, fixture.AddRequest(), default)).IsSuccess);
            Assert.True((await fixture.Carts.ApplyCouponAsync(customer.Id, null, coupon.Code, default)).IsSuccess);
        }
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(fixture.DatabaseName).Options;
        async Task<OrderServiceResult<OrderCreationResponse>> Attempt(Customer customer)
        {
            var tenant = new TenantContext(); tenant.Set("orders.local", fixture.TenantId);
            await using var db = new AppDbContext(options, tenant, new TestUser());
            return await fixture.CreateService(db).CheckoutAsync(customer.Id, null, $"coupon-{customer.Id}", fixture.Request, default);
        }

        var results = await Task.WhenAll(fixture.Customers.Select(Attempt));

        Assert.Single(results.Where(x => x.IsSuccess));
        Assert.Single(results.Where(x => x.ErrorCode == "COUPON_INVALID"));
        Assert.Single(await fixture.Db.CouponRedemptions.ToListAsync());
        Assert.Single(await fixture.Db.Orders.ToListAsync());
    }

    [Fact]
    public async Task CheckoutSnapshotsNamesOptionsAndAddOnsAndRetriesIdempotently()
    {
        var fixture = await Fixture.CreateAsync();
        fixture.Product.AllowCustomMessage = true;
        fixture.Product.MaxMessageLength = 80;
        fixture.Product.AllowReferenceImage = true;
        var group = new OptionGroup { ProductId = fixture.Product.Id, Name = "Flavour", Kind = OptionGroupKind.Variety,
            SelectionType = OptionSelectionType.SingleSelect, IsRequired = true };
        var value = new OptionValue { OptionGroupId = group.Id, Label = "Vanilla", PriceDelta = 150m };
        var addOn = new AddOn { Name = "Candles", Price = 75m };
        fixture.Db.AddRange(group, value, addOn, new ProductAddOn { ProductId = fixture.Product.Id, AddOnId = addOn.Id });
        await fixture.Db.SaveChangesAsync();
        var token = NewToken();
        var add = await fixture.Carts.AddItemAsync(null, token,
            new(fixture.Branch.Id, "pickup", null, null, fixture.Product.Id, [value.Id], [addOn.Id], "Happy day", "/uploads/reference.webp", 2), default);
        Assert.True(add.IsSuccess, add.ErrorMessage);
        var request = fixture.Request;

        var first = await fixture.Orders.CheckoutAsync(null, token, "checkout-1", request, default);
        Assert.True(first.IsSuccess, first.ErrorMessage);
        fixture.Product.Name = "Renamed later";
        value.Label = "Renamed flavour";
        addOn.Name = "Renamed add-on";
        await fixture.Db.SaveChangesAsync();
        var retry = await fixture.Orders.CheckoutAsync(null, token, "checkout-1", request, default);

        Assert.True(retry.IsSuccess);
        Assert.Equal(first.Value!.Id, retry.Value!.Id);
        Assert.Equal("CC-", first.Value.OrderNumber[..3]);
        var order = await fixture.Db.Orders.SingleAsync();
        Assert.Equal(OrderStatus.PendingPayment, order.Status);
        Assert.Equal(OrderPaymentStatus.Unpaid, order.PaymentStatus);
        Assert.Equal(2450m, order.Subtotal);
        var orderItem = await fixture.Db.OrderItems.SingleAsync();
        Assert.Equal("Celebration cake", orderItem.ProductNameSnapshot);
        Assert.Equal("Happy day", orderItem.MessageOnCake);
        Assert.Equal("Vanilla", (await fixture.Db.OrderItemOptions.SingleAsync()).ValueNameSnapshot);
        Assert.Equal("Candles", (await fixture.Db.OrderItemAddOns.SingleAsync()).NameSnapshot);
        Assert.Equal("/uploads/reference.webp", (await fixture.Db.OrderAttachments.SingleAsync()).Url);
        Assert.Equal(2, await fixture.Db.OrderStatusHistory.CountAsync());
        Assert.Contains(await fixture.Db.AuditLogs.ToListAsync(), x => x.Action == "order.created");
        Assert.Single(await fixture.Db.CapacityReservations.Where(x => x.Status == CapacityReservationStatus.Active).ToListAsync());
        Assert.Empty(await fixture.Db.CartItems.ToListAsync());
    }

    [Fact]
    public async Task ReusingIdempotencyKeyWithDifferentDetailsReturnsConflict()
    {
        var fixture = await Fixture.CreateAsync();
        var token = NewToken();
        await fixture.Carts.AddItemAsync(null, token, fixture.AddRequest(), default);
        var placed = await fixture.Orders.CheckoutAsync(null, token, "same-key", fixture.Request, default);
        Assert.True(placed.IsSuccess, placed.ErrorMessage);

        var conflict = await fixture.Orders.CheckoutAsync(null, token, "same-key", fixture.Request with { GiftMessage = "changed" }, default);

        Assert.Equal("IDEMPOTENCY_CONFLICT", conflict.ErrorCode);
        Assert.Single(await fixture.Db.Orders.ToListAsync());
    }

    [Fact]
    public async Task OrderNumbersRemainUniqueWhenCheckoutsRunConcurrently()
    {
        var fixture = await Fixture.CreateAsync(customerCount: 2);
        var customers = await fixture.Db.Customers.ToListAsync();
        foreach (var customer in customers)
            Assert.True((await fixture.Carts.AddItemAsync(customer.Id, null, fixture.AddRequest(), default)).IsSuccess);
        var contextOptions = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(fixture.DatabaseName).Options;
        async Task<OrderCreationResponse> Checkout(Customer customer)
        {
            var tenant = new TenantContext(); tenant.Set("orders.local", fixture.TenantId);
            await using var db = new AppDbContext(contextOptions, tenant, new TestUser());
            var service = fixture.CreateService(db);
            return (await service.CheckoutAsync(customer.Id, null, $"key-{customer.Id}", fixture.Request, default)).Value!;
        }

        var results = await Task.WhenAll(customers.Select(Checkout));

        Assert.Equal(2, results.Select(x => x.OrderNumber).Distinct().Count());
        Assert.Equal(2, await fixture.Db.Orders.CountAsync());
    }

    [Fact]
    public async Task StateMachineRejectsSkippedAndTerminalTransitionsAndWritesHistory()
    {
        Assert.False(OrderService.CanTransition(OrderStatus.Draft, OrderStatus.Confirmed));
        Assert.True(OrderService.CanTransition(OrderStatus.PendingPayment, OrderStatus.Confirmed));
        Assert.False(OrderService.CanTransition(OrderStatus.Cancelled, OrderStatus.PendingPayment));
        var fixture = await Fixture.CreateAsync();
        var token = NewToken();
        await fixture.Carts.AddItemAsync(null, token, fixture.AddRequest(), default);
        var result = await fixture.Orders.CheckoutAsync(null, token, "state-key", fixture.Request, default);

        Assert.True(result.IsSuccess, result.ErrorMessage);
        Assert.True(await fixture.Orders.TransitionAsync(result.Value!.Id, OrderStatus.Confirmed, "Payment received", null, default));
        Assert.False(await fixture.Orders.TransitionAsync(result.Value.Id, OrderStatus.Draft, "invalid", null, default));
        Assert.Equal(new[] { OrderStatus.Draft, OrderStatus.PendingPayment, OrderStatus.Confirmed },
            (await fixture.Db.OrderStatusHistory.OrderBy(x => x.ChangedAtUtc).Select(x => x.NewStatus).ToListAsync()).ToArray());
    }

    [Fact]
    public async Task OrdersAndAllOrderChildEntitiesHaveTenantFilters()
    {
        var fixture = await Fixture.CreateAsync();
        var token = NewToken();
        await fixture.Carts.AddItemAsync(null, token, fixture.AddRequest(), default);
        var created = await fixture.Orders.CheckoutAsync(null, token, "tenant-key", fixture.Request, default);
        Assert.True(created.IsSuccess, created.ErrorMessage);
        fixture.Db.RefundRecords.Add(new RefundRecord { OrderId = created.Value!.Id, Amount = 0m, Reason = "Isolation fixture" });
        await fixture.Db.SaveChangesAsync();
        fixture.Tenant.Set("other.local", Guid.NewGuid());

        Assert.Empty(await fixture.Db.Orders.ToListAsync());
        Assert.Empty(await fixture.Db.OrderItems.ToListAsync());
        Assert.Empty(await fixture.Db.OrderItemOptions.ToListAsync());
        Assert.Empty(await fixture.Db.OrderItemAddOns.ToListAsync());
        Assert.Empty(await fixture.Db.OrderAttachments.ToListAsync());
        Assert.Empty(await fixture.Db.OrderStatusHistory.ToListAsync());
        Assert.Empty(await fixture.Db.OrderNotes.ToListAsync());
        Assert.Empty(await fixture.Db.Sequences.ToListAsync());
        Assert.Empty(await fixture.Db.RefundRecords.ToListAsync());
        foreach (var entityType in fixture.Db.Model.GetEntityTypes().Where(x => typeof(ITenantEntity).IsAssignableFrom(x.ClrType)))
            Assert.NotNull(entityType.GetQueryFilter());
    }

    [Fact]
    public async Task CustomerCannotReadAnotherCustomersOrderOrSeeItOnDashboard()
    {
        var fixture = await Fixture.CreateAsync(customerCount: 2);
        var owner = fixture.Customers[0]; var other = fixture.Customers[1];
        Assert.True((await fixture.Carts.AddItemAsync(other.Id, null, fixture.AddRequest(), default)).IsSuccess);
        var placed = await fixture.Orders.CheckoutAsync(other.Id, null, "owned-order", fixture.Request, default);
        Assert.True(placed.IsSuccess, placed.ErrorMessage);
        var customerOrders = new CustomerOrderService(fixture.Db, fixture.Orders);

        var forbiddenDetail = await customerOrders.DetailAsync(owner.Id, placed.Value!.Id, default);
        var ownerDashboard = await customerOrders.DashboardAsync(owner.Id, default);

        Assert.Equal("ORDER_NOT_FOUND", forbiddenDetail.ErrorCode);
        Assert.Equal(0, ownerDashboard.Value!.ActiveOrders);
        Assert.Empty(ownerDashboard.Value.RecentOrders);
    }

    [Fact]
    public async Task CustomerTokenContextFromAnotherTenantCannotReadOrder()
    {
        var fixture = await Fixture.CreateAsync(); var customer = fixture.Customers[0];
        Assert.True((await fixture.Carts.AddItemAsync(customer.Id, null, fixture.AddRequest(), default)).IsSuccess);
        var placed = await fixture.Orders.CheckoutAsync(customer.Id, null, "cross-tenant-order", fixture.Request, default);
        Assert.True(placed.IsSuccess, placed.ErrorMessage);
        var tenantId = Guid.NewGuid(); var otherTenant = new TenantContext(); otherTenant.Set("other-orders.local", tenantId);
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(fixture.DatabaseName).Options;
        await using var otherDb = new AppDbContext(options, otherTenant, new TestUser());

        var result = await new CustomerOrderService(otherDb, fixture.CreateService(otherDb)).DetailAsync(customer.Id, placed.Value!.Id, default);

        Assert.Equal("ORDER_NOT_FOUND", result.ErrorCode);
    }

    [Fact]
    public async Task CustomerDashboardOrderDetailAndPublicTrackingExposeExpectedOrderData()
    {
        var fixture = await Fixture.CreateAsync(); var customer = fixture.Customers[0];
        Assert.True((await fixture.Carts.AddItemAsync(customer.Id, null, fixture.AddRequest(), default)).IsSuccess);
        var placed = await fixture.Orders.CheckoutAsync(customer.Id, null, "dashboard-order", fixture.Request, default);
        Assert.True(placed.IsSuccess, placed.ErrorMessage);
        var service = new CustomerOrderService(fixture.Db, fixture.Orders);

        var dashboard = await service.DashboardAsync(customer.Id, default);
        var list = await service.ListAsync(customer.Id, "active", null, null, placed.Value!.OrderNumber, null, 1, 20, default);
        var detail = await service.DetailAsync(customer.Id, placed.Value.Id, default);
        var tracking = await service.TrackAsync(new(placed.Value.OrderNumber, customer.Email!), default);
        var privateTracking = await service.TrackAsync(new(placed.Value.OrderNumber, "someone-else@example.test"), default);

        Assert.Equal(1, dashboard.Value!.ActiveOrders);
        Assert.Single(dashboard.Value.RecentOrders);
        Assert.Equal("Awaiting payment", dashboard.Value.RecentOrders[0].StatusLabel);
        Assert.Equal(1, list.Value!.TotalCount);
        Assert.Equal(placed.Value.Id, detail.Value!.Id);
        Assert.Equal("Awaiting payment", detail.Value.StatusLabel);
        Assert.NotEmpty(detail.Value.Timeline);
        Assert.Empty(detail.Value.Payments);
        Assert.Equal("Awaiting payment", tracking.Value!.StatusLabel);
        Assert.Equal("ORDER_NOT_FOUND", privateTracking.ErrorCode);
    }

    internal sealed class Fixture
    {
        private Fixture(string databaseName, TenantContext tenant, AppDbContext db, Tenant tenantEntity, Branch branch,
            Product product, Customer[] customers)
        {
            DatabaseName = databaseName; Tenant = tenant; Db = db; TenantId = tenantEntity.Id; Branch = branch; Product = product; Customers = customers;
            Carts = new CartService(db, new StorefrontCatalogService(db), new StorefrontBranchService(db), new PromotionService(db));
            Orders = CreateService(db);
        }
        public string DatabaseName { get; }
        public Guid TenantId { get; }
        public TenantContext Tenant { get; }
        public AppDbContext Db { get; }
        public Branch Branch { get; }
        public Product Product { get; }
        public Customer[] Customers { get; }
        public CartService Carts { get; }
        public OrderService Orders { get; }
        public CheckoutRequest Request { get; private set; } = null!;
        public CartItemRequest AddRequest() => new(Branch.Id, "pickup", null, null, Product.Id, [], [], null, null, 1);

        public OrderService CreateService(AppDbContext db)
        {
            var catalog = new StorefrontCatalogService(db);
            var branchService = new StorefrontBranchService(db);
            var promotions = new PromotionService(db);
            return new OrderService(db, new CartService(db, catalog, branchService, promotions), catalog, branchService,
                new AvailabilityService(db, new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Availability:ReservationMinutes"] = "15" }).Build()),
                new ConfigurationBuilder().Build(), promotions: promotions);
        }

        public static async Task<Fixture> CreateAsync(int customerCount = 1)
        {
            var tenantId = Guid.NewGuid(); var tenant = new TenantContext(); tenant.Set("orders.local", tenantId);
            var name = $"orders-{Guid.NewGuid():N}";
            var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(name).Options;
            var db = new AppDbContext(options, tenant, new TestUser());
            var store = new Tenant { Id = tenantId, Name = "Orders Store", Slug = "orders" };
            var branch = new Branch { Name = "Central", Code = "CENTRAL" };
            var product = new Product { Name = "Celebration cake", Slug = "celebration-cake", BasePrice = 1000m, ProductionUnits = 1 };
            var customers = Enumerable.Range(1, customerCount).Select(i => new Customer { Name = $"Buyer {i}", Email = $"buyer{i}@example.test" }).ToArray();
            db.AddRange(store, branch, product); db.Customers.AddRange(customers);
            db.TenantSettings.Add(new TenantSetting { Key = "AllowGuestCheckout", Value = "true" });
            await db.SaveChangesAsync();
            var fulfilmentDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10));
            db.BranchProducts.Add(new BranchProduct { BranchId = branch.Id, ProductId = product.Id, IsAvailable = true });
            db.BranchOpeningHours.Add(new BranchOpeningHours { BranchId = branch.Id, DayOfWeek = fulfilmentDate.DayOfWeek,
                OpensAt = new TimeOnly(9, 0), ClosesAt = new TimeOnly(17, 0) });
            db.BranchCapacities.Add(new BranchCapacity { BranchId = branch.Id, CapacityDate = fulfilmentDate, CapacityUnits = 20 });
            db.TimeSlots.Add(new TimeSlot { BranchId = branch.Id, StartsAt = new TimeOnly(10, 0), EndsAt = new TimeOnly(11, 0), MaxOrders = 10 });
            await db.SaveChangesAsync();
            var fixture = new Fixture(name, tenant, db, store, branch, product, customers);
            fixture.Request = new CheckoutRequest(fulfilmentDate, await db.TimeSlots.Select(x => x.Id).SingleAsync());
            return fixture;
        }
    }
    private sealed class TestUser : ICurrentUser { public string? UserId => null; }
    private static string NewToken() => Convert.ToBase64String(Guid.NewGuid().ToByteArray()) + Convert.ToBase64String(Guid.NewGuid().ToByteArray());
}
