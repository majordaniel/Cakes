using System.Globalization;
using System.IO.Compression;
using System.Text;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Reports;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.Reports;

public sealed class ReportService(AppDbContext db, BranchScope branches)
{
    private static readonly HashSet<string> Types = ["sales", "orders", "production", "collection-logistics", "finance", "customers", "inventory"];
    public bool CanView(string type) =>
        branches.HasAnyPermission("reports.view", "finance.reports") ||
        (branches.HasPermission("reports.view-branch") && type != "inventory") ||
        (branches.HasPermission("reports.view-limited") && type is "sales" or "orders" or "customers") ||
        (branches.HasPermission("reports.view-production") && type == "production") ||
        (branches.HasPermission("reports.view-delivery") && type == "collection-logistics") ||
        (branches.HasPermission("reports.view-stock") && type == "inventory") ||
        (branches.HasPermission("reports.view-marketing") && type == "customers");

    public Task<bool> CanAccessBranchAsync(Guid branchId, CancellationToken ct) => branches.CanAccessAsync(branchId, ct);

    public Task<ReportResult?> GetAsync(string type, ReportQuery request, CancellationToken ct) => GetCoreAsync(type, request, ct, true);
    public Task<ReportResult?> GetScheduledAsync(string type, ReportQuery request, CancellationToken ct) => GetCoreAsync(type, request, ct, false);

    private async Task<ReportResult?> GetCoreAsync(string type, ReportQuery request, CancellationToken ct, bool enforceUserPermission)
    {
        type = type.ToLowerInvariant();
        if (!Types.Contains(type) || request.From > request.To || (enforceUserPermission && !CanView(type))) return null;
        var page = Math.Max(1, request.Page); var size = Math.Clamp(request.PageSize, 1, 200);
        if (request.BranchId.HasValue && enforceUserPermission && !await branches.CanAccessAsync(request.BranchId.Value, ct)) return null;
        var from = request.From.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var until = request.To.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var metric = (request.Metric ?? request.GroupBy ?? DefaultMetric(type)).ToLowerInvariant();
        var rows = type switch
        {
            "sales" => await SalesAsync(metric, from, until, request.BranchId, ct),
            "orders" => await OrdersAsync(metric, from, until, request.BranchId, ct),
            "production" => await ProductionAsync(metric, from, until, request.BranchId, ct),
            "collection-logistics" => await DeliveryAsync(metric, from, until, request.BranchId, ct),
            "finance" => await FinanceAsync(metric, from, until, request.BranchId, ct),
            "customers" => await CustomersAsync(metric, from, until, request.BranchId, ct),
            "inventory" => await InventoryAsync(metric, from, until, request.BranchId, ct),
            _ => []
        };
        var total = rows.Count;
        var summary = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["value"] = rows.Sum(x => x.Value), ["count"] = rows.Sum(x => x.Count),
            ["average"] = rows.Count == 0 ? 0m : decimal.Round(rows.Sum(x => x.Value) / rows.Count, 2)
        };
        return new(type, request.From, request.To, request.BranchId, summary,
            rows.OrderByDescending(x => x.Value).ThenBy(x => x.Label).Skip((page - 1) * size).Take(size).ToArray(), page, size, total);
    }

    private static string DefaultMetric(string type) => type switch { "sales" => "day", "orders" => "pipeline", "production" => "throughput", "collection-logistics" => "delivery-success", "finance" => "pnl", _ => "new-returning" };
    private IQueryable<Order> Orders(DateTime from, DateTime until, Guid? branchId) => branches.ForUserBranches(db.Orders.AsNoTracking())
        .Where(x => x.CreatedAt >= from && x.CreatedAt < until && (!branchId.HasValue || x.BranchId == branchId.Value));

    private async Task<List<ReportRow>> SalesAsync(string metric, DateTime from, DateTime until, Guid? branchId, CancellationToken ct)
    {
        var q = Orders(from, until, branchId).Where(x => x.Status != OrderStatus.Cancelled && x.Status != OrderStatus.Refunded);
        if (metric is "paymentmethod" or "payment-method")
        {
            var payments = await db.Payments.AsNoTracking().Where(p => p.Status == PaymentState.Confirmed && p.ConfirmedAtUtc >= from && p.ConfirmedAtUtc < until && p.OrderId != null)
                .Join(q.Select(o => o.Id), p => p.OrderId!.Value, id => id, (p, _) => new { p.Method, p.Amount }).ToListAsync(ct);
            return payments.GroupBy(x => x.Method.ToString()).Select(g => new ReportRow(g.Key, g.Sum(x => x.Amount), g.Count())).ToList();
        }
        if (metric is "product" or "topproducts" or "top-products")
        {
            var lines = await db.OrderItems.AsNoTracking().Where(i => q.Select(o => o.Id).Contains(i.OrderId))
                .Select(i => new { i.ProductId, i.ProductNameSnapshot, i.Quantity, i.LineTotalSnapshot }).ToListAsync(ct);
            return lines.GroupBy(x => new { x.ProductId, x.ProductNameSnapshot }).Select(g => new ReportRow(g.Key.ProductId.ToString(), g.Sum(x => x.LineTotalSnapshot), g.Sum(x => x.Quantity), g.Key.ProductNameSnapshot, EntityId: g.Key.ProductId)).ToList();
        }
        if (metric == "category")
        {
            var lines = await (from item in db.OrderItems.AsNoTracking() join cat in db.ProductCategories.AsNoTracking() on item.ProductId equals cat.ProductId
                join c in db.Categories.AsNoTracking() on cat.CategoryId equals c.Id where q.Select(o => o.Id).Contains(item.OrderId)
                select new { c.Id, c.Name, item.LineTotalSnapshot, item.Quantity }).ToListAsync(ct);
            return lines.GroupBy(x => new { x.Id, x.Name }).Select(g => new ReportRow(g.Key.Id.ToString(), g.Sum(x => x.LineTotalSnapshot), g.Sum(x => x.Quantity), g.Key.Name, EntityId: g.Key.Id)).ToList();
        }
        if (metric is "topcustomers" or "top-customers")
        {
            var rows = await q.Where(x => x.CustomerId != null).GroupBy(x => x.CustomerId).Select(g => new { CustomerId = g.Key!.Value, Amount = g.Sum(o => o.GrandTotal), Count = g.Count() }).ToListAsync(ct);
            var ids = rows.Select(x => x.CustomerId).ToArray(); var names = await db.Customers.Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name, ct);
            return rows.Select(x => new ReportRow(x.CustomerId.ToString(), x.Amount, x.Count, names.GetValueOrDefault(x.CustomerId, "Customer"), EntityId: x.CustomerId)).ToList();
        }
        var projected = await q.Select(x => new { x.CreatedAt, x.GrandTotal, x.BranchId, x.Channel, x.OrderNumber }).ToListAsync(ct);
        var gross = projected.Sum(x => x.GrandTotal); var average = projected.Count == 0 ? 0m : decimal.Round(gross / projected.Count, 2);
        if (metric is "averageordervalue" or "average-order-value" or "aov") return [new("average-order-value", average, projected.Count)];
        return metric switch
        {
            "branch" => projected.GroupBy(x => x.BranchId).Select(g => new ReportRow(g.Key.ToString(), g.Sum(x => x.GrandTotal), g.Count(), EntityId: g.Key)).ToList(),
            "channel" => projected.GroupBy(x => x.Channel).Select(g => new ReportRow(g.Key, g.Sum(x => x.GrandTotal), g.Count())).ToList(),
            "week" => projected.GroupBy(x => $"{ISOWeek.GetYear(x.CreatedAt):0000}-W{ISOWeek.GetWeekOfYear(x.CreatedAt):00}").Select(g => new ReportRow(g.Key, g.Sum(x => x.GrandTotal), g.Count())).ToList(),
            "month" => projected.GroupBy(x => x.CreatedAt.ToString("yyyy-MM", CultureInfo.InvariantCulture)).Select(g => new ReportRow(g.Key, g.Sum(x => x.GrandTotal), g.Count())).ToList(),
            _ => projected.GroupBy(x => DateOnly.FromDateTime(x.CreatedAt).ToString("yyyy-MM-dd")).Select(g => new ReportRow(g.Key, g.Sum(x => x.GrandTotal), g.Count())).ToList()
        };
    }

    private async Task<List<ReportRow>> OrdersAsync(string metric, DateTime from, DateTime until, Guid? branchId, CancellationToken ct)
    {
        var q = Orders(from, until, branchId);
        if (metric == "cancellations")
        {
            var cancel = await q.Where(x => x.Status == OrderStatus.Cancelled).GroupBy(x => x.Status).Select(g => new { g.Key, Count = g.Count(), Value = g.Sum(x => x.GrandTotal) }).ToListAsync(ct);
            return cancel.Select(x => new ReportRow(x.Key.ToString(), x.Value, x.Count)).ToList();
        }
        if (metric == "refunds")
        {
            var refundRows = await db.RefundRecords.AsNoTracking().Where(x => x.ProcessedAtUtc >= from && x.ProcessedAtUtc < until && x.Status == RefundRecordStatus.Paid)
                .GroupBy(x => x.Reason).Select(g => new { g.Key, Amount = g.Sum(x => x.Amount), Count = g.Count() }).ToListAsync(ct);
            return refundRows.Select(x => new ReportRow(x.Key, x.Amount, x.Count)).ToList();
        }
        if (metric is "late" or "late-orders" or "lead-time" or "lead-time-adherence")
        {
            var completed = await q.Where(x => x.Status == OrderStatus.Delivered || x.Status == OrderStatus.Collected || x.Status == OrderStatus.Completed)
                .Select(x => new { x.Id, x.RequestedDate, x.CreatedAt, x.BranchId }).ToListAsync(ct);
            var changed = await db.OrderStatusHistory.AsNoTracking().Where(h => completed.Select(o => o.Id).Contains(h.OrderId) && (h.NewStatus == OrderStatus.Delivered || h.NewStatus == OrderStatus.Collected))
                .Select(h => new { h.OrderId, h.ChangedAtUtc }).ToListAsync(ct);
            var finish = changed.GroupBy(x => x.OrderId).ToDictionary(g => g.Key, g => g.Min(x => x.ChangedAtUtc));
            var overdue = await q.Where(x => x.RequestedDate < DateOnly.FromDateTime(DateTime.UtcNow) &&
                    x.Status != OrderStatus.Delivered && x.Status != OrderStatus.Collected && x.Status != OrderStatus.Completed &&
                    x.Status != OrderStatus.Cancelled && x.Status != OrderStatus.Refunded)
                .Select(x => new { x.Id, x.RequestedDate, x.CreatedAt, x.BranchId }).ToListAsync(ct);
            var rows = completed.Select(o => { var onTime = !finish.TryGetValue(o.Id, out var done) || DateOnly.FromDateTime(done) <= o.RequestedDate; return (o, onTime); }).ToArray();
            if (metric is "lead-time" or "lead-time-adherence")
            {
                var durations = rows.Where(x => finish.ContainsKey(x.o.Id)).Select(x => (finish[x.o.Id] - x.o.CreatedAt).TotalHours).ToArray();
                return [new("average-hours", durations.Length == 0 ? 0m : decimal.Round((decimal)durations.Average(), 2), durations.Length),
                    new("on-time-percent", rows.Length == 0 ? 0m : decimal.Round(rows.Count(x => x.onTime) * 100m / rows.Length, 2), rows.Length)];
            }
            return [new("on-time", rows.Count(x => x.onTime), rows.Length), new("late-completed", rows.Count(x => !x.onTime), rows.Length),
                new("late-open", overdue.Count, overdue.Count)];
        }
        var values = await q.GroupBy(x => x.Status).Select(g => new { g.Key, Count = g.Count(), Amount = g.Sum(x => x.GrandTotal) }).ToListAsync(ct);
        return values.Select(x => new ReportRow(x.Key.ToString(), x.Amount, x.Count)).ToList();
    }

    private async Task<List<ReportRow>> ProductionAsync(string metric, DateTime from, DateTime until, Guid? branchId, CancellationToken ct)
    {
        var fromDate = DateOnly.FromDateTime(from); var toDate = DateOnly.FromDateTime(until.AddDays(-1));
        var tickets = branches.ForUserBranches(db.ProductionTickets.AsNoTracking()).Where(x => x.DueDate >= fromDate && x.DueDate <= toDate && (!branchId.HasValue || x.BranchId == branchId.Value));
        if (metric is "remakes" or "remake-reasons")
        {
            var ids = await tickets.Where(x => x.Status == ProductionStatus.Remake).Select(x => x.Id).ToListAsync(ct);
            var reasons = await db.ProductionStatusHistory.AsNoTracking().Where(x => ids.Contains(x.ProductionTicketId) && x.NewStatus == ProductionStatus.Remake).Select(x => x.Reason).ToListAsync(ct);
            return reasons.GroupBy(x => string.IsNullOrWhiteSpace(x) ? "Unspecified" : x!).Select(g => new ReportRow(g.Key, g.Count(), g.Count())).ToList();
        }
        if (metric == "capacity")
        {
            var capacity = await branches.ForUserBranches(db.BranchCapacities.AsNoTracking()).Where(x => (!branchId.HasValue || x.BranchId == branchId.Value) && (!x.CapacityDate.HasValue || x.CapacityDate.Value >= DateOnly.FromDateTime(from) && x.CapacityDate.Value <= DateOnly.FromDateTime(until.AddDays(-1))))
                .Select(x => new { x.BranchId, x.CapacityUnits }).ToListAsync(ct);
            var bookedTickets = await tickets.Select(x => new { x.BranchId, x.OrderItemId, x.ProductId, x.Quantity }).ToListAsync(ct);
            var productIds = bookedTickets.Select(x => x.ProductId).Distinct().ToArray();
            var products = await db.Products.AsNoTracking().Where(x => productIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.ProductionUnits, ct);
            var itemIds = bookedTickets.Select(x => x.OrderItemId).Distinct().ToArray();
            var optionDeltas = await db.OrderItemOptions.AsNoTracking().Where(x => itemIds.Contains(x.OrderItemId)).GroupBy(x => x.OrderItemId)
                .Select(g => new { Id = g.Key, Delta = g.Sum(x => x.ProductionUnitsDeltaSnapshot) }).ToDictionaryAsync(x => x.Id, x => x.Delta, ct);
            var booked = bookedTickets.Select(x => new { x.BranchId, Units = x.Quantity * (products.GetValueOrDefault(x.ProductId, 1) + optionDeltas.GetValueOrDefault(x.OrderItemId)) }).ToArray();
            return capacity.GroupBy(x => x.BranchId).Select(g => { var used = booked.Where(b => b.BranchId == g.Key).Sum(b => b.Units); var cap = g.Sum(x => x.CapacityUnits); return new ReportRow(g.Key.ToString(), used, used, "Booked production units", g.Key, SecondaryValue: cap, Detail: "available=" + Math.Max(0, cap - used)); }).ToList();
        }
        var data = await tickets.GroupBy(x => x.Status).Select(g => new { g.Key, Count = g.Count(), Units = g.Sum(x => x.Quantity) }).ToListAsync(ct);
        return data.Select(x => new ReportRow(x.Key.ToString(), x.Units, x.Count)).ToList();
    }

    private async Task<List<ReportRow>> DeliveryAsync(string metric, DateTime from, DateTime until, Guid? branchId, CancellationToken ct)
    {
        if (metric.StartsWith("collection", StringComparison.Ordinal))
        {
            var records = branches.ForUserBranches(db.CollectionRecords.AsNoTracking()).Where(x => x.CheckedAtUtc >= from && x.CheckedAtUtc < until && (!branchId.HasValue || x.BranchId == branchId.Value));
            var grouped = await records.GroupBy(x => x.Outcome).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
            var collectionTotal = grouped.Sum(x => x.Count); var passed = grouped.Where(x => x.Key == CollectionCheckOutcome.Passed).Sum(x => x.Count);
            return grouped.Select(x => new ReportRow(x.Key.ToString(), x.Count, x.Count))
                .Append(new ReportRow("sign-out-accuracy-percent", collectionTotal == 0 ? 0m : decimal.Round(passed * 100m / collectionTotal, 2), collectionTotal)).ToList();
        }
        var deliveries = branches.ForUserBranches(db.Deliveries.AsNoTracking()).Where(x => x.ScheduledAtUtc >= from && x.ScheduledAtUtc < until && (!branchId.HasValue || x.BranchId == branchId.Value));
        if (metric is "rider" or "rider-performance")
        {
            var data = await deliveries.GroupBy(x => x.RiderUserId).Select(g => new { RiderId = g.Key, Count = g.Count(), Delivered = g.Count(x => x.Status == DeliveryStatus.Delivered), Failed = g.Count(x => x.Status == DeliveryStatus.Failed) }).ToListAsync(ct);
            return data.Select(x => new ReportRow(x.RiderId.ToString(), x.Delivered, x.Count, "Delivered", EntityId: x.RiderId, SecondaryValue: x.Failed)).ToList();
        }
        if (metric is "delivery-times" or "delivery-time")
        {
        var data = await deliveries.Where(x => x.DeliveredAtUtc != null).Select(x => new { x.DeliveredAtUtc, x.ScheduledAtUtc }).ToListAsync(ct);
            return [new("average-minutes", data.Count == 0 ? 0 : decimal.Round((decimal)data.Average(x => (x.DeliveredAtUtc!.Value - x.ScheduledAtUtc).TotalMinutes), 2), data.Count)];
        }
        var rows = await deliveries.GroupBy(x => x.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        var total = rows.Sum(x => x.Count); var deliveredCount = rows.Where(x => x.Key == DeliveryStatus.Delivered).Sum(x => x.Count);
        return rows.Select(x => new ReportRow(x.Key.ToString(), x.Count, x.Count))
            .Append(new ReportRow("delivery-success-percent", total == 0 ? 0m : decimal.Round(deliveredCount * 100m / total, 2), total)).ToList();
    }

    private async Task<List<ReportRow>> FinanceAsync(string metric, DateTime from, DateTime until, Guid? branchId, CancellationToken ct)
    {
        var f = DateOnly.FromDateTime(from); var t = DateOnly.FromDateTime(until.AddDays(-1));
        var entries = db.LedgerEntries.AsNoTracking().Where(x => x.EntryDate >= f && x.EntryDate <= t && (!branchId.HasValue || x.BranchId == branchId.Value));
        if (branchId.HasValue && !await branches.CanAccessAsync(branchId.Value, ct)) return [];
        if (metric is "outstanding" or "balances")
        {
            var orders = Orders(from, until, branchId).Where(x => x.BalanceDue > 0).Select(x => new { x.CreatedAt, x.BalanceDue });
            var list = await orders.ToListAsync(ct);
            return list.GroupBy(x => { var d = (DateOnly.FromDateTime(DateTime.UtcNow).DayNumber - DateOnly.FromDateTime(x.CreatedAt).DayNumber); return d <= 30 ? "0-30" : d <= 60 ? "31-60" : d <= 90 ? "61-90" : "90+"; }).Select(g => new ReportRow(g.Key, g.Sum(x => x.BalanceDue), g.Count())).ToList();
        }
        if (metric is "refunds")
        {
            var refunds = await db.RefundRecords.AsNoTracking().Where(x => x.ProcessedAtUtc >= from && x.ProcessedAtUtc < until && x.Status == RefundRecordStatus.Paid).GroupBy(x => x.Reason).Select(g => new { g.Key, Amount = g.Sum(x => x.Amount), Count = g.Count() }).ToListAsync(ct);
            return refunds.Select(x => new ReportRow(x.Key, x.Amount, x.Count)).ToList();
        }
        if (metric is "cash-up-variance" or "cashup-variance")
        {
            var cash = branches.ForUserBranches(db.CashUps.AsNoTracking()).Where(x => x.BusinessDate >= f && x.BusinessDate <= t && (!branchId.HasValue || x.BranchId == branchId.Value));
            var values = await cash.Select(x => new { x.BusinessDate, x.CountedAmount, x.ExpectedCash, x.BranchId, x.Id }).ToListAsync(ct);
            return values.Select(x => new ReportRow(x.BusinessDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), x.CountedAmount - x.ExpectedCash, 1, BranchId: x.BranchId, EntityId: x.Id)).ToList();
        }
        if (metric == "tax")
        {
            var taxAccountIds = db.LedgerAccounts.AsNoTracking().Where(x => x.Code == "tax-payable").Select(x => x.Id);
            entries = entries.Where(x => taxAccountIds.Contains(x.LedgerAccountId));
        }
        var accounts = await db.LedgerAccounts.AsNoTracking().ToDictionaryAsync(x => x.Id, x => new { x.Code, x.Name }, ct);
        var posted = await entries.Select(x => new { x.LedgerAccountId, x.Credit, x.Debit, x.BranchId }).ToListAsync(ct);
        return posted.GroupBy(x => x.LedgerAccountId).Select(g => { var account = accounts.GetValueOrDefault(g.Key); return new ReportRow(account?.Code ?? g.Key.ToString(), g.Sum(x => x.Credit - x.Debit), g.Count(), account?.Name); }).ToList();
    }

    private async Task<List<ReportRow>> InventoryAsync(string metric, DateTime from, DateTime until, Guid? branchId, CancellationToken ct)
    {
        if (metric is "usage" or "production-usage")
        {
            var rows = await branches.ForUserBranches(db.StockMovements.AsNoTracking())
                .Where(x => x.Type == "Production" && x.MovedAtUtc >= from && x.MovedAtUtc < until && (!branchId.HasValue || x.BranchId == branchId.Value))
                .Join(db.Ingredients.AsNoTracking(), x => x.IngredientId, i => i.Id, (x, i) => new { i.Id, i.Name, i.Unit, x.Quantity })
                .GroupBy(x => new { x.Id, x.Name, x.Unit }).Select(g => new { g.Key, Quantity = -g.Sum(x => x.Quantity) }).ToListAsync(ct);
            return rows.Select(x => new ReportRow(x.Key.Id.ToString(), x.Quantity, (int)x.Quantity, x.Key.Name, EntityId: x.Key.Id, Detail: x.Key.Unit)).ToList();
        }
        if (metric is "wastage" or "waste")
        {
            var rows = await branches.ForUserBranches(db.WastageRecords.AsNoTracking()).Where(x => x.WastedOn >= DateOnly.FromDateTime(from) && x.WastedOn < DateOnly.FromDateTime(until) && (!branchId.HasValue || x.BranchId == branchId.Value))
                .Join(db.Ingredients.AsNoTracking(), x => x.IngredientId, i => i.Id, (x, i) => new { i.Id, i.Name, i.Unit, x.Quantity, x.Reason }).ToListAsync(ct);
            return rows.GroupBy(x => new { x.Id, x.Name, x.Unit }).Select(g => new ReportRow(g.Key.Id.ToString(), g.Sum(x => x.Quantity), g.Count(), g.Key.Name, EntityId: g.Key.Id, Detail: g.Key.Unit)).ToList();
        }
        var stocks = await (from branch in branches.Apply(db.Branches.AsNoTracking())
            from ingredient in db.Ingredients.AsNoTracking().Where(x => x.IsActive)
            join stock in db.IngredientStocks.AsNoTracking() on new { BranchId = branch.Id, IngredientId = ingredient.Id } equals new { stock.BranchId, stock.IngredientId } into stockRows
            from stock in stockRows.DefaultIfEmpty()
            where !branchId.HasValue || branch.Id == branchId.Value
            select new { ingredient.Id, ingredient.Name, ingredient.Unit, ingredient.ReorderLevel, ingredient.CostPerUnit, Quantity = stock == null ? 0m : stock.Quantity, BranchId = branch.Id }).ToListAsync(ct);
        if (metric is "reorder" or "reorder-list" or "low-stock")
            return stocks.Where(x => x.Quantity <= x.ReorderLevel).GroupBy(x => new { x.Id, x.Name, x.Unit, x.ReorderLevel })
                .Select(g => new ReportRow(g.Key.Id.ToString(), g.Sum(x => x.Quantity), g.Count(), g.Key.Name, EntityId: g.Key.Id, Detail: $"Reorder at {g.Key.ReorderLevel} {g.Key.Unit}")).ToList();
        return stocks.GroupBy(x => new { x.Id, x.Name, x.Unit, x.CostPerUnit }).Select(g => new ReportRow(g.Key.Id.ToString(), g.Sum(x => x.Quantity * x.CostPerUnit), (int)g.Sum(x => x.Quantity), g.Key.Name, EntityId: g.Key.Id, Detail: g.Key.Unit)).ToList();
    }

    private async Task<List<ReportRow>> CustomersAsync(string metric, DateTime from, DateTime until, Guid? branchId, CancellationToken ct)
    {
        if (metric is "lifetime-value" or "ltv")
        {
            var all = branches.ForUserBranches(db.Orders.AsNoTracking()).Where(x => x.CustomerId != null &&
                x.CreatedAt < until && (x.Status == OrderStatus.Completed || x.Status == OrderStatus.Delivered || x.Status == OrderStatus.Collected) &&
                (!branchId.HasValue || x.BranchId == branchId.Value));
            var ordersForLtv = await all.Select(x => new { x.Id, CustomerId = x.CustomerId!.Value, x.GrandTotal }).ToListAsync(ct);
            var orderIds = ordersForLtv.Select(x => x.Id).ToArray();
            var refunds = await db.RefundRecords.AsNoTracking().Where(x => orderIds.Contains(x.OrderId) && x.Status == RefundRecordStatus.Paid &&
                    x.ProcessedAtUtc != null && x.ProcessedAtUtc < until).GroupBy(x => x.OrderId).Select(g => new { Id = g.Key, Amount = g.Sum(r => r.Amount) }).ToListAsync(ct);
            var refundByOrder = refunds.ToDictionary(x => x.Id, x => x.Amount);
            return ordersForLtv.GroupBy(x => x.CustomerId).Select(g => new ReportRow(g.Key.ToString(),
                g.Sum(o => o.GrandTotal - refundByOrder.GetValueOrDefault(o.Id)), g.Count(), EntityId: g.Key)).ToList();
        }
        var orders = Orders(from, until, branchId).Where(x => x.CustomerId != null &&
            (x.Status == OrderStatus.Completed || x.Status == OrderStatus.Delivered || x.Status == OrderStatus.Collected));
        var data = await orders.GroupBy(x => x.CustomerId).Select(g => new { Id = g.Key!.Value, Count = g.Count(), Amount = g.Sum(x => x.GrandTotal) }).ToListAsync(ct);
        if (metric is "retention" or "customer-retention")
        {
            var ids = data.Select(x => x.Id).ToArray();
            var returned = await db.Orders.AsNoTracking().Where(x => x.CustomerId != null && ids.Contains(x.CustomerId.Value) && x.CreatedAt >= until &&
                    (x.Status == OrderStatus.Completed || x.Status == OrderStatus.Delivered || x.Status == OrderStatus.Collected))
                .Select(x => x.CustomerId!.Value).Distinct().ToListAsync(ct);
            var retainedCount = returned.Count;
            return [new("retained-customers", retainedCount, data.Count),
                new("retention-percent", data.Count == 0 ? 0m : decimal.Round(retainedCount * 100m / data.Count, 2), data.Count)];
        }
        var before = await branches.ForUserBranches(db.Orders.AsNoTracking()).Where(x => x.CustomerId != null && x.CreatedAt < from &&
            (x.Status == OrderStatus.Completed || x.Status == OrderStatus.Delivered || x.Status == OrderStatus.Collected) &&
            (!branchId.HasValue || x.BranchId == branchId.Value)).Select(x => x.CustomerId!.Value).Distinct().ToListAsync(ct);
        var previous = before.ToHashSet();
        return [new("new", data.Count(x => !previous.Contains(x.Id)), data.Count), new("returning", data.Count(x => previous.Contains(x.Id)), data.Count)];
    }
}

public static class ReportExport
{
    public static byte[] Build(ReportResult result, string format)
    {
        var rows = new List<string[]> { new[] { "Key", "Label", "Value", "Count", "BranchId", "EntityId", "SecondaryValue", "Detail" } };
        rows.AddRange(result.Items.Select(x => new[] { x.Key, x.Label ?? "", x.Value.ToString(CultureInfo.InvariantCulture), x.Count.ToString(CultureInfo.InvariantCulture), x.BranchId?.ToString() ?? "", x.EntityId?.ToString() ?? "", x.SecondaryValue?.ToString(CultureInfo.InvariantCulture) ?? "", x.Detail ?? "" }));
        if (format.Equals("csv", StringComparison.OrdinalIgnoreCase)) return new UTF8Encoding(true).GetBytes(string.Join("\r\n", rows.Select(r => string.Join(",", r.Select(Csv)))) + "\r\n");
        if (format.Equals("xlsx", StringComparison.OrdinalIgnoreCase)) return Xlsx(rows);
        if (format.Equals("pdf", StringComparison.OrdinalIgnoreCase)) return Pdf(result);
        throw new ArgumentException("Unsupported export format.");
    }
    private static string Csv(string x) => x.Contains(',') || x.Contains('"') || x.Contains('\n') ? "\"" + x.Replace("\"", "\"\"") + "\"" : x;
    private static byte[] Xlsx(List<string[]> rows)
    {
        using var ms = new MemoryStream(); using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            Add(zip, "[Content_Types].xml", "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/></Types>");
            Add(zip, "_rels/.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            Add(zip, "xl/workbook.xml", "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"Report\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
            Add(zip, "xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/></Relationships>");
            var b = new StringBuilder("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>");
            for (var r = 0; r < rows.Count; r++) { b.Append($"<row r=\"{r+1}\">"); for (var c=0;c<rows[r].Length;c++) b.Append($"<c r=\"{(char)('A'+c)}{r+1}\" t=\"inlineStr\"><is><t xml:space=\"preserve\">{System.Security.SecurityElement.Escape(rows[r][c])}</t></is></c>"); b.Append("</row>"); } b.Append("</sheetData></worksheet>"); Add(zip,"xl/worksheets/sheet1.xml",b.ToString());
        }
        return ms.ToArray();
    }
    private static void Add(ZipArchive z,string path,string data){using var w=new StreamWriter(z.CreateEntry(path).Open(),new UTF8Encoding(false));w.Write(data);}
    private static byte[] Pdf(ReportResult r)
    {
        static string Escape(string x) => x.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)").Replace("\r", " ").Replace("\n", " ");
        var header = new[] { $"CakeShop {r.ReportType} report", $"Period: {r.From:yyyy-MM-dd} to {r.To:yyyy-MM-dd}", $"Rows: {r.TotalCount}" }
            .Concat(r.Summary.OrderBy(x => x.Key).Select(x => $"{x.Key}: {x.Value:0.00}"));
        var allLines = header.Concat(r.Items.Select(x => $"{x.Key} | {x.Label} | {x.Value:0.00} | {x.Count}")).ToArray();
        const int linesPerPage = 48;
        var pages = Enumerable.Range(0, Math.Max(1, (allLines.Length + linesPerPage - 1) / linesPerPage))
            .Select(page => allLines.Skip(page * linesPerPage).Take(linesPerPage).ToArray()).ToArray();
        var pageTreeKids = string.Join(" ", Enumerable.Range(0, pages.Length).Select(i => $"{3 + i * 2} 0 R"));
        var fontId = 3 + pages.Length * 2;
        var objects = new List<string> { "<</Type/Catalog/Pages 2 0 R>>", $"<</Type/Pages/Count {pages.Length}/Kids[{pageTreeKids}]>>" };
        for (var i = 0; i < pages.Length; i++)
        {
            var pageId = 3 + i * 2; var contentId = pageId + 1;
            objects.Add($"<</Type/Page/Parent 2 0 R/MediaBox[0 0 612 792]/Contents {contentId} 0 R/Resources<</Font<</F1 {fontId} 0 R>>>>>>");
            var content = new StringBuilder("BT /F1 10 Tf 40 750 Td 13 TL ");
            foreach (var line in pages[i]) content.Append('(').Append(Escape(line)).Append(") Tj T*");
            content.Append("ET"); var stream = Encoding.ASCII.GetBytes(content.ToString());
            objects.Add($"<</Length {stream.Length}>>stream\n{content}\nendstream");
        }
        objects.Add("<</Type/Font/Subtype/Type1/BaseFont/Helvetica>>");
        using var output = new MemoryStream(); using var writer = new StreamWriter(output, Encoding.ASCII, leaveOpen: true);
        writer.Write("%PDF-1.4\n"); writer.Flush(); var offsets = new List<long> { 0 };
        for (var i = 0; i < objects.Count; i++) { offsets.Add(output.Position); writer.Write($"{i + 1} 0 obj\n{objects[i]}\nendobj\n"); writer.Flush(); }
        var xref = output.Position; writer.Write($"xref\n0 {offsets.Count}\n0000000000 65535 f \n");
        foreach (var offset in offsets.Skip(1)) writer.Write($"{offset:0000000000} 00000 n \n");
        writer.Write($"trailer<</Size {offsets.Count}/Root 1 0 R>>\nstartxref\n{xref}\n%%EOF"); writer.Flush(); return output.ToArray();
    }
}
