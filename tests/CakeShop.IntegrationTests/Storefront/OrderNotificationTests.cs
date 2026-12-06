using System.Security.Claims;
using CakeShop.Application.Abstractions;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Storefront;
using CakeShop.Infrastructure.Tenancy;
using CakeShop.IntegrationTests.Storefront;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CakeShop.IntegrationTests.Notifications;

public sealed class OrderNotificationTests
{
    [Fact]
    public async Task EachCustomerFacingStatusTransitionQueuesItsOwnEventOnlyOnce()
    {
        var f = await Fixture.CreateAsync();
        var readyOrder = await f.CreateOrderAsync(OrderStatus.QualityCheck, "pickup");
        var confirmedOrder = await f.CreateOrderAsync(OrderStatus.PendingPayment, "pickup", includeItem: true);
        f.Db.CollectionRecords.Add(new CollectionRecord { OrderId = readyOrder.Id, BranchId = readyOrder.BranchId,
            Outcome = CollectionCheckOutcome.Passed, ChecklistJson = "[]", CheckedByUserId = f.StaffId,
            SignedOutByUserId = f.StaffId, SignedOutAtUtc = DateTime.UtcNow, PickupReleasedByUserId = f.StaffId,
            PickupReleasedAtUtc = DateTime.UtcNow });
        var deliveryOrder = await f.CreateOrderAsync(OrderStatus.ReadyForCollection, "delivery");
        f.Db.CollectionRecords.Add(new CollectionRecord { OrderId = deliveryOrder.Id, BranchId = deliveryOrder.BranchId,
            Outcome = CollectionCheckOutcome.Passed, ChecklistJson = "[]", CheckedByUserId = f.StaffId,
            SignedOutByUserId = f.StaffId, SignedOutAtUtc = DateTime.UtcNow });
        var delivery = new Delivery { OrderId = deliveryOrder.Id, BranchId = deliveryOrder.BranchId, RiderUserId = f.StaffId,
            Status = DeliveryStatus.Assigned, ScheduledAtUtc = DateTime.UtcNow, EtaAtUtc = DateTime.UtcNow, DeliveryOtpHash = "hash" };
        f.Db.Deliveries.Add(delivery);
        var cancelled = await f.CreateOrderAsync(OrderStatus.PendingPayment, "pickup");
        await f.Db.SaveChangesAsync();

        Assert.True(await f.Orders.TransitionAsync(confirmedOrder.Id, OrderStatus.Confirmed, "Paid", null, default));
        Assert.Equal(OrderTransitionResult.Success, await f.Orders.TransitionAsStaffAsync(confirmedOrder.Id, OrderStatus.InProduction, "Baking started", f.StaffId, default));
        Assert.Equal(OrderTransitionResult.Success, await f.Orders.TransitionAsStaffAsync(readyOrder.Id, OrderStatus.ReadyForCollection, "Signed out", f.StaffId, default));
        Assert.Equal(OrderTransitionResult.Success, await f.Orders.TransitionAsStaffAsync(readyOrder.Id, OrderStatus.Collected, "Released to customer", f.StaffId, default));
        Assert.Equal(OrderTransitionResult.Success, await f.Orders.TransitionAsStaffAsync(readyOrder.Id, OrderStatus.Completed, "Customer confirmed receipt", f.StaffId, default));
        Assert.Equal(OrderTransitionResult.Success, await f.Orders.TransitionAsStaffAsync(deliveryOrder.Id, OrderStatus.OutForDelivery, "Departed branch", f.StaffId, default));
        delivery.Status = DeliveryStatus.OutForDelivery;
        await f.Db.SaveChangesAsync();
        Assert.Equal(OrderTransitionResult.Success, await f.Orders.TransitionAsStaffAsync(deliveryOrder.Id, OrderStatus.Delivered, "Proof verified", f.StaffId, default));
        Assert.Equal(OrderTransitionResult.Success, await f.Orders.TransitionAsStaffAsync(cancelled.Id, OrderStatus.Cancelled, "Cancelled by customer service", f.StaffId, default));

        foreach (var (order, status) in new[]
                 {
                     (confirmedOrder, OrderStatus.Confirmed), (confirmedOrder, OrderStatus.InProduction),
                     (readyOrder, OrderStatus.ReadyForCollection), (readyOrder, OrderStatus.Collected), (readyOrder, OrderStatus.Completed),
                     (deliveryOrder, OrderStatus.OutForDelivery), (deliveryOrder, OrderStatus.Delivered),
                     (cancelled, OrderStatus.Cancelled)
                 })
            Assert.Equal(OrderTransitionResult.InvalidTransition,
                await f.Orders.TransitionAsStaffAsync(order.Id, status, "Duplicate transition", f.StaffId, default));

        var logs = await f.Db.NotificationLogs.OrderBy(x => x.CreatedAt).ToListAsync();
        Assert.Equal(new[] { "order-confirmed", "production-started", "order-ready", "order-collected", "review-request",
                "delivery-out-for-delivery", "delivery-delivered", "order-cancelled" }, logs.Select(x => x.EventKey));
        Assert.Equal(logs.Count, logs.Select(x => x.DeduplicationKey).Distinct().Count());
        Assert.All(logs, log => Assert.Contains("/account/orders/", log.Body));
    }

    [Fact]
    public async Task AtRiskAlertsGoOnlyToAssignedBranchManagersAndAreDeduplicated()
    {
        var f = await Fixture.CreateAsync();
        var order = await f.CreateOrderAsync(OrderStatus.Confirmed, "pickup");
        order.RequestedDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));
        var role = new Role { Code = "branch-manager", Name = "Branch Manager", IsSystem = true };
        var manager = new User { TenantId = f.TenantId, Email = "manager@example.test", NormalizedEmail = "MANAGER@EXAMPLE.TEST",
            FullName = "Branch Manager", UserType = UserType.Staff };
        var otherBranch = new CakeShop.Domain.Entities.Branch { TenantId = f.TenantId, Name = "Other Branch", Code = "OTHER" };
        var otherManager = new User { TenantId = f.TenantId, Email = "other-manager@example.test", NormalizedEmail = "OTHER-MANAGER@EXAMPLE.TEST",
            FullName = "Other Branch Manager", UserType = UserType.Staff };
        f.Db.AddRange(role, manager, otherBranch, otherManager);
        f.Db.UserRoles.Add(new UserRole { UserId = manager.Id, RoleId = role.Id });
        f.Db.UserRoles.Add(new UserRole { UserId = otherManager.Id, RoleId = role.Id });
        f.Db.UserBranches.AddRange(new UserBranch { UserId = manager.Id, BranchId = f.Branch.Id },
            new UserBranch { UserId = otherManager.Id, BranchId = otherBranch.Id });
        await f.Db.SaveChangesAsync();

        var service = new OrderRiskNotificationService(f.Db, f.Queue);
        var firstCount = await service.AlertCurrentTenantAsync(default);
        var secondCount = await service.AlertCurrentTenantAsync(default);

        Assert.Equal(1, firstCount);
        Assert.Equal(1, secondCount);
        var log = await f.Db.NotificationLogs.SingleAsync();
        Assert.Equal("order-late", log.EventKey);
        Assert.Equal("manager@example.test", log.RecipientEmail);
        Assert.Contains($"/account/orders/{order.Id}", log.Body);
    }

    [Fact]
    public async Task SmsAndWhatsAppStubsAreDisabledByDefaultAndEventTemplatesAreSeeded()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection().Build();
        await new FeatureFlaggedSmsNotificationSender(configuration).SendAsync(new("+2348000000000", "Customer", "Subject", "Body"), default);
        await new FeatureFlaggedWhatsAppNotificationSender(configuration).SendAsync(new("+2348000000000", "Customer", "Subject", "Body"), default);

        var f = await Fixture.CreateAsync();
        var eventKeys = await f.Db.NotificationTemplates.Select(x => x.EventKey).ToArrayAsync();
        foreach (var key in new[] { "order-confirmed", "production-started", "order-ready", "review-request", "issue-received", "issue-resolved", "support-reply", "delivery-out-for-delivery",
                     "delivery-delivered", "order-collected", "order-cancelled", "cancellation-requested",
                     "cancellation-approved", "cancellation-rejected", "order-at-risk", "order-late" })
            Assert.Contains(key, eventKeys);
    }

    private sealed class Fixture
    {
        private Fixture(OrderCreationTests.Fixture basis, BranchScope branchScope, Guid staffId,
            RecordingScheduler scheduler, NotificationQueue queue)
        {
            Base = basis; Db = basis.Db; Tenant = basis.Tenant; TenantId = basis.TenantId; Branch = basis.Branch;
            StaffId = staffId; Queue = queue; Scheduler = scheduler;
            var catalog = new StorefrontCatalogService(Db); var branches = new StorefrontBranchService(Db);
            Orders = new OrderService(Db, basis.Carts, catalog, branches,
                new AvailabilityService(Db, new ConfigurationBuilder().Build()), new ConfigurationBuilder().Build(), queue, branchScope);
        }
        public OrderCreationTests.Fixture Base { get; }
        public AppDbContext Db { get; }
        public TenantContext Tenant { get; }
        public Guid TenantId { get; }
        public CakeShop.Domain.Entities.Branch Branch { get; }
        public Guid StaffId { get; }
        public OrderService Orders { get; }
        public NotificationQueue Queue { get; }
        public RecordingScheduler Scheduler { get; }

        public static async Task<Fixture> CreateAsync()
        {
            var basis = await OrderCreationTests.Fixture.CreateAsync();
            var staffId = Guid.NewGuid();
            var claims = new[] { "production.manage", "collection.manage", "collection.sign-out", "delivery.manage",
                "delivery.update-own", "orders.manage", "branches.view", "branches.view-assigned" }.Select(x => new Claim("permission", x));
            var scope = new BranchScope(basis.Db, new TestUser(staffId), new TestHttpContextAccessor
                { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test")) } });
            basis.Db.Users.Add(new User { TenantId = basis.TenantId, Id = staffId, Email = "staff@example.test",
                NormalizedEmail = "STAFF@EXAMPLE.TEST", FullName = "Staff Member", UserType = UserType.Staff });
            basis.Db.UserBranches.Add(new UserBranch { UserId = staffId, BranchId = basis.Branch.Id });
            await basis.Db.SaveChangesAsync();
            var scheduler = new RecordingScheduler();
            var queue = new NotificationQueue(basis.Db, scheduler);
            await new NotificationTemplateSeeder(basis.Db, basis.Tenant).SeedTenantAsync(basis.TenantId, default);
            return new Fixture(basis, scope, staffId, scheduler, queue);
        }

        public async Task<Order> CreateOrderAsync(OrderStatus status, string fulfilmentType, bool includeItem = false)
        {
            var order = new Order { TenantId = TenantId, CustomerId = Base.Customers[0].Id, BranchId = Branch.Id,
                OrderNumber = $"NT-{Guid.NewGuid():N}"[..15], IdempotencyKey = Guid.NewGuid().ToString("N"),
                IdempotencyScopeHash = Guid.NewGuid().ToString("N"), CheckoutRequestHash = Guid.NewGuid().ToString("N"),
                SourceCartId = Guid.NewGuid(), Status = status, RequestedDate = Base.Request.RequestedDate,
                TimeSlotId = Base.Request.TimeSlotId, FulfilmentType = fulfilmentType, GrandTotal = 1000m };
            order.ApplyConfirmedPaymentTotal(1000m);
            Db.Orders.Add(order);
            if (includeItem) Db.OrderItems.Add(new OrderItem { OrderId = order.Id, ProductId = Base.Product.Id,
                ProductNameSnapshot = Base.Product.Name, ProductSlugSnapshot = Base.Product.Slug, Quantity = 1,
                UnitPriceSnapshot = 1000m, LineTotalSnapshot = 1000m });
            await Db.SaveChangesAsync();
            return order;
        }
    }

    private sealed class RecordingScheduler : INotificationScheduler
    {
        public Task ScheduleAsync(Guid tenantId, Guid notificationId, TimeSpan delay, CancellationToken cancellationToken) => Task.CompletedTask;
    }
    private sealed class TestUser(Guid id) : ICurrentUser { public string? UserId => id.ToString(); }
    private sealed class TestHttpContextAccessor : IHttpContextAccessor { public HttpContext? HttpContext { get; set; } }
}
