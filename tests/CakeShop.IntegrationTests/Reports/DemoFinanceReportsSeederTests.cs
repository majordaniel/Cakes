using CakeShop.Application.Abstractions;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Finance;
using CakeShop.Infrastructure.Identity;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Seeding;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CakeShop.IntegrationTests.Reports;

public sealed class DemoFinanceReportsSeederTests
{
    [Fact]
    public async Task DevelopmentSeedDistributesOrdersAndBalancedFinanceActivityAcrossThreeBranches()
    {
        var tenantContext = new TenantContext();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"demo-report-seed-{Guid.NewGuid():N}").Options;
        await using var db = new AppDbContext(options, tenantContext, new TestUser());
        var tenant = new Tenant { Name = "Cakes & Cream Demo", Slug = "cakes-cream-demo" };
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync();
        tenantContext.Set("cakesandcream.local", tenant.Id);
        var branches = new[]
        {
            new Branch { TenantId = tenant.Id, Name = "Ikeja", Code = "IKEJA", AcceptsPickup = true, AcceptsDelivery = true },
            new Branch { TenantId = tenant.Id, Name = "Lekki", Code = "LEKKI", AcceptsPickup = true, AcceptsDelivery = true },
            new Branch { TenantId = tenant.Id, Name = "Surulere", Code = "SURULERE", AcceptsPickup = true, AcceptsDelivery = false }
        };
        db.Branches.AddRange(branches);
        db.Products.Add(new Product { TenantId = tenant.Id, Name = "Demo cake", Slug = "demo-cake", Sku = "DEMO-REPORT-CAKE", BasePrice = 25000m });
        db.ExpenseCategories.AddRange(
            new ExpenseCategory { TenantId = tenant.Id, Name = "Ingredients", Code = "ingredients", IsActive = true },
            new ExpenseCategory { TenantId = tenant.Id, Name = "Utilities", Code = "utilities", IsActive = true });
        await db.SaveChangesAsync();
        foreach (var branch in branches)
            db.TimeSlots.Add(new TimeSlot { TenantId = tenant.Id, BranchId = branch.Id, StartsAt = new TimeOnly(10, 0), EndsAt = new TimeOnly(11, 0), MaxOrders = 20 });
        await db.SaveChangesAsync();
        await new TenantPermissionSeeder(db, tenantContext).SeedDefaultsForAllTenantsAsync(default);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection().Build();
        await new DemoIdentityAndOrdersSeeder(db, tenantContext, new PasswordHasher<User>(), new PasswordHasher<CustomerAccount>(), configuration, new TestHostEnvironment()).SeedAsync(default);
        await new DemoFinanceReportsSeeder(db, tenantContext, new LedgerService(db), new TestHostEnvironment()).SeedAsync(default);
        var operationsSeeder = new DemoOperationsSeeder(db, tenantContext, new LedgerService(db), new TestHostEnvironment());
        await operationsSeeder.SeedAsync(default);
        await operationsSeeder.SeedAsync(default);
        tenantContext.Set("cakesandcream.local", tenant.Id);

        Assert.Single(await db.OrderCancellationRequests.ToListAsync());
        Assert.Single(await db.OrderIssueReports.ToListAsync());
        Assert.Single(await db.CustomerReviews.ToListAsync());
        Assert.Equal(2, await db.WalletAccounts.CountAsync());
        Assert.Single(await db.ProductionTickets.ToListAsync());
        Assert.Equal(2, await db.CollectionRecords.CountAsync());
        Assert.Single(await db.Deliveries.ToListAsync());
        Assert.True(await db.LedgerEntries.AnyAsync(x => x.SourceType == "WalletIssue"));

        foreach (var branch in branches)
        {
            Assert.True(await db.Orders.AnyAsync(x => x.BranchId == branch.Id), $"No seeded order for branch {branch.Code} ({branch.Id}).");
            Assert.True(await db.Expenses.AnyAsync(x => x.BranchId == branch.Id && x.Status == Domain.Enums.ExpenseStatus.Approved));
            Assert.True(await db.LedgerEntries.AnyAsync(x => x.BranchId == branch.Id && x.SourceType == "Payment"));
            Assert.True(await db.LedgerEntries.AnyAsync(x => x.BranchId == branch.Id && x.SourceType == "Expense"));
        }
        var postings = await db.LedgerEntries.GroupBy(x => x.PostingKey)
            .Select(group => new { Debits = group.Sum(x => x.Debit), Credits = group.Sum(x => x.Credit) }).ToListAsync();
        Assert.All(postings, posting => Assert.Equal(posting.Debits, posting.Credits));
    }

    private sealed class TestUser : ICurrentUser { public string? UserId => null; }
}
