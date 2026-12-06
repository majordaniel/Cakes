using System.Text.Json;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Common;
using CakeShop.Application.Finance;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.Finance;

public sealed class CashUpService(AppDbContext db, BranchScope scope, ICurrentUser currentUser)
{
    private const string VarianceThresholdKey = "CashUpVarianceApprovalThreshold";

    public async Task<PagedResult<CashUpResponse>> ListAsync(Guid? branchId, DateOnly? from, DateOnly? to,
        string? status, int page, int pageSize, CancellationToken ct)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = scope.ForUserBranches(db.CashUps.AsNoTracking());
        if (branchId.HasValue) query = query.Where(x => x.BranchId == branchId.Value);
        if (from.HasValue) query = query.Where(x => x.BusinessDate >= from.Value);
        if (to.HasValue) query = query.Where(x => x.BusinessDate <= to.Value);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(x => x.Status == status);
        var total = await query.LongCountAsync(ct);
        var rows = await query.OrderByDescending(x => x.BusinessDate).ThenBy(x => x.BranchId)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new(rows.Select(ToResponse).ToArray(), page, pageSize, total);
    }

    public async Task<CashUpResponse?> GetAsync(Guid id, CancellationToken ct)
    {
        var item = await scope.ForUserBranches(db.CashUps.AsNoTracking()).SingleOrDefaultAsync(x => x.Id == id, ct);
        return item is null ? null : ToResponse(item);
    }

    public async Task<Result<CashUpResponse>> CloseAsync(CashUpRequest request, CancellationToken ct)
    {
        if (!await scope.CanAccessAsync(request.BranchId, ct)) return Result<CashUpResponse>.Failure("NOT_FOUND", "Branch not found.");
        if (await db.CashUps.AnyAsync(x => x.BranchId == request.BranchId && x.BusinessDate == request.BusinessDate, ct))
            return Result<CashUpResponse>.Failure("ALREADY_CLOSED", "A cash-up already exists for this branch and day.");
        var tenantSettings = await db.Tenants.Where(x => x.Id == db.CurrentTenantId)
            .Select(x => new { x.Currency, x.TimeZone }).SingleOrDefaultAsync(ct);
        var currency = tenantSettings?.Currency ?? "NGN";
        TimeZoneInfo zone;
        try { zone = TimeZoneInfo.FindSystemTimeZoneById(tenantSettings?.TimeZone ?? "UTC"); }
        catch (TimeZoneNotFoundException) { zone = TimeZoneInfo.Utc; }
        catch (InvalidTimeZoneException) { zone = TimeZoneInfo.Utc; }
        var startLocal = request.BusinessDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        var endLocal = request.BusinessDate.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        var start = TimeZoneInfo.ConvertTimeToUtc(startLocal, zone);
        var end = TimeZoneInfo.ConvertTimeToUtc(endLocal, zone);
        var inflows = await (from payment in db.Payments
                             join order in db.Orders on payment.OrderId equals order.Id
                             where order.BranchId == request.BranchId && payment.Status == PaymentState.Confirmed &&
                                   (payment.Method == PaymentMethod.Cash || payment.Method == PaymentMethod.Pos) &&
                                   payment.ConfirmedAtUtc >= start && payment.ConfirmedAtUtc < end && payment.Currency == currency
                             select (decimal?)payment.Amount).SumAsync(ct) ?? 0m;
        var cashRefunds = await (from refund in db.RefundRecords
                                 join order in db.Orders on refund.OrderId equals order.Id
                                 join payment in db.Payments on refund.PaymentId equals payment.Id
                                 where order.BranchId == request.BranchId && refund.Status == RefundRecordStatus.Paid &&
                                       refund.ExecutionMethod == "Cash" && refund.ProcessedAtUtc >= start && refund.ProcessedAtUtc < end &&
                                       payment.Currency == currency
                                 select (decimal?)refund.Amount).SumAsync(ct) ?? 0m;
        var expected = decimal.Round(inflows - cashRefunds, 2, MidpointRounding.AwayFromZero);
        var variance = decimal.Round(request.CountedAmount - expected, 2, MidpointRounding.AwayFromZero);
        var threshold = (await GetThresholdAsync(ct)).Amount;
        var item = new CashUp
        {
            BranchId = request.BranchId, BusinessDate = request.BusinessDate,
            ExpectedCash = expected, CountedAmount = request.CountedAmount,
            Currency = currency, Status = Math.Abs(variance) > threshold ? "PendingApproval" : "Closed",
            ClosedByUserId = Guid.TryParse(currentUser.UserId, out var closer) ? closer : null,
            ClosedAtUtc = DateTime.UtcNow
        };
        db.CashUps.Add(item);
        Audit("cash-up.closed", item.Id, new { item.BranchId, item.BusinessDate, item.ExpectedCash, item.CountedAmount, variance, item.Status });
        await db.SaveChangesAsync(ct);
        return Result<CashUpResponse>.Success(ToResponse(item));
    }

    public async Task<Result<CashUpResponse>> ApproveAsync(Guid id, string? note, CancellationToken ct)
    {
        var item = await scope.ForUserBranches(db.CashUps).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (item is null) return Result<CashUpResponse>.Failure("NOT_FOUND", "Cash-up not found.");
        if (item.Status != "PendingApproval") return Result<CashUpResponse>.Failure("NOT_PENDING", "Only cash-ups with an above-threshold variance need approval.");
        if (!Guid.TryParse(currentUser.UserId, out var approver)) return Result<CashUpResponse>.Failure("UNAUTHENTICATED", "Staff identity is required.");
        item.Status = "Approved"; item.ApprovedByUserId = approver; item.ApprovedAtUtc = DateTime.UtcNow; item.ApprovalNote = note?.Trim();
        Audit("cash-up.approved", item.Id, new { item.Variance, item.ApprovalNote });
        await db.SaveChangesAsync(ct);
        return Result<CashUpResponse>.Success(ToResponse(item));
    }

    public async Task<CashUpVarianceThresholdResponse> GetThresholdAsync(CancellationToken ct) => new(await ReadThresholdAsync(ct));

    public async Task<CashUpVarianceThresholdResponse> SetThresholdAsync(decimal amount, CancellationToken ct)
    {
        var setting = await db.TenantSettings.SingleOrDefaultAsync(x => x.Key == VarianceThresholdKey, ct);
        var value = amount.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (setting is null) db.TenantSettings.Add(new TenantSetting { Key = VarianceThresholdKey, Value = value });
        else setting.Value = value;
        Audit("cash-up.variance-threshold.updated", Guid.Empty, new { amount });
        await db.SaveChangesAsync(ct);
        return new(amount);
    }

    private async Task<decimal> ReadThresholdAsync(CancellationToken ct)
    {
        var value = await db.TenantSettings.Where(x => x.Key == VarianceThresholdKey).Select(x => x.Value).SingleOrDefaultAsync(ct);
        return decimal.TryParse(value, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var amount) && amount >= 0 ? amount : 5_000m;
    }

    private void Audit(string action, Guid id, object data) => db.AuditLogs.Add(new AuditLog
    { TenantId = db.CurrentTenantId, UserId = Guid.TryParse(currentUser.UserId, out var userId) ? userId : null,
        Action = action, Entity = "CashUp", EntityId = id, At = DateTime.UtcNow, AfterJson = JsonSerializer.Serialize(data) });

    private static CashUpResponse ToResponse(CashUp x) => new(x.Id, x.BranchId, x.BusinessDate,
        x.ExpectedCash, x.CountedAmount, x.Variance, x.Currency, x.Status, x.ClosedByUserId,
        x.ApprovedByUserId, x.ClosedAtUtc, x.ApprovedAtUtc, x.ApprovalNote);
}
