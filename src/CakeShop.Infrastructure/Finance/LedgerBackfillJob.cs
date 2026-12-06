using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CakeShop.Infrastructure.Finance;

public sealed class LedgerBackfillJob(IServiceScopeFactory scopeFactory)
{
    public async Task<int> BackfillTenantAsync(Guid tenantId, CancellationToken ct = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Set(null, tenantId);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ledger = scope.ServiceProvider.GetRequiredService<LedgerService>();
        await ledger.EnsureAccountsAsync(ct);
        var count = 0;
        foreach (var payment in await db.Payments.Where(x => x.Status == PaymentState.Confirmed).OrderBy(x => x.ConfirmedAtUtc).ToListAsync(ct))
        {
            await ledger.PostPaymentAsync(payment, ct);
            count++;
        }
        foreach (var refund in await db.RefundRecords.Where(x => x.Status == RefundRecordStatus.Paid).OrderBy(x => x.ProcessedAtUtc).ToListAsync(ct))
        {
            await ledger.PostRefundAsync(refund, ct);
            count++;
        }
        foreach (var walletIssue in await db.WalletTransactions.Where(x => x.Type == "Credit" && x.Reason != "RefundToCredit" && x.Reason != "TopUp")
            .OrderBy(x => x.CreatedAt).ToListAsync(ct))
        {
            await ledger.PostWalletIssueAsync(walletIssue, ct);
            count++;
        }
        await db.SaveChangesAsync(ct);
        return count;
    }

    public async Task<int> BackfillAllTenantsAsync(CancellationToken ct = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var tenantIds = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Tenants.AsNoTracking()
            .Select(x => x.Id).ToListAsync(ct);
        var count = 0;
        foreach (var tenantId in tenantIds) count += await BackfillTenantAsync(tenantId, ct);
        return count;
    }
}
