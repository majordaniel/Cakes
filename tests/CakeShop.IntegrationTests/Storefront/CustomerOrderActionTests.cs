using System.Security.Claims;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Storefront;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure.Finance;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Storefront;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CakeShop.IntegrationTests.Storefront;

public sealed class CustomerOrderActionTests
{
    [Fact]
    public async Task CustomerCancellationIsIdempotentAndCreatesTheQuotedRefundOnce()
    {
        var fixture = await CreateOrderAsync();
        await AddConfirmedPaymentAsync(fixture, 500m);
        var order = await fixture.Db.Orders.SingleAsync();
        var service = CreateActions(fixture.Db, fixture.Orders);

        var first = await service.CancelAsync(fixture.Customers[0].Id, order.Id, "Changed my mind", "cancel-key-1", default);
        var retry = await service.CancelAsync(fixture.Customers[0].Id, order.Id, "Changed my mind", "cancel-key-1", default);

        Assert.True(first.IsSuccess, first.ErrorMessage);
        Assert.True(retry.IsSuccess, retry.ErrorMessage);
        Assert.Equal(first.Value!.RefundRecordId, retry.Value!.RefundRecordId);
        Assert.Equal(OrderStatus.Cancelled, (await fixture.Db.Orders.SingleAsync()).Status);
        Assert.Equal(500m, (await fixture.Db.RefundRecords.SingleAsync()).Amount);
        Assert.Equal(1, await fixture.Db.OrderCancellationRequests.CountAsync());
        Assert.Contains(await fixture.Db.OrderStatusHistory.ToListAsync(), x => x.NewStatus == OrderStatus.Cancelled && x.ActorType == "Customer");
        Assert.Contains(await fixture.Db.AuditLogs.ToListAsync(), x => x.Action == "order.cancelled.by-customer");
    }

    [Fact]
    public async Task CustomerCanOnlyCancelTheirOwnOrderAndForeignOrderReturnsNotFound()
    {
        var fixture = await CreateOrderAsync(customerCount: 2, ownerIndex: 1);
        var foreignOrder = await fixture.Db.Orders.SingleAsync();
        var actions = CreateActions(fixture.Db, fixture.Orders);

        var result = await actions.CancelAsync(fixture.Customers[0].Id, foreignOrder.Id, "Not mine", "foreign-key", default);

        Assert.Equal("ORDER_NOT_FOUND", result.ErrorCode);
        Assert.Equal(OrderStatus.PendingPayment, (await fixture.Db.Orders.SingleAsync()).Status);
        Assert.Empty(await fixture.Db.RefundRecords.ToListAsync());
    }

    [Fact]
    public async Task CancellationRequestIsVisibleToBranchStaffAndApprovalCreatesRefundRequestOnce()
    {
        var fixture = await CreateOrderAsync();
        var order = await fixture.Db.Orders.SingleAsync();
        await AddConfirmedPaymentAsync(fixture, 300m);
        fixture.Db.TenantSettings.Add(new TenantSetting { Key = "CancellationCutoffHours", Value = "720" });
        await fixture.Db.SaveChangesAsync();

        var staffId = Guid.NewGuid();
        fixture.Db.UserBranches.Add(new UserBranch { UserId = staffId, BranchId = fixture.Branch.Id });
        await fixture.Db.SaveChangesAsync();
        var scope = CreateStaffScope(fixture.Db, staffId, addPermission: true);
        var orderService = CreateOrderService(fixture.Db, scope);
        var actions = new CustomerOrderActionService(fixture.Db, orderService, scope, null, CreateRefundService(fixture.Db, orderService, scope));
        var customerId = fixture.Customers[0].Id;
        var submitted = await actions.RequestCancellationAsync(customerId, order.Id, "Please cancel", "request-key", default);
        Assert.True(submitted.IsSuccess, submitted.ErrorMessage);
        Assert.Equal(OrderStatus.PendingPayment, (await fixture.Db.Orders.SingleAsync()).Status);

        var queue = await actions.ListCancellationRequestsAsync("Pending", new(1, 20), default);
        var queuedRequest = Assert.Single(queue.Items);
        Assert.Equal(300m, queuedRequest.QuotedRefundAmount);
        Assert.Equal("Full", queuedRequest.Policy);

        var decision = new CustomerOrderRequestDecision("Approve", "Approved by customer service");
        var first = await actions.DecideCancellationAsync(queuedRequest.Id, decision, "decision-key", staffId, default);
        var retry = await actions.DecideCancellationAsync(queuedRequest.Id, decision, "decision-key", staffId, default);

        Assert.True(first.IsSuccess, first.ErrorMessage);
        Assert.True(retry.IsSuccess, retry.ErrorMessage);
        Assert.Equal(OrderStatus.Cancelled, (await fixture.Db.Orders.SingleAsync()).Status);
        Assert.Equal(1, await fixture.Db.RefundRecords.CountAsync());
        Assert.Equal(300m, (await fixture.Db.RefundRecords.SingleAsync()).Amount);
        Assert.Contains(await fixture.Db.OrderStatusHistory.ToListAsync(), x => x.PreviousStatus == x.NewStatus && x.Reason!.Contains("cancellation-requested"));
    }

    [Fact]
    public async Task CustomerCancellationQuoteAndRequestAreIsolatedByTenantFilter()
    {
        var fixture = await CreateOrderAsync();
        var orderId = (await fixture.Db.Orders.SingleAsync()).Id;
        var otherTenant = new TenantContext();
        otherTenant.Set("other-cakes.local", Guid.NewGuid());
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(fixture.DatabaseName).Options;
        await using var foreignDb = new AppDbContext(options, otherTenant, new TestUser(null));
        var foreignOrders = CreateOrderService(foreignDb);
        var actions = CreateActions(foreignDb, foreignOrders);

        var result = await actions.CancellationQuoteAsync(fixture.Customers[0].Id, orderId, default);

        Assert.Equal("ORDER_NOT_FOUND", result.ErrorCode);
        Assert.Empty(await foreignDb.OrderCancellationRequests.ToListAsync());
    }

    [Fact]
    public async Task EveryCustomerActionEntityHasATenantQueryFilter()
    {
        var fixture = await OrderCreationTests.Fixture.CreateAsync();
        foreach (var entity in fixture.Db.Model.GetEntityTypes().Where(x =>
                     x.ClrType == typeof(OrderCancellationRequest) || x.ClrType == typeof(OrderChangeRequest)))
            Assert.NotNull(entity.GetQueryFilter());
    }

    private static async Task<OrderCreationTests.Fixture> CreateOrderAsync(int customerCount = 1, int ownerIndex = 0)
    {
        var fixture = await OrderCreationTests.Fixture.CreateAsync(customerCount);
        var customer = fixture.Customers[ownerIndex];
        Assert.True((await fixture.Carts.AddItemAsync(customer.Id, null, fixture.AddRequest(), default)).IsSuccess);
        var created = await fixture.Orders.CheckoutAsync(customer.Id, null, $"action-{Guid.NewGuid():N}", fixture.Request, default);
        Assert.True(created.IsSuccess, created.ErrorMessage);
        return fixture;
    }

    private static async Task AddConfirmedPaymentAsync(OrderCreationTests.Fixture fixture, decimal amount)
    {
        var order = await fixture.Db.Orders.SingleAsync();
        order.ApplyConfirmedPaymentTotal(amount);
        fixture.Db.Payments.Add(new Payment
        {
            OrderId = order.Id,
            CustomerId = order.CustomerId,
            Method = PaymentMethod.Gateway,
            Provider = "test",
            Reference = $"CONFIRMED-{Guid.NewGuid():N}",
            IdempotencyKey = $"payment-{Guid.NewGuid():N}",
            IdempotencyScopeHash = "test-scope",
            RequestHash = "test-request",
            Amount = amount,
            Status = PaymentState.Confirmed,
            ConfirmedAtUtc = DateTime.UtcNow
        });
        await fixture.Db.SaveChangesAsync();
    }

    private static CustomerOrderActionService CreateActions(AppDbContext db, OrderService orderService)
    {
        var scope = CreateStaffScope(db, Guid.NewGuid());
        return new(db, orderService, scope, null, CreateRefundService(db, orderService, scope));
    }

    private static RefundService CreateRefundService(AppDbContext db, OrderService orderService, BranchScope scope)
    {
        var configuration = new ConfigurationBuilder().Build();
        var payments = new PaymentsService(db, [], new TestFileStorage(), orderService, scope, configuration);
        return new RefundService(db, [], payments, orderService, scope);
    }

    private static BranchScope CreateStaffScope(AppDbContext db, Guid userId, bool addPermission = false)
    {
        var context = new DefaultHttpContext();
        var claims = addPermission
            ? new[] { new Claim("permission", "orders.manage"), new Claim("permission", "branches.view"), new Claim("permission", "branches.view-assigned") }
            : [];
        context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        return new BranchScope(db, new TestUser(userId.ToString()), new HttpContextAccessor { HttpContext = context });
    }

    private static OrderService CreateOrderService(AppDbContext db, BranchScope? scope = null)
    {
        var catalog = new StorefrontCatalogService(db);
        var branches = new StorefrontBranchService(db);
        return new OrderService(db, new CartService(db, catalog, branches), catalog, branches,
            new AvailabilityService(db, new ConfigurationBuilder().Build()), new ConfigurationBuilder().Build(), branchScope: scope);
    }

    private sealed class TestFileStorage : IFileStorage
    {
        public Task<StoredImageVariants> StoreImageAsync(Guid tenantId, string collection, Guid ownerId, Stream content, string originalFileName, CancellationToken cancellationToken) =>
            Task.FromResult(new StoredImageVariants("image", "/thumb.webp", "/medium.webp", "/large.webp"));
        public Task<StoredImageVariants> CopyImageAsync(Guid tenantId, string collection, Guid sourceOwnerId, Guid destinationOwnerId, string storageKey, CancellationToken cancellationToken) =>
            Task.FromResult(new StoredImageVariants("image", "/thumb.webp", "/medium.webp", "/large.webp"));
        public Task DeleteImageAsync(Guid tenantId, string storageKey, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<StoredFile> StoreDocumentAsync(Guid tenantId, string collection, Guid ownerId, Stream content, string originalFileName, CancellationToken cancellationToken) =>
            Task.FromResult(new StoredFile("proof", "/proof.pdf", originalFileName, "application/pdf", 1));
    }

    private sealed class TestUser(string? userId) : ICurrentUser { public string? UserId => userId; }
}
