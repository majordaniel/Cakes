using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Finance;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;

namespace CakeShop.Infrastructure.Seeding;

/// <summary>Seeds small, repeat-safe finance activity so local report screens have balanced branch-level data.</summary>
public sealed class DemoFinanceReportsSeeder(AppDbContext db, TenantContext tenantContext, LedgerService ledger,
    IHostEnvironment environment)
{
    private static readonly (string Slug, string Host)[] DemoTenants =
    [
        ("cakes-cream-demo", "xyz.localhost"),
        ("sugar-bloom-demo", "abc.localhost")
    ];

    public async Task SeedAsync(CancellationToken ct)
    {
        DemoSeedGuard.RequireDevelopment(environment);
        var originalHost = tenantContext.Host;
        var originalTenantId = tenantContext.TenantId;
        var wasPlatformContext = tenantContext.IsPlatformContext;
        var wasCustomerHubContext = tenantContext.IsCustomerHubContext;
        try
        {
            tenantContext.Set(null, null, isPlatformContext: true);
            var tenants = await db.Tenants.Where(x => DemoTenants.Select(d => d.Slug).Contains(x.Slug)).ToListAsync(ct);
            foreach (var tenant in tenants)
            {
                tenantContext.Set(DemoTenants.Single(x => x.Slug == tenant.Slug).Host, tenant.Id);
                await SeedTenantAsync(ct);
            }
        }
        finally
        {
            tenantContext.Set(originalHost, originalTenantId, wasPlatformContext, wasCustomerHubContext);
        }
    }

    private async Task SeedTenantAsync(CancellationToken ct)
    {
        await ledger.EnsureAccountsAsync(ct);
        await db.SaveChangesAsync(ct);

        var payments = await db.Payments.Where(x => x.Status == PaymentState.Confirmed && x.OrderId != null).ToListAsync(ct);
        foreach (var payment in payments)
        {
            var posted = await db.LedgerEntries.AnyAsync(x => x.PaymentId == payment.Id && x.SourceType == "Payment", ct);
            if (!posted) await ledger.PostPaymentAsync(payment, ct);
        }

        var refundedOrders = await db.Orders.Where(x => x.Status == OrderStatus.Refunded).ToListAsync(ct);
        foreach (var order in refundedOrders)
        {
            if (await db.RefundRecords.AnyAsync(x => x.OrderId == order.Id, ct)) continue;
            var payment = await db.Payments.Where(x => x.OrderId == order.Id && x.Status == PaymentState.Confirmed)
                .OrderByDescending(x => x.ConfirmedAtUtc).FirstOrDefaultAsync(ct);
            if (payment is null) continue;
            var processed = payment.ConfirmedAtUtc ?? DateTime.UtcNow.AddDays(-1);
            db.RefundRecords.Add(new RefundRecord
            {
                TenantId = order.TenantId, OrderId = order.Id, PaymentId = payment.Id,
                Amount = Math.Min(payment.Amount, order.GrandTotal), Reason = "Demo full refund",
                Destination = "OriginalPaymentMethod", Status = RefundRecordStatus.Paid,
                IdempotencyKey = $"demo-refund-{order.Id:N}", RequestHash = $"demo-refund:{order.OrderNumber}",
                ApprovedAtUtc = processed, ProcessedAtUtc = processed, ExecutionMethod = "Gateway",
                ExecutionReference = $"{order.OrderNumber}-REFUND"
            });
            order.ApplyPaymentTotals(order.AmountPaid, Math.Min(payment.Amount, order.GrandTotal));
        }
        await db.SaveChangesAsync(ct);

        var paidRefunds = await db.RefundRecords.Where(x => x.Status == RefundRecordStatus.Paid && x.Reason == "Demo full refund").ToListAsync(ct);
        foreach (var refund in paidRefunds)
        {
            var posted = await db.LedgerEntries.AnyAsync(x => x.RefundRecordId == refund.Id && x.SourceType == "Refund", ct);
            if (!posted) await ledger.PostRefundAsync(refund, ct);
        }

        var branches = await db.Branches.OrderBy(x => x.Code).ToListAsync(ct);
        var categories = await db.ExpenseCategories.Where(x => x.IsActive).OrderBy(x => x.Code).ToListAsync(ct);
        if (branches.Count == 0 || categories.Count == 0) return;

        var expenseDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2));
        var expenses = new List<(Expense Expense, ExpenseCategory Category)>();
        for (var index = 0; index < branches.Count; index++)
        {
            var branch = branches[index];
            var vendor = $"Demo supplier - {branch.Code}";
            if (await db.Expenses.AnyAsync(x => x.BranchId == branch.Id && x.Vendor == vendor && x.ExpenseDate == expenseDate, ct)) continue;
            var category = categories.FirstOrDefault(x => x.Code == (index % 2 == 0 ? "ingredients" : "utilities")) ?? categories[index % categories.Count];
            var expense = new Expense
            {
                TenantId = branch.TenantId, BranchId = branch.Id, ExpenseCategoryId = category.Id,
                Amount = 18500m + index * 6250m, ExpenseDate = expenseDate, Vendor = vendor,
                Description = "Development demo expense for branch report coverage", PaidFrom = index % 2 == 0 ? "Bank" : "Cash",
                Status = ExpenseStatus.Approved, ApprovedAtUtc = DateTime.UtcNow.AddDays(-2)
            };
            db.Expenses.Add(expense);
            expenses.Add((expense, category));
        }
        await db.SaveChangesAsync(ct);
        foreach (var (expense, category) in expenses) await ledger.PostExpenseAsync(expense, category, ct);

        var cashDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));
        var confirmedCashPayments = await db.Payments.Where(x => x.Status == PaymentState.Confirmed &&
            (x.Method == PaymentMethod.Cash || x.Method == PaymentMethod.Pos) && x.ConfirmedAtUtc != null &&
            DateOnly.FromDateTime(x.ConfirmedAtUtc.Value) == cashDate)
            .Join(db.Orders, payment => payment.OrderId!.Value, order => order.Id,
                (payment, order) => new { order.BranchId, Payment = payment }).ToListAsync(ct);
        foreach (var branch in branches)
        {
            if (await db.CashUps.AnyAsync(x => x.BranchId == branch.Id && x.BusinessDate == cashDate, ct)) continue;
            var expected = confirmedCashPayments.Where(x => x.BranchId == branch.Id).Sum(x => x.Payment.Amount);
            var variance = branch.Code.EndsWith("LEKKI", StringComparison.OrdinalIgnoreCase) ? 2500m : 0m;
            db.CashUps.Add(new CashUp
            {
                TenantId = branch.TenantId, BranchId = branch.Id, BusinessDate = cashDate,
                ExpectedCash = expected, CountedAmount = expected + variance, Currency = "NGN",
                Status = variance == 0m ? "Approved" : "PendingApproval", ClosedAtUtc = DateTime.UtcNow.AddDays(-1)
            });
        }
        await db.SaveChangesAsync(ct);
    }
}
