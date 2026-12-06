using CakeShop.Application.Abstractions;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Identity;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Seeding;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CakeShop.IntegrationTests.Storefront;

public sealed class DemoIdentityAndOrdersSeederTests
{
    [Fact]
    public async Task DevelopmentDemoSeedProvidesSharedCustomerRolesAndEveryOrderStatus()
    {
        var tenantContext = new TenantContext();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"demo-seed-{Guid.NewGuid():N}").Options;
        await using var db = new AppDbContext(options, tenantContext, new TestUser());
        var first = new Tenant { Name = "Cakes & Cream Demo", Slug = "cakes-cream-demo" };
        var second = new Tenant { Name = "Sugar Bloom Demo", Slug = "sugar-bloom-demo" };
        db.Tenants.AddRange(first, second);
        await db.SaveChangesAsync();
        await SeedStoreAsync(first, "cakesandcream.local");
        await SeedStoreAsync(second, "sugarbloom.local");
        await new TenantPermissionSeeder(db, tenantContext).SeedDefaultsForAllTenantsAsync(default);
        tenantContext.Set("cakesandcream.local", first.Id);
        var financeRole = await db.Roles.SingleAsync(role => role.Code == "finance-manager");
        var expensePermission = await db.Permissions.SingleAsync(permission => permission.Code == "expenses.manage");
        var staleFinanceGrant = await db.RolePermissions.SingleAsync(grant => grant.RoleId == financeRole.Id && grant.PermissionId == expensePermission.Id);
        db.RolePermissions.Remove(staleFinanceGrant);
        await db.SaveChangesAsync();
        await new TenantPermissionSeeder(db, tenantContext).SeedDefaultsForTenantAsync(first.Id, "cakesandcream.local", default);
        Assert.True(await db.RolePermissions.AnyAsync(grant => grant.RoleId == financeRole.Id && grant.PermissionId == expensePermission.Id));
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Seeding:TestPassword"] = "Test@12345!",
            ["DemoData:Password"] = "CakeShopLocal!2026"
        }).Build();
        await new DemoIdentityAndOrdersSeeder(db, tenantContext, new PasswordHasher<User>(),
            new PasswordHasher<CustomerAccount>(), configuration, new TestHostEnvironment()).SeedAsync(default);
        var orderCountBeforeReseed = await db.Orders.IgnoreQueryFilters().CountAsync();
        await new DemoIdentityAndOrdersSeeder(db, tenantContext, new PasswordHasher<User>(),
            new PasswordHasher<CustomerAccount>(), configuration, new TestHostEnvironment()).SeedAsync(default);
        Assert.Equal(orderCountBeforeReseed, await db.Orders.IgnoreQueryFilters().CountAsync());

        Assert.Equal(6, await db.CustomerAccounts.CountAsync());
        tenantContext.Set("cakesandcream.local", first.Id);
        Assert.Equal(TenantPermissionCatalog.DefaultRoles.Count + NamedStaffCount, await db.Users.CountAsync(x => x.UserType == UserType.Staff));
        Assert.Equal(TenantPermissionCatalog.DefaultRoles.Count + NamedStaffCount, await db.UserRoles.CountAsync());
        tenantContext.Set("sugarbloom.local", second.Id);
        Assert.Equal(TenantPermissionCatalog.DefaultRoles.Count + NamedStaffCount, await db.Users.CountAsync(x => x.UserType == UserType.Staff));
        Assert.Equal(TenantPermissionCatalog.DefaultRoles.Count + NamedStaffCount, await db.UserRoles.CountAsync());
        tenantContext.Set("localhost", null, isPlatformContext: true);
        Assert.Equal(2, await db.Users.CountAsync(x => x.UserType == UserType.Platform));
        Assert.Single(await db.Users.Where(x => x.PlatformRole == "SuperAdmin").ToListAsync());
        Assert.Single(await db.Users.Where(x => x.PlatformRole == "Support").ToListAsync());

        tenantContext.Set("cakesandcream.local", first.Id);
        var legacyAccount = await db.CustomerAccounts.SingleAsync(x => x.NormalizedEmail == "DEMO.CUSTOMER@EXAMPLE.TEST");
        var firstMembership = await db.Customers.SingleAsync(x => x.CustomerAccountId == legacyAccount.Id);
        Assert.Equal("DEMO.CUSTOMER@EXAMPLE.TEST", await db.CustomerAccounts.Where(x => x.NormalizedEmail == "DEMO.CUSTOMER@EXAMPLE.TEST").Select(x => x.NormalizedEmail).SingleAsync());
        var firstStatuses = (await db.Orders.Select(x => x.Status).ToListAsync()).ToHashSet();
        Assert.Equal(Enum.GetValues<OrderStatus>().ToHashSet(), firstStatuses);
        Assert.Equal(Enum.GetValues<OrderStatus>().Length * 4, await db.Orders.CountAsync());
        Assert.Equal(Enum.GetValues<OrderStatus>().ToHashSet(), (await db.Orders.Select(x => x.Status).ToListAsync()).ToHashSet());
        Assert.Contains(await db.Orders.Select(x => x.FulfilmentType).ToListAsync(), x => x == "pickup");
        Assert.Contains(await db.Orders.Select(x => x.FulfilmentType).ToListAsync(), x => x == "delivery");
        foreach (var status in Enum.GetValues<OrderStatus>())
            Assert.Equal(new[] { "delivery", "pickup" }, await db.Orders.Where(x => x.Status == status)
                .Select(x => x.FulfilmentType).Distinct().OrderBy(x => x).ToArrayAsync());

        tenantContext.Set("sugarbloom.local", second.Id);
        var secondMembership = await db.Customers.SingleAsync(x => x.CustomerAccountId == legacyAccount.Id);
        var secondStatuses = (await db.Orders.Select(x => x.Status).ToListAsync()).ToHashSet();
        Assert.NotEqual(firstMembership.Id, secondMembership.Id);
        Assert.Equal(firstMembership.CustomerAccountId, secondMembership.CustomerAccountId);
        Assert.Equal(Enum.GetValues<OrderStatus>().ToHashSet(), secondStatuses);
        Assert.Equal(Enum.GetValues<OrderStatus>().Length * 4, await db.Orders.CountAsync());
        var sharedAccount = await db.CustomerAccounts.SingleAsync(x => x.NormalizedEmail == "SHARED.CUSTOMER@EXAMPLE.TEST");
        Assert.Single(await db.Customers.Where(x => x.CustomerAccountId == sharedAccount.Id).ToListAsync());
        Assert.Contains(await db.Orders.Select(x => x.OrderNumber).ToListAsync(), n => n.StartsWith("SHARED-", StringComparison.Ordinal));
        var customer2Account = await db.CustomerAccounts.SingleAsync(x => x.NormalizedEmail == "CUSTOMER2@ABC.TEST");
        var customer2 = await db.Customers.SingleAsync(x => x.CustomerAccountId == customer2Account.Id);
        Assert.Equal(6000m, await db.WalletAccounts.Where(x => x.CustomerId == customer2.Id).Select(x => x.Balance).SingleAsync());
        var staffHasher = new PasswordHasher<User>();
        var owner = await db.Users.SingleAsync(x => x.NormalizedEmail == "OWNER@ABC.TEST");
        Assert.NotEqual(PasswordVerificationResult.Failed,
            staffHasher.VerifyHashedPassword(owner, owner.PasswordHash, "Test@12345!"));
        Assert.Equal(14, NamedStaffCount);

        async Task SeedStoreAsync(Tenant tenant, string host)
        {
            tenantContext.Set(host, tenant.Id);
            var branch = new Branch { Name = $"{tenant.Name} Branch", Code = "MAIN" };
            var product = new Product { Name = "Demo cake", Slug = "demo-cake", Sku = $"DEMO-{tenant.Id:N}", BasePrice = 25000m };
            db.AddRange(branch, product);
            await db.SaveChangesAsync();
            db.TimeSlots.Add(new TimeSlot { BranchId = branch.Id, StartsAt = new TimeOnly(10, 0), EndsAt = new TimeOnly(11, 0), MaxOrders = 20 });
            await db.SaveChangesAsync();
        }
    }

    private const int NamedStaffCount = 14;

    private sealed class TestUser : ICurrentUser { public string? UserId => null; }
}
