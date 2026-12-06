using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Finance;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using CakeShop.Application.Abstractions;
using CakeShop.Infrastructure.BusinessSetup;
using Microsoft.AspNetCore.Http;
using System.Security.Claims;

namespace CakeShop.IntegrationTests.Finance;

public sealed class LedgerServiceTests
{
    [Fact]
    public async Task ConfirmedPaymentPostsBalancedEntriesAndRevenueReconcilesAfterRefund()
    {
        var f = await Fixture.CreateAsync();
        var payment = new Payment { OrderId = f.Order.Id, Method = PaymentMethod.Gateway, Provider = "test", Reference = "PAY-1",
            Amount = 100m, Currency = "NGN", Status = PaymentState.Confirmed, ConfirmedAtUtc = DateTime.UtcNow };
        f.Db.Payments.Add(payment);
        var ledger = new LedgerService(f.Db);
        await ledger.PostPaymentAsync(payment, default);
        await f.Db.SaveChangesAsync();
        var paymentLines = await f.Db.LedgerEntries.Where(x => x.PaymentId == payment.Id).ToListAsync();
        Assert.Equal(2, paymentLines.Count);
        Assert.Equal(paymentLines.Sum(x => x.Debit), paymentLines.Sum(x => x.Credit));

        var refund = new RefundRecord { OrderId = f.Order.Id, PaymentId = payment.Id, Amount = 30m,
            Reason = "Partial refund", Status = RefundRecordStatus.Paid, ProcessedAtUtc = DateTime.UtcNow };
        f.Db.RefundRecords.Add(refund);
        await ledger.PostRefundAsync(refund, default);
        await f.Db.SaveChangesAsync();
        var revenue = await (from entry in f.Db.LedgerEntries
                             join account in f.Db.LedgerAccounts on entry.LedgerAccountId equals account.Id
                             where account.Code == "sales-revenue" select entry.Credit - entry.Debit).SumAsync();
        var contra = await (from entry in f.Db.LedgerEntries
                            join account in f.Db.LedgerAccounts on entry.LedgerAccountId equals account.Id
                            where account.Code == "refunds" select entry.Debit - entry.Credit).SumAsync();
        var tax = await (from entry in f.Db.LedgerEntries join account in f.Db.LedgerAccounts on entry.LedgerAccountId equals account.Id
            where account.Code == "tax-payable" select entry.Credit - entry.Debit).SumAsync();
        Assert.Equal(payment.Amount - refund.Amount, revenue - contra + tax);
        Assert.Equal(130m, await f.Db.LedgerEntries.Where(x => x.PaymentId == payment.Id).SumAsync(x => x.Debit));
    }

    [Fact]
    public async Task RejectsUnbalancedPostingAndPostsWalletIssueAndUse()
    {
        var f = await Fixture.CreateAsync(); var ledger = new LedgerService(f.Db);
        await ledger.EnsureAccountsAsync(default); await f.Db.SaveChangesAsync();
        var account = await f.Db.LedgerAccounts.FirstAsync();
        var validation = await ledger.ValidatePostingAsync([(account.Id, 10m, 0m), (account.Id, 0m, 9m)], default);
        Assert.False(validation.IsSuccess);
        Assert.Equal("UNBALANCED_POSTING", validation.ErrorCode);

        var issue = new WalletTransaction { WalletAccountId = Guid.NewGuid(), CustomerId = Guid.NewGuid(), Type = "Credit",
            Reason = "GoodwillCredit", Amount = 25m, BalanceAfter = 25m, Reference = "GOODWILL-1" };
        f.Db.WalletTransactions.Add(issue);
        await ledger.PostWalletIssueAsync(issue, default);
        await f.Db.SaveChangesAsync();
        var usage = new WalletTransaction { WalletAccountId = issue.WalletAccountId, CustomerId = issue.CustomerId,
            Type = "Debit", Reason = "OrderPayment", Amount = 10m, BalanceAfter = 15m, Reference = "WALLET-1", OrderId = f.Order.Id };
        f.Db.WalletTransactions.Add(usage);
        await ledger.PostWalletUseAsync(usage, default);
        await f.Db.SaveChangesAsync();
        Assert.Equal(2, await f.Db.LedgerEntries.CountAsync(x => x.WalletTransactionId == issue.Id));
        Assert.Equal(2, await f.Db.LedgerEntries.CountAsync(x => x.WalletTransactionId == usage.Id));
    }

    [Fact]
    public async Task ReversalCreatesOppositeImmutableLinesAndTenantFilterHidesThemFromOtherTenant()
    {
        var f = await Fixture.CreateAsync(); var payment = new Payment { OrderId = f.Order.Id, Method = PaymentMethod.Cash,
            Provider = "manual", Reference = "CASH-1", Amount = 42m, Currency = "NGN", Status = PaymentState.Confirmed };
        f.Db.Payments.Add(payment); var ledger = new LedgerService(f.Db);
        await ledger.PostPaymentAsync(payment, default); await f.Db.SaveChangesAsync();
        var original = await f.Db.LedgerEntries.FirstAsync(x => x.PaymentId == payment.Id);
        Assert.True((await ledger.ReverseAsync(original.Id, "Test correction", default)).IsSuccess);
        var all = await f.Db.LedgerEntries.Where(x => x.PaymentId == payment.Id).ToListAsync();
        Assert.Equal(4, all.Count);
        Assert.Equal(all.Sum(x => x.Debit), all.Sum(x => x.Credit));
        Assert.Throws<InvalidOperationException>(() => { all[0].Memo = "edited"; f.Db.SaveChanges(); });

        using var otherTenant = new TenantContext(); otherTenant.Set("other.local", Guid.NewGuid());
        await using var otherDb = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(f.Name).Options,
            otherTenant, new TestUser());
        Assert.Empty(await otherDb.LedgerEntries.ToListAsync());
    }

    [Fact]
    public async Task BackfillCanRunTwiceWithoutDuplicatingPaymentOrRefundPostings()
    {
        var f = await Fixture.CreateAsync();
        var payment = new Payment { OrderId = f.Order.Id, Method = PaymentMethod.BankTransfer, Provider = "manual",
            Reference = "TRANSFER-1", Amount = 60m, Currency = "NGN", Status = PaymentState.Confirmed };
        var refund = new RefundRecord { OrderId = f.Order.Id, PaymentId = payment.Id, Amount = 20m,
            Reason = "Backfill refund", Status = RefundRecordStatus.Paid };
        f.Db.AddRange(payment, refund); await f.Db.SaveChangesAsync();

        var services = new ServiceCollection();
        services.AddSingleton(f.Tenant);
        services.AddSingleton<ITenantProvider>(sp => sp.GetRequiredService<TenantContext>());
        services.AddSingleton<ICurrentUser>(new TestUser());
        services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
        services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(f.Name));
        services.AddScoped<BranchScope>(); services.AddScoped<LedgerService>(); services.AddScoped<LedgerBackfillJob>();
        await using var provider = services.BuildServiceProvider();
        var job = new LedgerBackfillJob(provider.GetRequiredService<IServiceScopeFactory>());
        await job.BackfillTenantAsync(f.Order.TenantId);
        await job.BackfillTenantAsync(f.Order.TenantId);
        Assert.Equal(4, await f.Db.LedgerEntries.CountAsync());
    }

    [Fact]
    public async Task BranchScopedFinanceSeesOnlyAssignedBranchEntries()
    {
        var f = await Fixture.CreateAsync();
        var secondBranch = new Branch { TenantId = f.Order.TenantId, Name = "Other Branch", Code = "OTHER", Address = "Test" };
        f.Db.Branches.Add(secondBranch);
        var secondOrder = new Order { TenantId = f.Order.TenantId, BranchId = secondBranch.Id, OrderNumber = "LEDGER-2", GrandTotal = 100m };
        var firstPayment = new Payment { OrderId = f.Order.Id, Method = PaymentMethod.Cash, Provider = "manual", Reference = "CASH-A", Amount = 10m, Status = PaymentState.Confirmed };
        var secondPayment = new Payment { OrderId = secondOrder.Id, Method = PaymentMethod.Cash, Provider = "manual", Reference = "CASH-B", Amount = 20m, Status = PaymentState.Confirmed };
        f.Db.AddRange(secondOrder, firstPayment, secondPayment);
        var financeUserId = Guid.NewGuid();
        f.Db.UserBranches.Add(new UserBranch { TenantId = f.Order.TenantId, UserId = financeUserId, BranchId = f.Order.BranchId });
        var writer = new LedgerService(f.Db);
        await writer.PostPaymentAsync(firstPayment, default); await writer.PostPaymentAsync(secondPayment, default); await f.Db.SaveChangesAsync();

        var current = new TestUser(financeUserId.ToString()); var context = new DefaultHttpContext();
        context.User = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim("permission", "finance.view-branch"), new Claim("permission", "branches.view"),
            new Claim(ClaimTypes.NameIdentifier, financeUserId.ToString())], "test"));
        var scope = new BranchScope(f.Db, current, new HttpContextAccessor { HttpContext = context });
        var reader = new LedgerService(f.Db, scope, current);
        var rows = await reader.ListAsync(null, null, null, null, null, 1, 100, default);
        Assert.NotEmpty(rows.Items);
        Assert.All(rows.Items, entry => Assert.Equal(f.Order.BranchId, entry.BranchId));
    }

    private sealed class Fixture(string name, TenantContext tenant, AppDbContext db, Order order)
    {
        public string Name { get; } = name; public TenantContext Tenant { get; } = tenant; public AppDbContext Db { get; } = db; public Order Order { get; } = order;
        public static async Task<Fixture> CreateAsync()
        {
            var tenantId = Guid.NewGuid(); var tenant = new TenantContext(); tenant.Set("ledger.local", tenantId);
            var name = "ledger-" + Guid.NewGuid().ToString("N");
            var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(name).Options, tenant, new TestUser());
            var branch = new Branch { TenantId = tenantId, Name = "Ledger Branch", Code = "LEDGER", Address = "Test" };
            var order = new Order { TenantId = tenantId, BranchId = branch.Id, OrderNumber = "LEDGER-1", GrandTotal = 100m };
            db.Branches.Add(branch); db.Orders.Add(order); await db.SaveChangesAsync();
            await LedgerService.SeedChartAsync(db, tenantId, default);
            return new(name, tenant, db, order);
        }
    }

    private sealed class TestUser(string? userId = null) : ICurrentUser { public string? UserId => userId; }
}
