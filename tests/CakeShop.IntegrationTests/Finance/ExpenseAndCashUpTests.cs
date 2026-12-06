using System.Security.Claims;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Finance;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure.Finance;
using CakeShop.Infrastructure.Files;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.IntegrationTests.Finance;

public sealed class ExpenseAndCashUpTests
{
    [Fact]
    public async Task ExpenseAboveConfiguredLimitRequiresApprovalAndApprovalPostsLedgerOnce()
    {
        var f = await Fixture.CreateAsync();
        f.Db.TenantSettings.Add(new TenantSetting { Key = "ExpenseApprovalLimit", Value = "100" });
        var category = f.AddCategory("ingredients"); await f.Db.SaveChangesAsync();
        var submitter = Guid.NewGuid();
        var service = f.Expenses(submitter);
        var result = await service.CreateAsync(new(f.Branch.Id, category.Id, 150m, DateOnly.FromDateTime(DateTime.UtcNow), "Vendor", null), default);
        Assert.True(result.IsSuccess);
        Assert.Equal(ExpenseStatus.Pending, result.Value!.Status);
        Assert.Empty(await f.Db.LedgerEntries.ToListAsync());
        Assert.Equal("SELF_APPROVAL_BLOCKED", (await service.DecideAsync(result.Value.Id, true, null, default)).ErrorCode);

        var approverService = f.Expenses(Guid.NewGuid());
        var approved = await approverService.DecideAsync(result.Value.Id, true, "Invoice checked", default);
        Assert.True(approved.IsSuccess);
        Assert.Equal(ExpenseStatus.Approved, approved.Value!.Status);
        Assert.NotNull(approved.Value.ApprovedByUserId);
        Assert.Equal(2, await f.Db.LedgerEntries.CountAsync(x => x.ExpenseId == result.Value.Id));
        await new LedgerService(f.Db).PostExpenseAsync(await f.Db.Expenses.SingleAsync(x => x.Id == result.Value.Id), category, default);
        await f.Db.SaveChangesAsync();
        Assert.Equal(2, await f.Db.LedgerEntries.CountAsync(x => x.ExpenseId == result.Value.Id));
    }

    [Fact]
    public async Task ExpenseBelowApprovalLimitIsApprovedAndReceiptIsTenantPrefixed()
    {
        var f = await Fixture.CreateAsync();
        var category = f.AddCategory("packaging"); await f.Db.SaveChangesAsync();
        var result = await f.Expenses(Guid.NewGuid()).CreateAsync(new(f.Branch.Id, category.Id, 25m,
            DateOnly.FromDateTime(DateTime.UtcNow), "Box vendor", "Cake boxes", "Bank"), default);
        Assert.True(result.IsSuccess);
        Assert.Equal(ExpenseStatus.Approved, result.Value!.Status);
        Assert.Equal(2, await f.Db.LedgerEntries.CountAsync(x => x.ExpenseId == result.Value.Id));

        var root = Path.Combine(Path.GetTempPath(), "cakeshop-expense-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var files = new LocalFileStorage(root);
            var content = new MemoryStream([137, 80, 78, 71, 13, 10, 26, 10]);
            var uploaded = await f.Expenses(Guid.NewGuid(), files).UploadReceiptAsync(result.Value.Id, content, "receipt.png", default);
            Assert.True(uploaded.IsSuccess);
            var storedExpense = await f.Db.Expenses.SingleAsync(x => x.Id == result.Value.Id);
            Assert.StartsWith($"tenants/{f.TenantId:N}/expense-receipts/",
                storedExpense.ReceiptStorageKey!.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase);
            Assert.Equal("receipt.png", uploaded.Value!.ReceiptFileName);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task CashUpExpectedAmountAddsCashAndPosAndSubtractsCashRefundsForTheDay()
    {
        var f = await Fixture.CreateAsync();
        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        var midnight = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var order = new Order { TenantId = f.TenantId, BranchId = f.Branch.Id, OrderNumber = "CASHUP-1", GrandTotal = 2000m };
        f.Db.Orders.Add(order);
        f.Db.Payments.AddRange(
            Payment(order.Id, PaymentMethod.Cash, 500m, midnight.AddHours(8)),
            Payment(order.Id, PaymentMethod.Pos, 200m, midnight.AddHours(9)),
            Payment(order.Id, PaymentMethod.BankTransfer, 999m, midnight.AddHours(10)));
        var cash = Payment(order.Id, PaymentMethod.Cash, 75m, midnight.AddHours(11));
        var bank = Payment(order.Id, PaymentMethod.BankTransfer, 20m, midnight.AddHours(11));
        f.Db.Payments.AddRange(cash, bank);
        f.Db.RefundRecords.AddRange(
            new RefundRecord { TenantId = f.TenantId, OrderId = order.Id, PaymentId = cash.Id, Amount = 75m,
                Reason = "Cash return", Status = RefundRecordStatus.Paid, ExecutionMethod = "Cash", ProcessedAtUtc = midnight.AddHours(12) },
            new RefundRecord { TenantId = f.TenantId, OrderId = order.Id, PaymentId = bank.Id, Amount = 20m,
                Reason = "Bank return", Status = RefundRecordStatus.Paid, ExecutionMethod = "BankTransfer", ProcessedAtUtc = midnight.AddHours(12) });
        await f.Db.SaveChangesAsync();

        var result = await f.CashUps(Guid.NewGuid()).CloseAsync(new(f.Branch.Id, day, 620m), default);
        Assert.True(result.IsSuccess);
        Assert.Equal(700m, result.Value!.ExpectedCash);
        Assert.Equal(-80m, result.Value.Variance);
        Assert.Equal("Closed", result.Value.Status);
    }

    [Fact]
    public async Task VarianceAboveThresholdRequiresFinanceApproval()
    {
        var f = await Fixture.CreateAsync();
        f.Db.TenantSettings.Add(new TenantSetting { Key = "CashUpVarianceApprovalThreshold", Value = "10" });
        await f.Db.SaveChangesAsync();
        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        var service = f.CashUps(Guid.NewGuid());
        var closed = await service.CloseAsync(new(f.Branch.Id, day, 100m), default);
        Assert.True(closed.IsSuccess);
        Assert.Equal("PendingApproval", closed.Value!.Status);
        Assert.Equal(100m, closed.Value.Variance);
        var approved = await f.CashUps(Guid.NewGuid()).ApproveAsync(closed.Value.Id, "Count verified", default);
        Assert.True(approved.IsSuccess);
        Assert.Equal("Approved", approved.Value!.Status);
        Assert.NotNull(approved.Value.ApprovedByUserId);
    }

    [Fact]
    public async Task BranchAssignedFinanceOnlyListsItsOwnExpensesAndCashUps()
    {
        var f = await Fixture.CreateAsync();
        var category = f.AddCategory("other");
        var otherBranch = new Branch { TenantId = f.TenantId, Name = "Other", Code = "OTHER" };
        f.Db.Branches.Add(otherBranch);
        f.Db.Expenses.AddRange(new Expense { TenantId = f.TenantId, BranchId = f.Branch.Id, ExpenseCategoryId = category.Id,
                Amount = 10m, ExpenseDate = new(2026, 11, 15), Vendor = "A", Status = ExpenseStatus.Pending },
            new Expense { TenantId = f.TenantId, BranchId = otherBranch.Id, ExpenseCategoryId = category.Id,
                Amount = 20m, ExpenseDate = new(2026, 11, 15), Vendor = "B", Status = ExpenseStatus.Pending });
        f.Db.CashUps.AddRange(new CashUp { TenantId = f.TenantId, BranchId = f.Branch.Id, BusinessDate = new(2026, 11, 15) },
            new CashUp { TenantId = f.TenantId, BranchId = otherBranch.Id, BusinessDate = new(2026, 11, 15) });
        var assignedUser = Guid.NewGuid();
        f.Db.UserBranches.Add(new UserBranch { TenantId = f.TenantId, UserId = assignedUser, BranchId = f.Branch.Id });
        await f.Db.SaveChangesAsync();
        var assignedExpenses = await f.Expenses(assignedUser, scoped: true).ListAsync(null, null, null, null, null, 1, 50, default);
        var assignedCashUps = await f.CashUps(assignedUser, scoped: true).ListAsync(null, null, null, null, 1, 50, default);
        Assert.Single(assignedExpenses.Items);
        Assert.Equal(f.Branch.Id, assignedExpenses.Items[0].BranchId);
        Assert.Single(assignedCashUps.Items);
        Assert.Equal(f.Branch.Id, assignedCashUps.Items[0].BranchId);
    }

    [Fact]
    public async Task ExpenseAndCashUpFiltersHideRowsFromAnotherTenant()
    {
        var f = await Fixture.CreateAsync();
        var category = f.AddCategory("utilities");
        f.Db.Expenses.Add(new Expense { TenantId = f.TenantId, BranchId = f.Branch.Id, ExpenseCategoryId = category.Id,
            Amount = 10m, ExpenseDate = new(2026, 11, 15), Vendor = "Utility", Status = ExpenseStatus.Approved });
        f.Db.CashUps.Add(new CashUp { TenantId = f.TenantId, BranchId = f.Branch.Id, BusinessDate = new(2026, 11, 15) });
        await f.Db.SaveChangesAsync();
        var otherTenant = new TenantContext(); otherTenant.Set("other.local", Guid.NewGuid());
        await using var otherDb = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(f.Name).Options,
            otherTenant, new TestUser(Guid.NewGuid().ToString()));
        Assert.Empty(await otherDb.Expenses.ToListAsync());
        Assert.Empty(await otherDb.CashUps.ToListAsync());
        Assert.Empty(await otherDb.ExpenseCategories.ToListAsync());
    }

    private static Payment Payment(Guid orderId, PaymentMethod method, decimal amount, DateTime confirmedAt) => new()
    {
        OrderId = orderId, Method = method, Provider = "manual", Reference = Guid.NewGuid().ToString("N"),
        Amount = amount, Currency = "NGN", Status = PaymentState.Confirmed, ConfirmedAtUtc = confirmedAt
    };

    private sealed class Fixture(string name, Guid tenantId, TenantContext tenant, AppDbContext db, Branch branch)
    {
        public string Name { get; } = name;
        public Guid TenantId { get; } = tenantId;
        public TenantContext Tenant { get; } = tenant;
        public AppDbContext Db { get; } = db;
        public Branch Branch { get; } = branch;
        public ExpenseCategory AddCategory(string code)
        {
            var category = new ExpenseCategory { TenantId = TenantId, Name = code, Code = code };
            Db.ExpenseCategories.Add(category);
            return category;
        }

        public ExpenseService Expenses(Guid userId, IFileStorage? storage = null, bool scoped = false) =>
            new(Db, BranchScopeFor(userId, scoped), new TestUser(userId.ToString()), storage ?? new LocalFileStorage(Path.GetTempPath()), new LedgerService(Db));
        public CashUpService CashUps(Guid userId, bool scoped = false) =>
            new(Db, BranchScopeFor(userId, scoped), new TestUser(userId.ToString()));
        public BranchScope BranchScopeFor(Guid userId, bool scoped)
        {
            var principal = new ClaimsPrincipal(new ClaimsIdentity(scoped
                ? [new Claim("permission", "finance.view-branch"), new Claim("permission", "branches.view")]
                : [new Claim("permission", "finance.view"), new Claim("permission", "finance.manage"), new Claim("permission", "branches.view-all")], "test"));
            return new BranchScope(Db, new TestUser(userId.ToString()), new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = principal } });
        }

        public static async Task<Fixture> CreateAsync()
        {
            var tenantId = Guid.NewGuid(); var tenant = new TenantContext(); tenant.Set("expense.local", tenantId);
            var name = "finance-ops-" + Guid.NewGuid().ToString("N");
            var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(name).Options,
                tenant, new TestUser(Guid.NewGuid().ToString()));
            var branch = new Branch { TenantId = tenantId, Name = "Main", Code = "MAIN" };
            db.Branches.Add(branch); await db.SaveChangesAsync();
            await LedgerService.SeedChartAsync(db, tenantId, default);
            return new(name, tenantId, tenant, db, branch);
        }
    }

    private sealed class TestUser(string? userId) : ICurrentUser { public string? UserId { get; } = userId; }
}
