using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Storefront;
using CakeShop.Api.Authorization;
using CakeShop.Api.Controllers.Admin;
using CakeShop.Api.Controllers.Rider;
using CakeShop.Domain.Common;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Storefront;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.IntegrationTests.Storefront;

public sealed class LogisticsServiceTests
{
    [Fact]
    public void LogisticsAndRiderEndpointsDeclarePermissionPolicies()
    {
        var adminMethods = typeof(AdminLogisticsController).GetMethods().Where(x => x.DeclaringType == typeof(AdminLogisticsController)).ToArray();
        foreach (var methodName in new[] { nameof(AdminLogisticsController.Orders), nameof(AdminLogisticsController.Status) })
            Assert.NotEmpty(adminMethods.Single(x => x.Name == methodName).GetCustomAttributes(typeof(HasAnyPermissionAttribute), true));
        foreach (var methodName in new[] { nameof(AdminLogisticsController.Riders), nameof(AdminLogisticsController.Assign),
                     nameof(AdminLogisticsController.AssignByZone), nameof(AdminLogisticsController.Reschedule) })
            Assert.Equal("permission:delivery.manage", Assert.Single(adminMethods.Single(x => x.Name == methodName)
                .GetCustomAttributes(typeof(HasPermissionAttribute), true).Cast<HasPermissionAttribute>()).Policy);
        Assert.Equal("permission:delivery.update-own", Assert.Single(typeof(RiderDeliveriesController)
            .GetCustomAttributes(typeof(HasPermissionAttribute), true).Cast<HasPermissionAttribute>()).Policy);
        Assert.NotEmpty(typeof(RiderDeliveriesController).GetMethods().Single(x => x.Name == nameof(RiderDeliveriesController.UploadProofPhoto))
            .GetCustomAttributes(typeof(HttpPostAttribute), true));
    }

    [Fact]
    public async Task ProofPhotoUploadCheckAllowsOnlyAssignedRiderWhileOutForDelivery()
    {
        var f = await Fixture.CreateAsync();
        var order = await f.CreateOrderAsync(signedOut: true);
        var delivery = await f.AddDeliveryAsync(order, f.RiderId, DeliveryStatus.OutForDelivery);
        await f.Db.SaveChangesAsync();

        Assert.True(await f.Logistics.CanUploadProofPhotoAsync(delivery.Id, f.RiderId, default));
        Assert.False(await f.Logistics.CanUploadProofPhotoAsync(delivery.Id, f.OtherRiderId, default));
        delivery.Status = DeliveryStatus.Assigned;
        await f.Db.SaveChangesAsync();
        Assert.False(await f.Logistics.CanUploadProofPhotoAsync(delivery.Id, f.RiderId, default));
    }

    [Fact]
    public async Task LogisticsOnlyListsSignedOutOrdersAndRidersOnlySeeTheirOwnAssignments()
    {
        var f = await Fixture.CreateAsync();
        var eligible = await f.CreateOrderAsync(signedOut: true);
        var hidden = await f.CreateOrderAsync(signedOut: false);
        var riderDelivery = await f.AddDeliveryAsync(eligible, f.RiderId);
        await f.Db.SaveChangesAsync();

        var queue = await f.Logistics.GetOrdersAsync(new(), default);
        var riderQueue = await f.Logistics.GetRiderDeliveriesAsync(f.RiderId, null, 1, 50, default);
        var otherRiderQueue = await f.Logistics.GetRiderDeliveriesAsync(f.OtherRiderId, null, 1, 50, default);

        Assert.Single(queue!.Items);
        Assert.Equal(eligible.Id, queue.Items[0].OrderId);
        Assert.DoesNotContain(queue.Items, x => x.OrderId == hidden.Id);
        Assert.Single(riderQueue!.Items);
        Assert.Equal(riderDelivery.Id, riderQueue.Items[0].DeliveryId);
        Assert.Empty(otherRiderQueue!.Items);
    }

    [Fact]
    public async Task AssignedRiderCanStartAndCompleteWithOtpButAnotherRiderCannotAct()
    {
        var f = await Fixture.CreateAsync();
        var order = await f.CreateOrderAsync(signedOut: true);
        var delivery = await f.AddDeliveryAsync(order, f.RiderId, DeliveryStatus.Assigned, Hash("123456"));
        await f.Db.SaveChangesAsync();

        var forbidden = await f.Logistics.StartDeliveryAsync(delivery.Id, f.OtherRiderId, default);
        Assert.Equal("DELIVERY_NOT_FOUND", forbidden.ErrorCode);
        Assert.True((await f.Logistics.StartDeliveryAsync(delivery.Id, f.RiderId, default)).IsSuccess);
        var wrongOtp = await f.Logistics.MarkDeliveredAsync(delivery.Id, new("999999", null), f.RiderId, default);
        Assert.Equal("PROOF_INVALID", wrongOtp.ErrorCode);

        var completed = await f.Logistics.MarkDeliveredAsync(delivery.Id, new("123456", null), f.RiderId, default);

        Assert.True(completed.IsSuccess, completed.ErrorMessage);
        Assert.Equal(DeliveryStatus.Delivered, delivery.Status);
        Assert.Equal(OrderStatus.Delivered, order.Status);
        Assert.Equal(DeliveryProofType.Otp, delivery.ProofType);
        Assert.NotNull(delivery.DeliveredAtUtc);
        Assert.Contains(await f.Db.DeliveryStatusHistory.ToListAsync(), x => x.NewStatus == DeliveryStatus.Delivered && x.ChangedByUserId == f.RiderId);
        Assert.Contains(await f.Db.OrderStatusHistory.ToListAsync(), x => x.NewStatus == OrderStatus.Delivered && x.ChangedByUserId == f.RiderId);
    }

    [Fact]
    public async Task FailedDeliveryCanBeRescheduledAndRetried()
    {
        var f = await Fixture.CreateAsync();
        var order = await f.CreateOrderAsync(signedOut: true);
        var delivery = await f.AddDeliveryAsync(order, f.RiderId, DeliveryStatus.Assigned, Hash("123456"));
        await f.Db.SaveChangesAsync();
        Assert.True((await f.Logistics.StartDeliveryAsync(delivery.Id, f.RiderId, default)).IsSuccess);

        var failed = await f.Logistics.FailDeliveryAsync(delivery.Id, new("Customer unavailable"), f.RiderId, default);
        Assert.True(failed.IsSuccess);
        Assert.Equal(DeliveryStatus.Failed, delivery.Status);
        Assert.Equal("Customer unavailable", delivery.FailureReason);
        var eta = DateTime.UtcNow.AddHours(3);
        var rescheduled = await f.Logistics.RescheduleAsync(delivery.Id, new(eta, "Customer requested a later time"), f.DispatcherId, default);

        Assert.True(rescheduled.IsSuccess, rescheduled.ErrorMessage);
        Assert.Equal(DeliveryStatus.Rescheduled, delivery.Status);
        Assert.Equal(eta, delivery.EtaAtUtc);
        Assert.True((await f.Logistics.StartDeliveryAsync(delivery.Id, f.RiderId, default)).IsSuccess);
        Assert.Equal(DeliveryStatus.OutForDelivery, delivery.Status);
        Assert.Contains(await f.Db.DeliveryStatusHistory.ToListAsync(), x => x.NewStatus == DeliveryStatus.Failed && x.Reason == "Customer unavailable");
        Assert.Contains(await f.Db.DeliveryStatusHistory.ToListAsync(), x => x.NewStatus == DeliveryStatus.Rescheduled && x.ChangedByUserId == f.DispatcherId);
    }

    [Fact]
    public async Task DeliveryEntitiesAndHistoryAreTenantFiltered()
    {
        var f = await Fixture.CreateAsync();
        var order = await f.CreateOrderAsync(signedOut: true);
        var delivery = await f.AddDeliveryAsync(order, f.RiderId);
        f.Db.DeliveryStatusHistory.Add(new DeliveryStatusHistory { DeliveryId = delivery.Id, NewStatus = DeliveryStatus.Assigned });
        await f.Db.SaveChangesAsync();
        f.Tenant.Set("foreign.local", Guid.NewGuid());

        Assert.Empty(await f.Db.Deliveries.ToListAsync());
        Assert.Empty(await f.Db.DeliveryStatusHistory.ToListAsync());
        foreach (var type in f.Db.Model.GetEntityTypes().Where(x => typeof(ITenantEntity).IsAssignableFrom(x.ClrType)))
            Assert.NotNull(type.GetQueryFilter());
    }

    private sealed class Fixture
    {
        private Fixture(OrderCreationTests.Fixture basis, BranchScope scope)
        {
            Base = basis; Db = basis.Db; Tenant = basis.Tenant; TenantId = basis.TenantId; Scope = scope;
            Orders = new OrderService(Db, basis.Carts, new StorefrontCatalogService(Db), new StorefrontBranchService(Db),
                new AvailabilityService(Db, new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build()),
                new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build(), branchScope: Scope);
            Logistics = new LogisticsService(Db, Scope, Orders);
        }
        public OrderCreationTests.Fixture Base { get; }
        public AppDbContext Db { get; }
        public TenantContext Tenant { get; }
        public Guid TenantId { get; }
        public BranchScope Scope { get; }
        public LogisticsService Logistics { get; }
        private OrderService Orders { get; }
        public Guid RiderId { get; private set; }
        public Guid OtherRiderId { get; private set; }
        public Guid DispatcherId { get; private set; }

        public static async Task<Fixture> CreateAsync()
        {
            var basis = await OrderCreationTests.Fixture.CreateAsync();
            var dispatcherId = Guid.NewGuid(); var riderId = Guid.NewGuid(); var otherRiderId = Guid.NewGuid();
            var claims = new[] { "delivery.view", "delivery.manage", "delivery.update-own", "branches.view", "branches.view-assigned" }
                .Select(x => new Claim("permission", x));
            var scope = new BranchScope(basis.Db, new TestUser(dispatcherId), new TestHttpContextAccessor
                { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test")) } });
            var role = new Role { TenantId = basis.TenantId, Code = "dispatch-rider", Name = "Dispatch Rider", IsSystem = true };
            var dispatcher = CreateUser(basis.TenantId, dispatcherId, "dispatcher@example.test");
            var rider = CreateUser(basis.TenantId, riderId, "rider@example.test");
            var other = CreateUser(basis.TenantId, otherRiderId, "other-rider@example.test");
            basis.Db.AddRange(role, dispatcher, rider, other);
            basis.Db.UserRoles.AddRange(new UserRole { UserId = riderId, RoleId = role.Id }, new UserRole { UserId = otherRiderId, RoleId = role.Id });
            basis.Db.UserBranches.AddRange(new UserBranch { UserId = dispatcherId, BranchId = basis.Branch.Id },
                new UserBranch { UserId = riderId, BranchId = basis.Branch.Id }, new UserBranch { UserId = otherRiderId, BranchId = basis.Branch.Id });
            await basis.Db.SaveChangesAsync();
            var fixture = new Fixture(basis, scope) { DispatcherId = dispatcherId, RiderId = riderId, OtherRiderId = otherRiderId };
            return fixture;
        }

        public async Task<Order> CreateOrderAsync(bool signedOut)
        {
            var order = new Order { TenantId = TenantId, CustomerId = Base.Customers[0].Id, BranchId = Base.Branch.Id,
                OrderNumber = $"LG-{Guid.NewGuid():N}"[..15], IdempotencyKey = Guid.NewGuid().ToString("N"),
                IdempotencyScopeHash = Guid.NewGuid().ToString("N"), CheckoutRequestHash = Guid.NewGuid().ToString("N"),
                SourceCartId = Guid.NewGuid(), Status = OrderStatus.ReadyForCollection, RequestedDate = Base.Request.RequestedDate,
                TimeSlotId = Base.Request.TimeSlotId, FulfilmentType = "delivery", GrandTotal = 1000m,
                DeliveryAddressSnapshot = "12 Test Street", DeliveryZoneId = Guid.NewGuid() };
            order.ApplyConfirmedPaymentTotal(order.GrandTotal);
            Db.Orders.Add(order);
            if (signedOut) Db.CollectionRecords.Add(new CollectionRecord { OrderId = order.Id, BranchId = order.BranchId,
                Outcome = CollectionCheckOutcome.Passed, ChecklistJson = "[]", CheckedByUserId = DispatcherId,
                SignedOutByUserId = DispatcherId, SignedOutAtUtc = DateTime.UtcNow });
            await Db.SaveChangesAsync();
            return order;
        }

        public async Task<Delivery> AddDeliveryAsync(Order order, Guid riderId, DeliveryStatus status = DeliveryStatus.Assigned, string? otpHash = null)
        {
            var delivery = new Delivery { TenantId = TenantId, OrderId = order.Id, BranchId = order.BranchId, ZoneId = order.DeliveryZoneId,
                RiderUserId = riderId, Status = status, ScheduledAtUtc = DateTime.UtcNow.AddHours(1), EtaAtUtc = DateTime.UtcNow.AddHours(1),
                DeliveryOtpHash = otpHash ?? Hash("123456") };
            Db.Deliveries.Add(delivery);
            return delivery;
        }
    }

    private static User CreateUser(Guid tenantId, Guid id, string email) => new() { Id = id, TenantId = tenantId,
        Email = email, NormalizedEmail = email.ToUpperInvariant(), FullName = email, UserType = UserType.Staff };
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private sealed class TestUser(Guid id) : ICurrentUser { public string? UserId => id.ToString(); }
    private sealed class TestHttpContextAccessor : IHttpContextAccessor { public HttpContext? HttpContext { get; set; } }
}
