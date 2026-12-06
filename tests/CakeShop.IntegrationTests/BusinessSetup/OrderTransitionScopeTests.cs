using System.Security.Claims;
using CakeShop.Application.Abstractions;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Storefront;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CakeShop.IntegrationTests.BusinessSetup;

public sealed class OrderTransitionScopeTests
{
    [Fact]
    public async Task AssignedStaffTransitionRequiresPermissionAndWritesHistoryAndAudit()
    {
        var fixture = await Fixture.CreateAsync(["production.manage"]);
        fixture.Db.Orders.Add(fixture.Order);
        fixture.Db.UserBranches.Add(new UserBranch { TenantId = fixture.TenantId, UserId = fixture.UserId, BranchId = fixture.Branch.Id });
        await fixture.Db.SaveChangesAsync();
        Assert.True(fixture.Scope.HasPermission("production.manage"));
        Assert.True(await fixture.Scope.CanAccessAsync(fixture.Branch.Id, default));

        var result = await fixture.Service.TransitionAsStaffAsync(fixture.Order.Id, OrderStatus.InProduction,
            "Start production", fixture.UserId, default);

        Assert.Equal(OrderTransitionResult.Success, result);
        Assert.Equal(OrderStatus.InProduction, fixture.Order.Status);
        var history = await fixture.Db.OrderStatusHistory.SingleAsync();
        Assert.Equal(OrderStatus.Confirmed, history.PreviousStatus);
        Assert.Equal(OrderStatus.InProduction, history.NewStatus);
        Assert.Equal(fixture.UserId, history.ChangedByUserId);
        Assert.Contains(await fixture.Db.AuditLogs.ToListAsync(), x => x.Action == "order.status.changed" && x.UserId == fixture.UserId);
    }

    [Fact]
    public async Task StaffWithoutTransitionPermissionIsDenied()
    {
        var fixture = await Fixture.CreateAsync(["orders.manage"]);
        fixture.Db.Orders.Add(fixture.Order);
        fixture.Db.UserBranches.Add(new UserBranch { TenantId = fixture.TenantId, UserId = fixture.UserId, BranchId = fixture.Branch.Id });
        await fixture.Db.SaveChangesAsync();

        var result = await fixture.Service.TransitionAsStaffAsync(fixture.Order.Id, OrderStatus.InProduction,
            "Start production", fixture.UserId, default);

        Assert.Equal(OrderTransitionResult.Forbidden, result);
        Assert.Equal(OrderStatus.Confirmed, fixture.Order.Status);
        Assert.Empty(await fixture.Db.OrderStatusHistory.ToListAsync());
    }

    [Fact]
    public async Task StaffCannotTransitionAnOrderOutsideAssignedBranch()
    {
        var fixture = await Fixture.CreateAsync(["production.manage"]);
        var otherBranch = new Branch { TenantId = fixture.TenantId, Name = "Unassigned", Code = "OTHER" };
        fixture.Db.Branches.Add(otherBranch);
        fixture.Order.BranchId = otherBranch.Id;
        fixture.Db.Orders.Add(fixture.Order);
        fixture.Db.UserBranches.Add(new UserBranch { TenantId = fixture.TenantId, UserId = fixture.UserId, BranchId = fixture.Branch.Id });
        await fixture.Db.SaveChangesAsync();

        var result = await fixture.Service.TransitionAsStaffAsync(fixture.Order.Id, OrderStatus.InProduction,
            "Start production", fixture.UserId, default);

        Assert.Equal(OrderTransitionResult.Forbidden, result);
        Assert.Equal(OrderStatus.Confirmed, fixture.Order.Status);
    }

    [Fact]
    public async Task TenantFilterHidesForeignOrdersFromStaffTransition()
    {
        var fixture = await Fixture.CreateAsync(["production.manage"]);
        fixture.Db.Orders.Add(fixture.Order);
        fixture.Db.UserBranches.Add(new UserBranch { TenantId = fixture.TenantId, UserId = fixture.UserId, BranchId = fixture.Branch.Id });
        await fixture.Db.SaveChangesAsync();
        fixture.Tenant.Set("other.local", Guid.NewGuid());

        var result = await fixture.Service.TransitionAsStaffAsync(fixture.Order.Id, OrderStatus.InProduction,
            "Start production", fixture.UserId, default);

        Assert.Equal(OrderTransitionResult.NotFound, result);
        Assert.Equal(OrderStatus.Confirmed, fixture.Order.Status);
    }

    private sealed class Fixture
    {
        private Fixture(TenantContext tenant, AppDbContext db, Guid tenantId, Guid userId, Branch branch,
            Order order, OrderService service, BranchScope scope)
        { Tenant = tenant; Db = db; TenantId = tenantId; UserId = userId; Branch = branch; Order = order; Service = service; Scope = scope; }
        public TenantContext Tenant { get; }
        public AppDbContext Db { get; }
        public Guid TenantId { get; }
        public Guid UserId { get; }
        public Branch Branch { get; }
        public Order Order { get; }
        public OrderService Service { get; }
        public BranchScope Scope { get; }

        public static async Task<Fixture> CreateAsync(string[] permissions)
        {
            var tenantId = Guid.NewGuid(); var userId = Guid.NewGuid();
            var tenant = new TenantContext(); tenant.Set("orders.local", tenantId);
            var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"order-transition-{Guid.NewGuid():N}").Options;
            var currentUser = new TestCurrentUser(userId.ToString());
            var db = new AppDbContext(options, tenant, currentUser);
            var branch = new Branch { TenantId = tenantId, Name = "Main", Code = "MAIN" };
            var order = new Order { TenantId = tenantId, BranchId = branch.Id, OrderNumber = "CC-2026-001", Status = OrderStatus.Confirmed,
                IdempotencyKey = "test", IdempotencyScopeHash = "scope", CheckoutRequestHash = "request", SourceCartId = Guid.NewGuid(),
                RequestedDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)), TimeSlotId = Guid.NewGuid(), FulfilmentType = "pickup" };
            db.Branches.Add(branch); await db.SaveChangesAsync();
            var claims = permissions.Select(x => new Claim("permission", x)).Append(new Claim("permission", "branches.view"))
                .Append(new Claim("permission", "branches.view-assigned"));
            var accessor = new TestHttpContextAccessor { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test")) } };
            var scope = new BranchScope(db, currentUser, accessor);
            var catalog = new StorefrontCatalogService(db); var branchService = new StorefrontBranchService(db);
            var service = new OrderService(db, new CartService(db, catalog, branchService), catalog, branchService,
                new AvailabilityService(db, new ConfigurationBuilder().Build()), new ConfigurationBuilder().Build(), branchScope: scope);
            return new Fixture(tenant, db, tenantId, userId, branch, order, service, scope);
        }
    }

    private sealed class TestCurrentUser(string? userId) : ICurrentUser
    {
        public string? UserId => userId;
    }

    private sealed class TestHttpContextAccessor : IHttpContextAccessor
    {
        public HttpContext? HttpContext { get; set; }
    }
}
