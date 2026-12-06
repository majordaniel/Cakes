using CakeShop.Application.Finance;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.Finance;

public sealed class LedgerService(AppDbContext db, BranchScope? branchScope = null, CakeShop.Application.Abstractions.ICurrentUser? currentUser = null)
{
    private sealed record AccountSeed(string Code, string Name, string Category);
    private static readonly AccountSeed[] Chart =
    [
        new("cash", "Cash", "Asset"), new("bank", "Bank", "Asset"),
        new("gateway-clearing", "Gateway clearing", "Asset"),
        new("sales-revenue", "Sales revenue", "Revenue"), new("delivery-revenue", "Delivery revenue", "Revenue"),
        new("tax-payable", "Tax payable", "Liability"), new("discounts", "Discounts and goodwill", "ContraRevenue"),
        new("refunds", "Refunds", "ContraRevenue"), new("expenses-general", "General expenses", "Expense"),
        new("expense-ingredients", "Ingredients expense", "Expense"), new("expense-packaging", "Packaging expense", "Expense"),
        new("expense-payroll", "Payroll expense", "Expense"), new("expense-utilities", "Utilities expense", "Expense"),
        new("expense-delivery", "Delivery expense", "Expense"), new("expense-marketing", "Marketing expense", "Expense"),
        new("expense-maintenance", "Maintenance expense", "Expense"), new("expense-other", "Other expense", "Expense"),
        new("store-credit-liability", "Store credit liability", "Liability")
    ];

    public async Task EnsureAccountsAsync(CancellationToken ct)
    {
        if (db.CurrentTenantId is not Guid tenantId) throw new InvalidOperationException("A tenant context is required for ledger operations.");
        var codes = Chart.Select(x => x.Code).ToArray();
        var existing = await db.LedgerAccounts.Where(x => codes.Contains(x.Code)).Select(x => x.Code).ToListAsync(ct);
        foreach (var seed in Chart.Where(x => !existing.Contains(x.Code, StringComparer.Ordinal)))
            db.LedgerAccounts.Add(new LedgerAccount { TenantId = tenantId, Code = seed.Code, Name = seed.Name, Category = seed.Category, IsSystem = true });
    }

    public static async Task SeedChartAsync(AppDbContext db, Guid tenantId, CancellationToken ct)
    {
        var codes = Chart.Select(x => x.Code).ToArray();
        var existing = await db.LedgerAccounts.IgnoreQueryFilters().Where(x => x.TenantId == tenantId && codes.Contains(x.Code))
            .Select(x => x.Code).ToListAsync(ct);
        foreach (var seed in Chart.Where(x => !existing.Contains(x.Code, StringComparer.Ordinal)))
            db.LedgerAccounts.Add(new LedgerAccount { TenantId = tenantId, Code = seed.Code, Name = seed.Name, Category = seed.Category, IsSystem = true });
        await db.SaveChangesAsync(ct);
    }

    public async Task PostPaymentAsync(Payment payment, CancellationToken ct)
    {
        if (payment.Status != Domain.Enums.PaymentState.Confirmed) return;
        var order = payment.OrderId.HasValue ? await db.Orders.SingleOrDefaultAsync(x => x.Id == payment.OrderId, ct) : null;
        var walletTx = db.WalletTransactions.Local.FirstOrDefault(x => x.PaymentId == payment.Id) ??
            await db.WalletTransactions.SingleOrDefaultAsync(x => x.PaymentId == payment.Id, ct);
        if (!payment.OrderId.HasValue && walletTx?.Reason != "TopUp") return;
        await EnsureAccountsAsync(ct);
        var debitCode = payment.Method.ToString() switch
        {
            "Cash" => "cash", "BankTransfer" or "POS" => "bank", "Wallet" => "store-credit-liability", _ => "gateway-clearing"
        };
        var at = payment.ConfirmedAtUtc ?? payment.InitiatedAtUtc;
        if (order is null)
            await AddBalancedPostingAsync($"payment:{payment.Id:N}", "Payment", payment.Id, null, payment.Id, null,
                walletTx?.Id, null, at, payment.Currency, payment.Amount, debitCode, payment.Amount, "store-credit-liability",
                "Confirmed customer wallet top-up", ct);
        else
        {
            var tax = order.GrandTotal <= 0m ? 0m : decimal.Round(Math.Min(payment.Amount, order.TaxTotal * payment.Amount / order.GrandTotal), 2, MidpointRounding.AwayFromZero);
            tax = Math.Clamp(tax, 0m, payment.Amount);
            var allocatedDiscount = order.GrandTotal <= 0m ? 0m : decimal.Round(Math.Min(order.DiscountTotal,
                order.DiscountTotal * payment.Amount / order.GrandTotal), 2, MidpointRounding.AwayFromZero);
            allocatedDiscount = Math.Clamp(allocatedDiscount, 0m, Math.Max(0m, payment.Amount - tax));
            var lines = new List<(string Code, decimal Debit, decimal Credit)> { (debitCode, payment.Amount, 0m) };
            if (allocatedDiscount > 0m) lines.Add(("discounts", allocatedDiscount, 0m));
            if (payment.Amount > tax) lines.Add(("sales-revenue", 0m, payment.Amount - tax + allocatedDiscount));
            if (tax > 0m) lines.Add(("tax-payable", 0m, tax));
            await AddPostingLinesAsync($"payment:{payment.Id:N}", payment.Method.ToString() == "Wallet" ? "WalletUse" : "Payment", payment.Id,
                order.Id, payment.Id, null, walletTx?.Id, order.BranchId, at, payment.Currency, lines,
                string.IsNullOrWhiteSpace(order.CouponCodeSnapshot)
                    ? $"Confirmed payment {payment.Reference}"
                    : $"Confirmed payment {payment.Reference}; coupon {order.CouponCodeSnapshot}", ct);
        }
    }

    public async Task PostRefundAsync(RefundRecord refund, CancellationToken ct)
    {
        if (refund.Status != Domain.Enums.RefundRecordStatus.Paid || refund.PaymentId is not Guid paymentId) return;
        var payment = await db.Payments.SingleOrDefaultAsync(x => x.Id == paymentId, ct);
        var order = await db.Orders.SingleOrDefaultAsync(x => x.Id == refund.OrderId, ct);
        if (payment is null) return;
        await EnsureAccountsAsync(ct);
        var creditCode = string.Equals(refund.Destination, "StoreCredit", StringComparison.OrdinalIgnoreCase)
            ? "store-credit-liability" : payment.Method.ToString() switch
            {
                "Cash" => "cash", "BankTransfer" or "POS" => "bank", _ => "gateway-clearing"
            };
        var walletTx = await db.WalletTransactions.SingleOrDefaultAsync(x => x.RefundRecordId == refund.Id, ct);
        var taxCredit = await (from entry in db.LedgerEntries
            join account in db.LedgerAccounts on entry.LedgerAccountId equals account.Id
            where entry.PaymentId == payment.Id && account.Code == "tax-payable"
            select (decimal?)entry.Credit).SumAsync(ct) ?? 0m;
        var taxRefund = payment.Amount <= 0m ? 0m : decimal.Round(Math.Min(refund.Amount, taxCredit * refund.Amount / payment.Amount), 2, MidpointRounding.AwayFromZero);
        var refundLines = new List<(string Code, decimal Debit, decimal Credit)>();
        if (refund.Amount > taxRefund) refundLines.Add(("refunds", refund.Amount - taxRefund, 0m));
        if (taxRefund > 0m) refundLines.Add(("tax-payable", taxRefund, 0m));
        refundLines.Add((creditCode, 0m, refund.Amount));
        await AddPostingLinesAsync($"refund:{refund.Id:N}", "Refund", refund.Id, refund.OrderId, payment.Id, refund.Id,
            walletTx?.Id, order?.BranchId, refund.ProcessedAtUtc ?? DateTime.UtcNow, payment.Currency, refundLines, $"Paid refund: {refund.Reason}", ct);
    }

    public async Task PostWalletIssueAsync(WalletTransaction transaction, CancellationToken ct)
    {
        if (!string.Equals(transaction.Type, "Credit", StringComparison.OrdinalIgnoreCase) || transaction.Reason is "RefundToCredit" or "TopUp") return;
        await EnsureAccountsAsync(ct);
        await AddBalancedPostingAsync($"wallet-issue:{transaction.Id:N}", "WalletIssue", transaction.Id,
            transaction.OrderId, transaction.PaymentId, transaction.RefundRecordId, transaction.Id, null,
            transaction.CreatedAt, await GetWalletCurrencyAsync(transaction.WalletAccountId, ct),
            transaction.Amount, "discounts", transaction.Amount, "store-credit-liability",
            $"Store-credit issue: {transaction.Reason}", ct);
    }

    public async Task PostWalletUseAsync(WalletTransaction transaction, CancellationToken ct)
    {
        if (!string.Equals(transaction.Type, "Debit", StringComparison.OrdinalIgnoreCase)) return;
        await EnsureAccountsAsync(ct);
        var order = transaction.OrderId.HasValue ? await db.Orders.SingleOrDefaultAsync(x => x.Id == transaction.OrderId, ct) : null;
        var currency = await GetWalletCurrencyAsync(transaction.WalletAccountId, ct);
        if (order is null)
            await AddBalancedPostingAsync($"wallet-use:{transaction.Id:N}", "WalletUse", transaction.Id,
                transaction.OrderId, transaction.PaymentId, transaction.RefundRecordId, transaction.Id, null,
                transaction.CreatedAt, currency, transaction.Amount, "store-credit-liability", transaction.Amount,
                "sales-revenue", "Store credit used", ct);
        else
        {
            var tax = order.GrandTotal <= 0m ? 0m : decimal.Round(Math.Min(transaction.Amount, order.TaxTotal * transaction.Amount / order.GrandTotal), 2, MidpointRounding.AwayFromZero);
            tax = Math.Clamp(tax, 0m, transaction.Amount);
            var lines = new List<(string Code, decimal Debit, decimal Credit)> { ("store-credit-liability", transaction.Amount, 0m) };
            if (transaction.Amount > tax) lines.Add(("sales-revenue", 0m, transaction.Amount - tax));
            if (tax > 0m) lines.Add(("tax-payable", 0m, tax));
            await AddPostingLinesAsync($"wallet-use:{transaction.Id:N}", "WalletUse", transaction.Id,
                order.Id, transaction.PaymentId, transaction.RefundRecordId, transaction.Id, order.BranchId,
                transaction.CreatedAt, currency, lines, "Store credit used for an order", ct);
        }
    }

    public async Task PostExpenseAsync(Expense expense, ExpenseCategory category, CancellationToken ct)
    {
        if (expense.Status != Domain.Enums.ExpenseStatus.Approved) return;
        await EnsureAccountsAsync(ct);
        var categoryCode = "expense-" + new string(category.Code.ToLowerInvariant()
            .Select(character => char.IsLetterOrDigit(character) ? character : '-')
            .ToArray()).Trim('-');
        if (categoryCode.Length > 40) categoryCode = categoryCode[..40];
        // Local contains tracked accounts for every tenant touched by a development seeder.
        // Resolve by tenant as well as code so another tenant's chart entry cannot match.
        var account = db.LedgerAccounts.Local.SingleOrDefault(x => x.TenantId == expense.TenantId && x.Code == categoryCode) ??
            await db.LedgerAccounts.SingleOrDefaultAsync(x => x.Code == categoryCode, ct);
        if (account is null)
        {
            account = new LedgerAccount { Code = categoryCode, Name = category.Name, Category = "Expense", IsSystem = false };
            db.LedgerAccounts.Add(account);
            await db.SaveChangesAsync(ct);
        }
        var paidFrom = string.Equals(expense.PaidFrom, "Bank", StringComparison.OrdinalIgnoreCase) ? "bank" : "cash";
        var currency = await db.Tenants.Where(x => x.Id == expense.TenantId).Select(x => x.Currency).SingleOrDefaultAsync(ct) ?? "NGN";
        var postingKey = $"expense:{expense.Id:N}";
        await AddBalancedPostingAsync(postingKey, "Expense", expense.Id, null, null, null, null,
            expense.BranchId, expense.ExpenseDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), currency,
            expense.Amount, categoryCode, expense.Amount, paidFrom, $"Expense: {category.Name} - {expense.Vendor}", ct);
        foreach (var entry in db.LedgerEntries.Local.Where(x => x.PostingKey == postingKey)) entry.ExpenseId = expense.Id;
    }

    public async Task<LedgerPostResult> ReverseAsync(Guid entryId, string reason, CancellationToken ct)
    {
        var entry = await db.LedgerEntries.SingleOrDefaultAsync(x => x.Id == entryId, ct);
        if (entry is null) return LedgerPostResult.Failure("LEDGER_ENTRY_NOT_FOUND", "Ledger entry not found.");
        if (await IsLockedAsync(DateOnly.FromDateTime(DateTime.UtcNow), ct)) return LedgerPostResult.Failure("FINANCE_PERIOD_LOCKED", "The current finance period is locked.");
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 300) return LedgerPostResult.Failure("INVALID_REASON", "A reason of at most 300 characters is required.");
        var group = await db.LedgerEntries.Where(x => x.PostingKey == entry.PostingKey).ToListAsync(ct);
        if (await db.LedgerEntries.AnyAsync(x => x.ReversalOfEntryId != null && group.Select(e => e.Id).Contains(x.ReversalOfEntryId.Value), ct))
            return LedgerPostResult.Failure("ALREADY_REVERSED", "This posting has already been reversed.");
        foreach (var original in group)
            db.LedgerEntries.Add(new LedgerEntry { TenantId = original.TenantId, LedgerAccountId = original.LedgerAccountId,
                BranchId = original.BranchId, OrderId = original.OrderId, PaymentId = original.PaymentId,
                RefundRecordId = original.RefundRecordId, ExpenseId = original.ExpenseId, WalletTransactionId = original.WalletTransactionId,
                ReversalOfEntryId = original.Id, SourceType = "Reversal", SourceId = original.SourceId,
                PostingKey = $"reversal:{entry.PostingKey}", PostingLine = original.PostingLine, Memo = $"Reversal: {reason}", EntryDate = DateOnly.FromDateTime(DateTime.UtcNow),
                Currency = original.Currency, Debit = original.Credit, Credit = original.Debit });
        await db.SaveChangesAsync(ct);
        return LedgerPostResult.Success();
    }

    public async Task<IReadOnlyList<LedgerAccountResponse>> ListAccountsAsync(CancellationToken ct) =>
        await db.LedgerAccounts.AsNoTracking().OrderBy(x => x.Code)
            .Select(x => new LedgerAccountResponse(x.Id, x.Code, x.Name, x.Category, x.IsActive)).ToListAsync(ct);

    public async Task<LedgerPage> ListAsync(Guid? branchId, Guid? accountId, DateOnly? from, DateOnly? to,
        string? source, int page, int pageSize, CancellationToken ct)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var canAll = branchScope?.HasPermission("finance.view") == true || branchScope?.HasPermission("branches.view-all") == true;
        if (!canAll && branchScope?.HasPermission("finance.view-branch") != true) return new([], page, pageSize, 0);
        var query = db.LedgerEntries.AsNoTracking();
        if (branchId.HasValue)
        {
            if (branchScope is null || !await branchScope.CanAccessAsync(branchId.Value, ct)) return new([], page, pageSize, 0);
            query = query.Where(x => x.BranchId == branchId);
        }
        else if (!canAll)
        {
            if (!Guid.TryParse(currentUser?.UserId, out var userId)) return new([], page, pageSize, 0);
            var assigned = db.UserBranches.Where(x => x.UserId == userId).Select(x => x.BranchId);
            query = query.Where(x => x.BranchId.HasValue && assigned.Contains(x.BranchId.Value));
        }
        if (accountId.HasValue) query = query.Where(x => x.LedgerAccountId == accountId);
        if (from.HasValue) query = query.Where(x => x.EntryDate >= from.Value);
        if (to.HasValue) query = query.Where(x => x.EntryDate <= to.Value);
        if (!string.IsNullOrWhiteSpace(source)) query = query.Where(x => x.SourceType == source);
        var count = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.EntryDate).ThenByDescending(x => x.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var accountIds = rows.Select(x => x.LedgerAccountId).Distinct().ToArray();
        var accounts = await db.LedgerAccounts.Where(x => accountIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var orderIds = rows.Where(x => x.OrderId.HasValue).Select(x => x.OrderId!.Value).Distinct().ToArray();
        var orders = await db.Orders.Where(x => orderIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.OrderNumber, ct);
        var paymentIds = rows.Where(x => x.PaymentId.HasValue).Select(x => x.PaymentId!.Value).Distinct().ToArray();
        var payments = await db.Payments.Where(x => paymentIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Reference, ct);
        var refundIds = rows.Where(x => x.RefundRecordId.HasValue).Select(x => x.RefundRecordId!.Value).Distinct().ToArray();
        var refunds = await db.RefundRecords.Where(x => refundIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Reason, ct);
        var items = rows.Select(x => new LedgerEntryResponse(x.Id, x.EntryDate, x.BranchId, accounts[x.LedgerAccountId].Code,
            accounts[x.LedgerAccountId].Name, x.Debit, x.Credit, x.Currency, x.SourceType, x.SourceId, x.Memo,
            x.OrderId.HasValue && orders.TryGetValue(x.OrderId.Value, out var number) ? number : null,
            x.PaymentId.HasValue && payments.TryGetValue(x.PaymentId.Value, out var reference) ? reference : null,
            x.RefundRecordId.HasValue && refunds.TryGetValue(x.RefundRecordId.Value, out var reason) ? reason : null,
            x.ExpenseId, x.ReversalOfEntryId)).ToArray();
        return new(items, page, pageSize, count);
    }

    public async Task<LedgerPostResult> ValidatePostingAsync(IReadOnlyCollection<(Guid AccountId, decimal Debit, decimal Credit)> lines, CancellationToken ct)
    {
        if (lines.Count < 2 || lines.Any(x => x.Debit < 0 || x.Credit < 0 || (x.Debit > 0 && x.Credit > 0)) ||
            lines.Sum(x => x.Debit) != lines.Sum(x => x.Credit))
            return LedgerPostResult.Failure("UNBALANCED_POSTING", "Ledger debits and credits must be positive, one-sided, and equal.");
        var ids = lines.Select(x => x.AccountId).Distinct().ToArray();
        if (await db.LedgerAccounts.CountAsync(x => ids.Contains(x.Id) && x.IsActive, ct) != ids.Length)
            return LedgerPostResult.Failure("LEDGER_ACCOUNT_NOT_FOUND", "Every posting line must use an active tenant ledger account.");
        return LedgerPostResult.Success();
    }

    private async Task AddBalancedPostingAsync(string postingKey, string sourceType, Guid sourceId, Guid? orderId,
        Guid? paymentId, Guid? refundId, Guid? walletTransactionId, Guid? branchId, DateTime atUtc, string currency,
        decimal debitAmount, string debitCode, decimal creditAmount, string creditCode, string memo, CancellationToken ct)
    {
        await AddPostingLinesAsync(postingKey, sourceType, sourceId, orderId, paymentId, refundId, walletTransactionId,
            branchId, atUtc, currency, [(debitCode, debitAmount, 0m), (creditCode, 0m, creditAmount)], memo, ct);
    }

    private async Task AddPostingLinesAsync(string postingKey, string sourceType, Guid sourceId, Guid? orderId,
        Guid? paymentId, Guid? refundId, Guid? walletTransactionId, Guid? branchId, DateTime atUtc, string currency,
        IReadOnlyCollection<(string Code, decimal Debit, decimal Credit)> lines, string memo, CancellationToken ct)
    {
        var debitAmount = lines.Sum(x => x.Debit);
        var creditAmount = lines.Sum(x => x.Credit);
        if (lines.Count < 2 || debitAmount <= 0 || debitAmount != creditAmount || lines.Any(x => x.Debit < 0 || x.Credit < 0 || (x.Debit > 0 && x.Credit > 0)))
            throw new InvalidOperationException("Ledger posting must balance and contain valid debit and credit lines.");
        if (await db.LedgerEntries.AnyAsync(x => x.PostingKey == postingKey, ct) ||
            db.LedgerEntries.Local.Any(x => x.PostingKey == postingKey)) return;
        var codes = lines.Select(x => x.Code).Distinct(StringComparer.Ordinal).ToArray();
        var currentTenantId = db.CurrentTenantId ?? throw new InvalidOperationException("A tenant context is required.");
        var accounts = db.LedgerAccounts.Local.Where(x => x.TenantId == currentTenantId && x.IsActive && codes.Contains(x.Code))
            .ToDictionary(x => x.Code, StringComparer.Ordinal);
        var persistedAccounts = await db.LedgerAccounts.Where(x => x.IsActive && codes.Contains(x.Code))
            .ToListAsync(ct);
        foreach (var account in persistedAccounts) accounts.TryAdd(account.Code, account);
        if (codes.Any(code => !accounts.ContainsKey(code)))
            throw new InvalidOperationException("The tenant ledger chart of accounts has not been seeded.");
        var tenantId = currentTenantId;
        var date = DateOnly.FromDateTime(atUtc);
        if (await IsLockedAsync(date, ct)) throw new FinancePeriodLockedException("Posting date falls inside a locked finance period.");
        LedgerEntry Make(LedgerAccount account, decimal debit, decimal credit) => new()
        {
            TenantId = tenantId, LedgerAccountId = account.Id, BranchId = branchId, OrderId = orderId,
            PaymentId = paymentId, RefundRecordId = refundId, WalletTransactionId = walletTransactionId,
            SourceType = sourceType, SourceId = sourceId, PostingKey = postingKey, Memo = memo,
            EntryDate = date, Currency = string.IsNullOrWhiteSpace(currency) ? "NGN" : currency, Debit = debit, Credit = credit
        };
        var lineNumber = 1;
        foreach (var line in lines.Where(x => x.Debit > 0m || x.Credit > 0m))
        {
            var entry = Make(accounts[line.Code], line.Debit, line.Credit);
            entry.PostingLine = lineNumber++;
            db.LedgerEntries.Add(entry);
        }
    }

    private Task<bool> IsLockedAsync(DateOnly date, CancellationToken ct) => db.FinancePeriods.AnyAsync(x => x.IsLocked && x.StartDate <= date && x.EndDate >= date, ct);

    private async Task<string> GetWalletCurrencyAsync(Guid walletId, CancellationToken ct) =>
        await db.WalletAccounts.Where(x => x.Id == walletId).Select(x => x.Currency).SingleOrDefaultAsync(ct) ?? "NGN";
}
