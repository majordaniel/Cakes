using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using CakeShop.Api.Authorization;
using CakeShop.Api.Controllers.Admin;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Storefront;
using CakeShop.Domain.Common;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Storefront;
using CakeShop.IntegrationTests.Storefront;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CakeShop.IntegrationTests.Storefront;

public sealed class CollectionServiceTests
{
    [Fact]
    public async Task ChecklistIsGeneratedFromOrderProductionAndPaymentSnapshots()
    {
        var f = await Fixture.CreateAsync();
        var order = await f.CreateQualityCheckOrderAsync();

        var result = await f.Collection.GetChecklistAsync(order.Id, default);

        Assert.True(result.IsSuccess);
        var checklist = result.Value!;
        Assert.Contains(checklist.Items, x => x.Category == "Size" && x.ExpectedValue == "8 inch");
        Assert.Contains(checklist.Items, x => x.Category == "Variety" && x.ExpectedValue == "Vanilla");
        Assert.Contains(checklist.Items, x => x.Category == "Colour" && x.ExpectedValue == "Blue");
        Assert.Contains(checklist.Items, x => x.Category == "Message" && x.ExpectedValue == "Happy birthday");
        Assert.Contains(checklist.Items, x => x.Category == "Add-ons" && x.ExpectedValue == "Candles");
        Assert.Contains(checklist.Items, x => x.Category == "Allergens" && x.ExpectedValue == "Peanuts");
        Assert.Contains(checklist.Items, x => x.Category == "Design" && x.ExpectedValue == "Gold flowers");
        Assert.Contains(checklist.Items, x => x.Category == "Payment" && x.ExpectedValue == "Cleared");
        Assert.All(checklist.Items, x => Assert.False(x.IsChecked));
    }

    [Fact]
    public async Task FailedCheckReturnsReadyTicketsToSelectedProductionStatusAndOrderToProduction()
    {
        var f = await Fixture.CreateAsync();
        var order = await f.CreateQualityCheckOrderAsync();
        var current = await f.Collection.GetChecklistAsync(order.Id, default);
        var request = new CollectionCheckRequest(false, current.Value!.Items.ToDictionary(x => x.Key, _ => false),
            "Icing is damaged", ProductionStatus.Remake);

        var result = await f.Collection.RecordCheckAsync(order.Id, request, f.StaffId, default);

        Assert.True(result.IsSuccess, result.ErrorMessage);
        Assert.Equal(CollectionCheckOutcome.Failed, result.Value!.Outcome);
        Assert.Equal(OrderStatus.InProduction, result.Value.OrderStatus);
        Assert.Equal(OrderStatus.InProduction, order.Status);
        var ticket = await f.Db.ProductionTickets.SingleAsync(x => x.OrderId == order.Id);
        Assert.Equal(ProductionStatus.Remake, ticket.Status);
        var history = await f.Db.ProductionStatusHistory.SingleAsync(x => x.ProductionTicketId == ticket.Id && x.ChangedByUserId == f.StaffId);
        Assert.Equal("Icing is damaged", history.Reason);
        Assert.Contains(await f.Db.AuditLogs.ToListAsync(), x => x.Action == "collection.failed-ticket.returned");
    }

    [Fact]
    public async Task SignOutRequiresPassedChecklistAndPrintsAreIndividuallyLogged()
    {
        var f = await Fixture.CreateAsync();
        var order = await f.CreateQualityCheckOrderAsync();

        var denied = await f.Collection.SignOutAsync(order.Id, f.StaffId, default);
        Assert.Equal("CHECKLIST_NOT_PASSED", denied.ErrorCode);
        Assert.Equal(OrderTransitionResult.InvalidTransition,
            await f.Orders.TransitionAsStaffAsync(order.Id, OrderStatus.ReadyForCollection, "skip inspection", f.StaffId, default));
        var checklist = await f.Collection.GetChecklistAsync(order.Id, default);
        var checks = checklist.Value!.Items.ToDictionary(x => x.Key, _ => true);
        var checkedResult = await f.Collection.RecordCheckAsync(order.Id,
            new(true, checks, null, null), f.StaffId, default);
        Assert.True(checkedResult.IsSuccess);

        var slip1 = await f.Collection.PrintSlipAsync(order.Id, "A5", f.StaffId, default);
        var slip2 = await f.Collection.PrintSlipAsync(order.Id, "Thermal", f.StaffId, default);
        var signedOut = await f.Collection.SignOutAsync(order.Id, f.StaffId, default);

        Assert.True(slip1.IsSuccess);
        Assert.Equal("PICKUP at Central", slip1.Value!.FulfilmentLine);
        Assert.Contains("cakeshop-order", slip1.Value.QrBarcodeValue);
        Assert.Single(slip1.Value.Items);
        Assert.Equal("Happy birthday", slip1.Value.Items[0].MessageOnCake);
        Assert.True(slip2.IsSuccess);
        Assert.Equal(2, await f.Db.CollectionSlipPrintLogs.CountAsync());
        Assert.True(signedOut.IsSuccess);
        Assert.Equal(OrderStatus.ReadyForCollection, order.Status);
        Assert.Equal(f.StaffId, (await f.Db.CollectionRecords.SingleAsync()).SignedOutByUserId);
        Assert.NotNull((await f.Db.CollectionRecords.SingleAsync()).SignedOutAtUtc);
        Assert.Equal(6, signedOut.Value!.PickupCode.Length);
    }

    [Fact]
    public async Task PickupReleaseNeedsClearedBalanceAndAcceptsTheIssuedPickupCode()
    {
        var f = await Fixture.CreateAsync();
        var order = await f.CreateQualityCheckOrderAsync(OrderStatus.ReadyForCollection, balancePaid: false);
        var record = new CollectionRecord { TenantId = f.TenantId, OrderId = order.Id, BranchId = order.BranchId,
            Outcome = CollectionCheckOutcome.Passed, ChecklistJson = "[]", CheckedByUserId = f.StaffId,
            SignedOutByUserId = f.StaffId, SignedOutAtUtc = DateTime.UtcNow, PickupCodeHash = Hash("123456") };
        f.Db.CollectionRecords.Add(record);
        await f.Db.SaveChangesAsync();

        var balanceBlocked = await f.Collection.ReleasePickupAsync(order.Id, new("123456"), f.StaffId, default);
        Assert.Equal("BALANCE_DUE", balanceBlocked.ErrorCode);

        order.ApplyConfirmedPaymentTotal(order.GrandTotal);
        Assert.Equal(OrderTransitionResult.InvalidTransition,
            await f.Orders.TransitionAsStaffAsync(order.Id, OrderStatus.Collected, "skip pickup verification", f.StaffId, default));
        var released = await f.Collection.ReleasePickupAsync(order.Id, new("123456"), f.StaffId, default);

        Assert.True(released.IsSuccess, released.ErrorMessage);
        Assert.Equal(OrderStatus.Collected, order.Status);
        Assert.Equal(f.StaffId, record.PickupReleasedByUserId);
        Assert.NotNull(record.PickupReleasedAtUtc);
        Assert.Contains(await f.Db.OrderStatusHistory.ToListAsync(), x => x.NewStatus == OrderStatus.Collected && x.ChangedByUserId == f.StaffId);
    }

    [Fact]
    public async Task CollectionRecordsAndPrintLogsAreTenantFiltered()
    {
        var f = await Fixture.CreateAsync();
        var order = await f.CreateQualityCheckOrderAsync();
        var checklist = await f.Collection.GetChecklistAsync(order.Id, default);
        Assert.True((await f.Collection.RecordCheckAsync(order.Id,
            new(true, checklist.Value!.Items.ToDictionary(x => x.Key, _ => true), null, null), f.StaffId, default)).IsSuccess);
        Assert.True((await f.Collection.PrintSlipAsync(order.Id, "A5", f.StaffId, default)).IsSuccess);
        f.Tenant.Set("another.local", Guid.NewGuid());

        Assert.Empty(await f.Db.CollectionRecords.ToListAsync());
        Assert.Empty(await f.Db.CollectionSlipPrintLogs.ToListAsync());
        foreach (var type in f.Db.Model.GetEntityTypes().Where(x => typeof(ITenantEntity).IsAssignableFrom(x.ClrType)))
            Assert.NotNull(type.GetQueryFilter());
    }

    [Fact]
    public void CollectionEndpointsHavePermissionPolicies()
    {
        var methods = typeof(AdminCollectionController).GetMethods().Where(x => x.DeclaringType == typeof(AdminCollectionController)).ToArray();
        foreach (var methodName in new[] { nameof(AdminCollectionController.Queue), nameof(AdminCollectionController.Checklist) })
            Assert.NotEmpty(methods.Single(x => x.Name == methodName).GetCustomAttributes(typeof(HasAnyPermissionAttribute), true));
        foreach (var methodName in new[] { nameof(AdminCollectionController.Check), nameof(AdminCollectionController.PrintSlip) })
            Assert.Equal("permission:collection.manage", Assert.Single(methods.Single(x => x.Name == methodName)
                .GetCustomAttributes(typeof(HasPermissionAttribute), true).Cast<HasPermissionAttribute>()).Policy);
        foreach (var methodName in new[] { nameof(AdminCollectionController.SignOut), nameof(AdminCollectionController.ReleasePickup) })
            Assert.Equal("permission:collection.sign-out", Assert.Single(methods.Single(x => x.Name == methodName)
                .GetCustomAttributes(typeof(HasPermissionAttribute), true).Cast<HasPermissionAttribute>()).Policy);
    }

    private sealed class Fixture
    {
        private Fixture(OrderCreationTests.Fixture baseFixture, Guid staffId, ClaimsPrincipal principal)
        {
            Base = baseFixture; Db = baseFixture.Db; Tenant = baseFixture.Tenant; TenantId = baseFixture.TenantId;
            Branch = baseFixture.Branch; Product = baseFixture.Product; StaffId = staffId;
            Scope = new BranchScope(Db, new TestUser(staffId), new TestHttpContextAccessor
                { HttpContext = new DefaultHttpContext { User = principal } });
            var catalog = new StorefrontCatalogService(Db); var branches = new StorefrontBranchService(Db);
            Orders = new OrderService(Db, new CartService(Db, catalog, branches), catalog, branches,
                new AvailabilityService(Db, new ConfigurationBuilder().Build()), new ConfigurationBuilder().Build(), branchScope: Scope);
            Collection = new CollectionService(Db, Scope, Orders);
        }
        public OrderCreationTests.Fixture Base { get; }
        public AppDbContext Db { get; }
        public TenantContext Tenant { get; }
        public Guid TenantId { get; }
        public Guid StaffId { get; }
        public Branch Branch { get; }
        public Product Product { get; }
        public BranchScope Scope { get; }
        public OrderService Orders { get; }
        public CollectionService Collection { get; }

        public static async Task<Fixture> CreateAsync()
        {
            var baseFixture = await OrderCreationTests.Fixture.CreateAsync();
            var staffId = Guid.NewGuid();
            var claims = new[] { "collection.view", "collection.manage", "collection.sign-out", "branches.view", "branches.view-assigned" }
                .Select(x => new Claim("permission", x));
            var fixture = new Fixture(baseFixture, staffId, new ClaimsPrincipal(new ClaimsIdentity(claims, "test")));
            baseFixture.Db.Users.Add(new User { TenantId = baseFixture.TenantId, Id = staffId, Email = "collector@example.test",
                NormalizedEmail = "COLLECTOR@EXAMPLE.TEST", FullName = "Collection Officer", UserType = UserType.Staff });
            baseFixture.Db.UserBranches.Add(new UserBranch { TenantId = baseFixture.TenantId, UserId = staffId, BranchId = baseFixture.Branch.Id });
            await baseFixture.Db.SaveChangesAsync();
            return fixture;
        }

        public async Task<Order> CreateQualityCheckOrderAsync(OrderStatus status = OrderStatus.QualityCheck, bool balancePaid = true)
        {
            Product.AllergenInfo = "Peanuts";
            var order = new Order { TenantId = TenantId, CustomerId = Base.Customers[0].Id, BranchId = Branch.Id,
                OrderNumber = $"CC-2026-{Guid.NewGuid():N}"[..15], IdempotencyKey = Guid.NewGuid().ToString("N"),
                IdempotencyScopeHash = Guid.NewGuid().ToString("N"), CheckoutRequestHash = Guid.NewGuid().ToString("N"),
                SourceCartId = Guid.NewGuid(), Status = status, RequestedDate = Base.Request.RequestedDate,
                TimeSlotId = Base.Request.TimeSlotId, FulfilmentType = "pickup", GrandTotal = 1200m };
            order.ApplyConfirmedPaymentTotal(balancePaid ? order.GrandTotal : 600m);
            var item = new OrderItem { TenantId = TenantId, OrderId = order.Id, ProductId = Product.Id,
                ProductNameSnapshot = Product.Name, ProductSlugSnapshot = Product.Slug, Quantity = 1,
                UnitPriceSnapshot = 1200m, LineTotalSnapshot = 1200m, MessageOnCake = "Happy birthday", DesignNotes = "Gold flowers" };
            Db.AddRange(order, item,
                new OrderItemOption { TenantId = TenantId, OrderItemId = item.Id, GroupNameSnapshot = "Size", ValueNameSnapshot = "8 inch", KindSnapshot = "Size" },
                new OrderItemOption { TenantId = TenantId, OrderItemId = item.Id, GroupNameSnapshot = "Flavour", ValueNameSnapshot = "Vanilla", KindSnapshot = "Variety" },
                new OrderItemOption { TenantId = TenantId, OrderItemId = item.Id, GroupNameSnapshot = "Colour", ValueNameSnapshot = "Blue", KindSnapshot = "Colour" },
                new OrderItemAddOn { TenantId = TenantId, OrderItemId = item.Id, NameSnapshot = "Candles", UnitPriceSnapshot = 0m },
                new ProductionTicket { TenantId = TenantId, OrderId = order.Id, OrderItemId = item.Id, ProductId = Product.Id,
                    BranchId = Branch.Id, OrderNumberSnapshot = order.OrderNumber, ProductNameSnapshot = Product.Name,
                    Quantity = 1, DueDate = order.RequestedDate, DueTime = new TimeOnly(10, 0), Status = ProductionStatus.Ready, Allergens = "Peanuts" });
            await Db.SaveChangesAsync();
            return order;
        }
    }

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private sealed class TestUser(Guid id) : ICurrentUser { public string? UserId => id.ToString(); }
    private sealed class TestHttpContextAccessor : IHttpContextAccessor { public HttpContext? HttpContext { get; set; } }
}
