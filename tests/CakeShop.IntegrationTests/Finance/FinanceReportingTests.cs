using System.Security.Claims;
using System.Text;
using CakeShop.Application.Abstractions;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure.Finance;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.IntegrationTests.Finance;

public sealed class FinanceReportingTests
{
    [Fact]
    public async Task BankStatementSuggestionsRankExactReferenceAndDateMatches()
    {
        var f = await Fixture.CreateAsync();
        var targetDate = DateOnly.FromDateTime(DateTime.UtcNow);
        var payment = new Payment { OrderId = f.Order.Id, Method = PaymentMethod.BankTransfer, Provider = "bank", Reference = "PAY-REF-1",
            PayerReference = "BANK-REF-1", Amount = 75m, Currency = "NGN", Status = PaymentState.Confirmed, ConfirmedAtUtc = targetDate.ToDateTime(TimeOnly.MinValue) };
        f.Db.Payments.Add(payment); await f.Db.SaveChangesAsync();
        var service = f.Reporting();
        await using var csv = new MemoryStream(Encoding.UTF8.GetBytes($"date,amount,reference,description\n{targetDate:yyyy-MM-dd},75.00,BANK-REF-1,Deposit\n"));
        var imported = await service.ImportAsync("Bank", "statement.csv", csv, default);
        Assert.True(imported.Success);
        var lineId = await f.Db.BankStatementLines.Select(x => x.Id).SingleAsync();
        var suggestions = await service.SuggestAsync(lineId, default);
        Assert.Single(suggestions);
        Assert.Equal(payment.Id, suggestions[0].TargetId);
        Assert.True(suggestions[0].ReferenceMatch);
        Assert.True((await service.MatchAsync(lineId, payment.Id, default)).Success);
        Assert.False(await service.UnmatchAsync(Guid.NewGuid(), default));
        Assert.True(await service.UnmatchAsync(lineId, default));
    }

    [Fact]
    public async Task GatewaySettlementSuggestionsUseGatewayClearingLedgerEntries()
    {
        var f = await Fixture.CreateAsync();
        var payment = new Payment { OrderId = f.Order.Id, Method = PaymentMethod.Gateway, Provider = "test", Reference = "GATEWAY-1",
            Amount = 45m, Currency = "NGN", Status = PaymentState.Confirmed, ConfirmedAtUtc = DateTime.UtcNow };
        f.Db.Payments.Add(payment);
        await new LedgerService(f.Db).PostPaymentAsync(payment, default); await f.Db.SaveChangesAsync();
        var date = DateOnly.FromDateTime(DateTime.UtcNow);
        await using var csv = new MemoryStream(Encoding.UTF8.GetBytes($"date,amount,reference,description\n{date:yyyy-MM-dd},45.00,SETTLE-1,Gateway settlement\n"));
        var service = f.Reporting();
        var imported = await service.ImportAsync("Gateway", "gateway.csv", csv, default);
        Assert.True(imported.Success);
        var lineId = await f.Db.BankStatementLines.Select(x => x.Id).SingleAsync();
        var suggestion = Assert.Single(await service.SuggestAsync(lineId, default));
        Assert.Equal("GatewayClearing", suggestion.TargetType);
        Assert.True((await service.MatchAsync(lineId, suggestion.TargetId, default)).Success);
    }

    [Fact]
    public async Task LockedPeriodBlocksPaymentRefundExpenseAndLedgerSave()
    {
        var f = await Fixture.CreateAsync();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        f.Db.FinancePeriods.Add(new FinancePeriod { StartDate = today, EndDate = today, IsLocked = true });
        await f.Db.SaveChangesAsync();

        f.Db.Payments.Add(new Payment { OrderId = f.Order.Id, Method = PaymentMethod.Cash, Amount = 12m, Status = PaymentState.Pending });
        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => f.Db.SaveChangesAsync());
        f.Db.ChangeTracker.Clear();
        f.Db.FinancePeriods.Load();
        f.Db.RefundRecords.Add(new RefundRecord { OrderId = f.Order.Id, Amount = 5m, Reason = "test", Status = RefundRecordStatus.Requested });
        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => f.Db.SaveChangesAsync());
        f.Db.ChangeTracker.Clear();
        f.Db.FinancePeriods.Load();
        f.Db.Expenses.Add(new Expense { BranchId = f.Order.BranchId, ExpenseCategoryId = Guid.NewGuid(), Amount = 8m,
            ExpenseDate = today, Vendor = "Shop", Status = ExpenseStatus.Pending });
        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => f.Db.SaveChangesAsync());
        f.Db.ChangeTracker.Clear();
        f.Db.FinancePeriods.Load();
        f.Db.LedgerEntries.Add(new LedgerEntry { LedgerAccountId = Guid.NewGuid(), SourceType = "Test", PostingKey = "test-lock",
            PostingLine = 1, SourceId = Guid.NewGuid(), EntryDate = today, Currency = "NGN", Debit = 1m, Memo = "test" });
        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => f.Db.SaveChangesAsync());
    }

    [Fact]
    public async Task TaxSummaryEqualsNetTaxPayableLedgerBalance()
    {
        var f = await Fixture.CreateAsync();
        f.Order.TaxTotal = 10m; f.Order.GrandTotal = 100m; await f.Db.SaveChangesAsync();
        var payment = new Payment { OrderId = f.Order.Id, Method = PaymentMethod.Gateway, Provider = "test", Reference = "TAX-1",
            Amount = 100m, Currency = "NGN", Status = PaymentState.Confirmed, ConfirmedAtUtc = DateTime.UtcNow };
        f.Db.Payments.Add(payment);
        var ledger = new LedgerService(f.Db);
        await ledger.PostPaymentAsync(payment, default); await f.Db.SaveChangesAsync();
        Assert.Equal(3, await f.Db.LedgerEntries.CountAsync(x => x.PaymentId == payment.Id));
        var date = DateOnly.FromDateTime(DateTime.UtcNow);
        var scope = new BranchScope(f.Db, new TestUser(), f.Accessor);
        Assert.True(scope.CanViewAll);
        var summary = await new FinanceReportingService(f.Db, scope, new TestUser()).TaxSummaryAsync(date, date, null, default);
        var ledgerTax = await (from entry in f.Db.LedgerEntries join account in f.Db.LedgerAccounts on entry.LedgerAccountId equals account.Id
            where account.Code == "tax-payable" && entry.EntryDate == date select entry.Credit - entry.Debit).SumAsync();
        Assert.Equal(10m, ledgerTax);
        Assert.Equal(10m, summary.TaxCollected);
        Assert.Equal(ledgerTax, summary.TaxCollected);
    }

    [Fact]
    public async Task ReopeningPeriodWritesAuditEntry()
    {
        var f = await Fixture.CreateAsync();
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-10);
        var period = await f.Reporting().ClosePeriodAsync(date, date.AddDays(2), default);
        Assert.NotNull(period.Period);
        var reopened = await f.Reporting().ReopenPeriodAsync(period.Period!.Id, "Correcting bank statement import", default);
        Assert.NotNull(reopened);
        Assert.False(reopened!.IsLocked);
        Assert.Equal("finance.period.reopened", await f.Db.AuditLogs.Where(x => x.Action == "finance.period.reopened").Select(x => x.Action).SingleAsync());
    }

    private sealed class Fixture
    {
        private Fixture(AppDbContext db, Order order, IHttpContextAccessor accessor) { Db = db; Order = order; Accessor = accessor; }
        public AppDbContext Db { get; } public Order Order { get; } public IHttpContextAccessor Accessor { get; }
        public FinanceReportingService Reporting() => new(Db, new BranchScope(Db, new TestUser(), Accessor), new TestUser());
        public static async Task<Fixture> CreateAsync()
        {
            var tenantId = Guid.NewGuid(); var tenant = new TenantContext(); tenant.Set("report.local", tenantId);
            var name = "reports-" + Guid.NewGuid().ToString("N");
            var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(name).Options, tenant, new TestUser());
            var branch = new Branch { TenantId = tenantId, Name = "Report Branch", Code = "REPORT", Address = "Test" };
            var order = new Order { TenantId = tenantId, BranchId = branch.Id, OrderNumber = "REPORT-1", GrandTotal = 100m };
            db.AddRange(new Tenant { Id = tenantId, Name = "Reports", Slug = "reports" }, branch, order);
            await db.SaveChangesAsync(); await LedgerService.SeedChartAsync(db, tenantId, default);
            var context = new DefaultHttpContext(); context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("permission", "branches.view-all")], "test"));
            return new(db, order, new FixedHttpContextAccessor(context));
        }
    }
    private sealed class FixedHttpContextAccessor(HttpContext context) : IHttpContextAccessor { public HttpContext? HttpContext { get; set; } = context; }
    private sealed class TestUser : ICurrentUser { public string? UserId => "finance-test-user"; }
}
