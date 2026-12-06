using System.Security.Claims;
using System.Text.Json;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Storefront;
using CakeShop.Api.Authorization;
using CakeShop.Api.Controllers.Admin;
using CakeShop.Domain.Common;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Storefront;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CakeShop.IntegrationTests.Storefront;

public sealed class ProductionServiceTests
{
    [Fact]
    public void ProductionControllerEndpointsDeclareAuthorizationPolicies()
    {
        var methods = typeof(AdminProductionController).GetMethods();
        Assert.StartsWith(HasAnyPermissionAttribute.PolicyPrefix,
            Assert.Single(methods.Single(x => x.Name == nameof(AdminProductionController.Tickets))
                .GetCustomAttributes(typeof(HasAnyPermissionAttribute), true).Cast<HasAnyPermissionAttribute>()).Policy);
        Assert.Equal("permission:production.manage", Assert.Single(methods.Single(x => x.Name == nameof(AdminProductionController.Assign))
            .GetCustomAttributes(typeof(HasPermissionAttribute), true).Cast<HasPermissionAttribute>()).Policy);
        Assert.Equal("permission:production.manage", Assert.Single(methods.Single(x => x.Name == nameof(AdminProductionController.Assignees))
            .GetCustomAttributes(typeof(HasPermissionAttribute), true).Cast<HasPermissionAttribute>()).Policy);
        foreach (var methodName in new[] { nameof(AdminProductionController.ChangeStatus), nameof(AdminProductionController.SetUrgency),
                     nameof(AdminProductionController.DailyBakeSheet), nameof(AdminProductionController.Capacity) })
            Assert.NotEmpty(methods.Single(x => x.Name == methodName).GetCustomAttributes(typeof(HasAnyPermissionAttribute), true));
    }

    [Fact]
    public async Task ProductionAssigneeLookupIsRestrictedToActiveStaffAtTheSelectedBranch()
    {
        var f = await Fixture.CreateAsync(["production.manage"]);
        var sameBranch = new User { TenantId = f.Base.TenantId, Email = "baker@example.test", NormalizedEmail = "BAKER@EXAMPLE.TEST", FullName = "Baker A", UserType = UserType.Staff };
        var otherBranch = new User { TenantId = f.Base.TenantId, Email = "other@example.test", NormalizedEmail = "OTHER@EXAMPLE.TEST", FullName = "Other Branch", UserType = UserType.Staff };
        var inactive = new User { TenantId = f.Base.TenantId, Email = "inactive@example.test", NormalizedEmail = "INACTIVE@EXAMPLE.TEST", FullName = "Inactive Baker", UserType = UserType.Staff, IsActive = false };
        f.Db.AddRange(sameBranch, otherBranch, inactive);
        f.Db.UserBranches.AddRange(new UserBranch { TenantId = f.Base.TenantId, UserId = sameBranch.Id, BranchId = f.Branch.Id },
            new UserBranch { TenantId = f.Base.TenantId, UserId = otherBranch.Id, BranchId = Guid.NewGuid() },
            new UserBranch { TenantId = f.Base.TenantId, UserId = inactive.Id, BranchId = f.Branch.Id });
        await f.Db.SaveChangesAsync();

        var result = await f.Production.ListAssigneesAsync(f.Branch.Id, default);
        var forbiddenBranch = await f.Production.ListAssigneesAsync(Guid.NewGuid(), default);

        Assert.Contains(result!, user => user.Id == sameBranch.Id);
        Assert.DoesNotContain(result!, user => user.Id == otherBranch.Id || user.Id == inactive.Id);
        Assert.Null(forbiddenBranch);
    }

    [Fact]
    public async Task ConfirmationGeneratesOneTicketPerOrderItemWithCakeSnapshotsAndQueuedHistory()
    {
        var f = await Fixture.CreateAsync();
        f.Product.AllergenInfo = "Contains dairy";
        var order = await f.CreateOrderAsync(itemCount: 2, includeDetails: true);

        Assert.True(await f.Orders.TransitionAsync(order.Id, OrderStatus.Confirmed, "Payment confirmed", null, default));

        var tickets = await f.Db.ProductionTickets.OrderBy(x => x.ProductNameSnapshot).ToListAsync();
        Assert.Equal(2, tickets.Count);
        Assert.All(tickets, ticket =>
        {
            Assert.Equal(order.Id, ticket.OrderId);
            Assert.Equal(order.BranchId, ticket.BranchId);
            Assert.Equal(order.RequestedDate, ticket.DueDate);
            Assert.Equal(new TimeOnly(10, 0), ticket.DueTime);
            Assert.Equal(ProductionStatus.Queued, ticket.Status);
            Assert.Equal("Contains dairy", ticket.Allergens);
            Assert.Equal("Happy birthday", ticket.MessageOnCake);
            Assert.Equal("Gold accents", ticket.DesignNotes);
            Assert.Contains("Vanilla", ticket.OptionsJson);
            Assert.Contains("/uploads/reference.webp", ticket.ReferenceImagesJson);
        });
        Assert.Equal(2, await f.Db.ProductionStatusHistory.CountAsync(x => x.NewStatus == ProductionStatus.Queued));
        Assert.Equal(2, await f.Db.AuditLogs.CountAsync(x => x.Action == "production.ticket.generated"));
    }

    [Fact]
    public async Task TicketStatusFlowRecordsActorAndMovesOrderToQualityCheckWhenAllTicketsReady()
    {
        var f = await Fixture.CreateAsync(["production.manage", "production.update-own"]);
        var order = await f.CreateOrderAsync(itemCount: 2);
        Assert.True(await f.Orders.TransitionAsync(order.Id, OrderStatus.Confirmed, "Payment confirmed", null, default));
        var tickets = await f.Db.ProductionTickets.OrderBy(x => x.CreatedAt).ToListAsync();
        foreach (var ticket in tickets)
            Assert.True((await f.Production.AssignAsync(ticket.Id, new(f.UserId, f.UserId), f.UserId, default)).IsSuccess,
                $"assign failed; manage={f.Scope.HasPermission("production.manage")}; branch={await f.Scope.CanAccessAsync(ticket.BranchId, default)}");

        foreach (var status in new[] { ProductionStatus.Baking, ProductionStatus.Cooling, ProductionStatus.Decorating, ProductionStatus.Ready })
            Assert.True((await f.Production.ChangeStatusAsync(tickets[0].Id, new(status, null), f.UserId, default)).IsSuccess);
        Assert.Equal(OrderStatus.InProduction, (await f.Db.Orders.SingleAsync(x => x.Id == order.Id)).Status);
        foreach (var status in new[] { ProductionStatus.Baking, ProductionStatus.Cooling, ProductionStatus.Decorating, ProductionStatus.Ready })
            Assert.True((await f.Production.ChangeStatusAsync(tickets[1].Id, new(status, null), f.UserId, default)).IsSuccess);

        Assert.Equal(OrderStatus.QualityCheck, (await f.Db.Orders.SingleAsync(x => x.Id == order.Id)).Status);
        Assert.Equal(ProductionStatus.Ready, tickets[1].Status);
        var history = await f.Db.ProductionStatusHistory.Where(x => x.ProductionTicketId == tickets[1].Id).OrderBy(x => x.ChangedAtUtc).ToListAsync();
        Assert.Equal(new[] { ProductionStatus.Queued, ProductionStatus.Baking, ProductionStatus.Cooling, ProductionStatus.Decorating, ProductionStatus.Ready },
            history.Select(x => x.NewStatus));
        Assert.All(history.Skip(1), x => Assert.Equal(f.UserId, x.ChangedByUserId));
        Assert.Contains(await f.Db.OrderStatusHistory.ToListAsync(), x => x.NewStatus == OrderStatus.QualityCheck && x.ChangedByUserId == f.UserId);
    }

    [Fact]
    public async Task InvalidTicketTransitionsAndReasonlessHoldOrRemakeAreRejected()
    {
        var f = await Fixture.CreateAsync(["production.manage"]);
        var order = await f.CreateOrderAsync();
        Assert.True(await f.Orders.TransitionAsync(order.Id, OrderStatus.Confirmed, "Payment confirmed", null, default));
        var ticket = await f.Db.ProductionTickets.SingleAsync();
        Assert.True(f.Scope.HasPermission("production.manage"));
        Assert.True(await f.Scope.CanAccessAsync(ticket.BranchId, default));

        Assert.False(ProductionService.CanTransition(ProductionStatus.Queued, ProductionStatus.Ready));
        Assert.Equal("INVALID_TRANSITION", (await f.Production.ChangeStatusAsync(ticket.Id,
            new(ProductionStatus.Ready, null), f.UserId, default)).ErrorCode);
        Assert.Equal("REASON_REQUIRED", (await f.Production.ChangeStatusAsync(ticket.Id,
            new(ProductionStatus.OnHold, null), f.UserId, default)).ErrorCode);
        Assert.True((await f.Production.ChangeStatusAsync(ticket.Id,
            new(ProductionStatus.OnHold, "Waiting for ingredient"), f.UserId, default)).IsSuccess);
        Assert.True((await f.Production.ChangeStatusAsync(ticket.Id,
            new(ProductionStatus.Remake, "Decoration damaged"), f.UserId, default)).IsSuccess);
        Assert.True((await f.Production.ChangeStatusAsync(ticket.Id,
            new(ProductionStatus.Queued, "Remake approved"), f.UserId, default)).IsSuccess);
        var statusHistory = await f.Db.ProductionStatusHistory.Where(x => x.ProductionTicketId == ticket.Id).ToListAsync();
        Assert.Equal(new[] { ProductionStatus.Queued, ProductionStatus.OnHold, ProductionStatus.Remake, ProductionStatus.Queued },
            statusHistory.Select(x => x.NewStatus));
        Assert.All(statusHistory.Skip(1), x => Assert.Equal(f.UserId, x.ChangedByUserId));
    }

    [Fact]
    public async Task ProductionStaffOnlyListAndUpdateTicketsAssignedToThem()
    {
        var f = await Fixture.CreateAsync(["production.update-own"]);
        var firstOrder = await f.CreateOrderAsync();
        var secondOrder = await f.CreateOrderAsync();
        Assert.True(await f.Orders.TransitionAsync(firstOrder.Id, OrderStatus.Confirmed, "Paid", null, default));
        Assert.True(await f.Orders.TransitionAsync(secondOrder.Id, OrderStatus.Confirmed, "Paid", null, default));
        var tickets = await f.Db.ProductionTickets.OrderBy(x => x.CreatedAt).ToListAsync();
        tickets[0].AssignedBakerUserId = f.UserId;
        var otherUser = new User { TenantId = f.Base.TenantId, Email = "other-production@example.test",
            NormalizedEmail = "OTHER-PRODUCTION@EXAMPLE.TEST", FullName = "Other Production User", UserType = UserType.Staff };
        f.Db.Users.Add(otherUser);
        f.Db.UserBranches.Add(new UserBranch { TenantId = f.Base.TenantId, UserId = otherUser.Id, BranchId = f.Branch.Id });
        tickets[1].AssignedDecoratorUserId = otherUser.Id;
        await f.Db.SaveChangesAsync();

        var page = await f.Production.ListTicketsAsync(new(), f.UserId, default);
        var denied = await f.Production.ChangeStatusAsync(tickets[1].Id, new(ProductionStatus.Baking, null), f.UserId, default);

        Assert.Single(page!.Items);
        Assert.Equal(tickets[0].Id, page.Items[0].Id);
        Assert.Equal("FORBIDDEN", denied.ErrorCode);
    }

    [Fact]
    public async Task ProductionTicketAndHistoryAreTenantFiltered()
    {
        var f = await Fixture.CreateAsync(["production.manage"]);
        var order = await f.CreateOrderAsync(includeDetails: true);
        Assert.True(await f.Orders.TransitionAsync(order.Id, OrderStatus.Confirmed, "Paid", null, default));
        var ticket = await f.Db.ProductionTickets.SingleAsync();
        f.Tenant.Set("foreign.local", Guid.NewGuid());

        Assert.Empty(await f.Db.ProductionTickets.ToListAsync());
        Assert.Empty(await f.Db.ProductionStatusHistory.ToListAsync());
        var foreignTenantList = await f.Production.ListTicketsAsync(new(), f.UserId, default);
        Assert.Empty(foreignTenantList!.Items);
        Assert.Equal(0, foreignTenantList.TotalCount);
        foreach (var type in f.Db.Model.GetEntityTypes().Where(x => typeof(ITenantEntity).IsAssignableFrom(x.ClrType)))
            Assert.NotNull(type.GetQueryFilter());
        Assert.NotEqual(Guid.Empty, ticket.Id);
    }

    [Fact]
    public async Task DailyBakeSheetGroupsTicketsByProductSizeAndVarietyAndCapacityReportsUnits()
    {
        var f = await Fixture.CreateAsync(["production.manage"]);
        var order = await f.CreateOrderAsync(itemCount: 2, includeDetails: true);
        Assert.True(await f.Orders.TransitionAsync(order.Id, OrderStatus.Confirmed, "Paid", null, default));

        var sheet = await f.Production.GetDailyBakeSheetAsync(f.Branch.Id, order.RequestedDate, default);
        var capacity = await f.Production.GetCapacityAsync(f.Branch.Id, order.RequestedDate, default);

        var line = Assert.Single(sheet!);
        Assert.Equal("8 inch", line.Size);
        Assert.Equal("Vanilla", line.Variety);
        Assert.Equal(2, line.TotalQuantity);
        Assert.Equal(20, capacity!.CapacityUnits);
        Assert.Equal(2, capacity.BookedUnits);
        Assert.Equal(18, capacity.AvailableUnits);
    }

    private sealed class Fixture
    {
        private readonly ClaimsPrincipal _principal;
        private Fixture(OrderCreationTests.Fixture baseFixture, Guid userId, ClaimsPrincipal principal)
        {
            Base = baseFixture; UserId = userId; _principal = principal; Db = baseFixture.Db; Tenant = baseFixture.Tenant;
            Branch = baseFixture.Branch; Product = baseFixture.Product;
            var accessor = new TestHttpContextAccessor { HttpContext = new DefaultHttpContext { User = principal } };
            Scope = new BranchScope(Db, new TestUser(userId), accessor);
            var catalog = new StorefrontCatalogService(Db); var branches = new StorefrontBranchService(Db);
            Orders = new OrderService(Db, new CartService(Db, catalog, branches), catalog, branches,
                new AvailabilityService(Db, new ConfigurationBuilder().Build()), new ConfigurationBuilder().Build(), branchScope: Scope);
            Production = new ProductionService(Db, Scope, Orders);
        }
        public OrderCreationTests.Fixture Base { get; }
        public AppDbContext Db { get; }
        public TenantContext Tenant { get; }
        public Guid UserId { get; }
        public Branch Branch { get; }
        public Product Product { get; }
        public BranchScope Scope { get; }
        public OrderService Orders { get; }
        public ProductionService Production { get; }

        public static async Task<Fixture> CreateAsync(string[]? permissions = null)
        {
            var baseFixture = await OrderCreationTests.Fixture.CreateAsync();
            var userId = Guid.NewGuid();
            var claims = (permissions ?? []).Select(x => new Claim("permission", x)).Append(new Claim("permission", "branches.view"))
                .Append(new Claim("permission", "branches.view-assigned"));
            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
            var fixture = new Fixture(baseFixture, userId, principal);
            baseFixture.Db.Users.Add(new User { TenantId = baseFixture.TenantId, Id = userId, Email = "production@example.test",
                NormalizedEmail = "PRODUCTION@EXAMPLE.TEST", FullName = "Production User", UserType = UserType.Staff });
            baseFixture.Db.UserBranches.Add(new UserBranch { TenantId = baseFixture.TenantId, UserId = userId, BranchId = baseFixture.Branch.Id });
            await baseFixture.Db.SaveChangesAsync();
            return fixture;
        }

        public async Task<Order> CreateOrderAsync(int itemCount = 1, bool includeDetails = false)
        {
            Product.AllergenInfo = "Contains dairy";
            var order = new Order { TenantId = Base.TenantId, BranchId = Branch.Id, OrderNumber = $"CC-2026-{Guid.NewGuid():N}"[..15],
                IdempotencyKey = Guid.NewGuid().ToString("N"), IdempotencyScopeHash = Guid.NewGuid().ToString("N"),
                CheckoutRequestHash = Guid.NewGuid().ToString("N"), SourceCartId = Guid.NewGuid(), Status = OrderStatus.PendingPayment,
                RequestedDate = Base.Request.RequestedDate, TimeSlotId = Base.Request.TimeSlotId, FulfilmentType = "pickup", GrandTotal = 1000m };
            Db.Orders.Add(order);
            for (var i = 0; i < itemCount; i++)
            {
                var item = new OrderItem { TenantId = Base.TenantId, OrderId = order.Id, ProductId = Product.Id,
                    ProductNameSnapshot = Product.Name, ProductSlugSnapshot = Product.Slug, Quantity = 1,
                    UnitPriceSnapshot = Product.BasePrice, LineTotalSnapshot = Product.BasePrice,
                    MessageOnCake = includeDetails ? "Happy birthday" : null, DesignNotes = includeDetails ? "Gold accents" : null };
                Db.OrderItems.Add(item);
                if (includeDetails)
                {
                    Db.OrderItemOptions.AddRange(
                        new OrderItemOption { TenantId = Base.TenantId, OrderItemId = item.Id, GroupNameSnapshot = "Size", ValueNameSnapshot = "8 inch", KindSnapshot = "Size" },
                        new OrderItemOption { TenantId = Base.TenantId, OrderItemId = item.Id, GroupNameSnapshot = "Flavour", ValueNameSnapshot = "Vanilla", KindSnapshot = "Variety" });
                    Db.OrderAttachments.Add(new OrderAttachment { TenantId = Base.TenantId, OrderId = order.Id, OrderItemId = item.Id,
                        Url = "/uploads/reference.webp", Kind = "ReferenceImage" });
                }
            }
            Db.CapacityReservations.Add(new CapacityReservation { TenantId = Base.TenantId, OrderId = order.Id,
                BranchId = Branch.Id, RequestedDate = order.RequestedDate, TimeSlotId = order.TimeSlotId,
                ProductionUnits = itemCount, OrderCount = 1, ExpiresAtUtc = DateTime.UtcNow.AddHours(1),
                Status = CapacityReservationStatus.Active });
            await Db.SaveChangesAsync();
            return order;
        }
    }

    private sealed class TestUser(Guid id) : ICurrentUser { public string? UserId => id.ToString(); }
    private sealed class TestHttpContextAccessor : IHttpContextAccessor { public HttpContext? HttpContext { get; set; } }
}
