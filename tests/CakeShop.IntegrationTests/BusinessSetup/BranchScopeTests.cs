using System.Security.Claims;
using CakeShop.Application.Abstractions;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.IntegrationTests.BusinessSetup;

public sealed class BranchScopeTests
{
    [Fact]
    public async Task BranchManagerOnlySeesAssignedBranches()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var assigned = new Branch { TenantId = tenantId, Name = "Assigned", Code = "A" };
        var unassigned = new Branch { TenantId = tenantId, Name = "Unassigned", Code = "B" };
        using var tenant = new TenantContext();
        tenant.Set("scope.local", tenantId);
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"branch-scope-{Guid.NewGuid():N}").Options;
        await using var db = new AppDbContext(options, tenant, new TestCurrentUser(userId.ToString()));
        db.Branches.AddRange(assigned, unassigned);
        await db.SaveChangesAsync();
        db.UserBranches.Add(new UserBranch { TenantId = tenantId, UserId = userId, BranchId = assigned.Id });
        await db.SaveChangesAsync();

        var httpContext = new DefaultHttpContext();
        httpContext.User = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim("permission", "branches.view"),
            new Claim("permission", "branches.view-assigned"),
            new Claim("permission", "branches.manage")
        }, "test"));
        var accessor = new HttpContextAccessor { HttpContext = httpContext };
        var scope = new BranchScope(db, new TestCurrentUser(userId.ToString()), accessor);

        Assert.Equal(new[] { assigned.Id }, await scope.Apply(db.Branches).Select(branch => branch.Id).ToArrayAsync());
        Assert.True(await scope.CanManageBranchAsync(assigned.Id, CancellationToken.None));
        Assert.False(await scope.CanManageBranchAsync(unassigned.Id, CancellationToken.None));
    }

    [Fact]
    public async Task DeactivationIsBlockedWhileBranchHasOpenOrders()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var branch = new Branch { TenantId = tenantId, Name = "Open orders", Code = "OPEN", IsActive = true };
        using var tenant = new TenantContext();
        tenant.Set("scope.local", tenantId);
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"branch-open-order-{Guid.NewGuid():N}").Options;
        await using var db = new AppDbContext(options, tenant, new TestCurrentUser(userId.ToString()));
        db.Branches.Add(branch);
        await db.SaveChangesAsync();
        db.Orders.Add(new Order
        {
            TenantId = tenantId,
            BranchId = branch.Id,
            OrderNumber = "OPEN-001",
            IdempotencyKey = "open-order",
            IdempotencyScopeHash = "scope",
            CheckoutRequestHash = "request",
            Status = OrderStatus.InProduction
        });
        await db.SaveChangesAsync();

        var httpContext = new DefaultHttpContext();
        httpContext.User = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim("permission", "branches.view-all"),
            new Claim("permission", "branches.manage-all"),
            new Claim("permission", "branches.manage")
        }, "test"));
        var scope = new BranchScope(db, new TestCurrentUser(userId.ToString()), new HttpContextAccessor { HttpContext = httpContext });
        var service = new BranchService(db, scope);

        var result = await service.SetActiveAsync(branch.Id, false, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("BRANCH_HAS_OPEN_ORDERS", result.ErrorCode);
        Assert.True((await db.Branches.SingleAsync(item => item.Id == branch.Id)).IsActive);
    }

    private sealed class TestCurrentUser(string? userId) : ICurrentUser
    {
        public string? UserId => userId;
    }
}
