using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Data;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Storefront;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Storefront;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.Finance;

public sealed class RefundService(AppDbContext db, IEnumerable<IPaymentGateway> gateways, PaymentsService payments,
    OrderService orders, BranchScope branchScope, INotificationQueue? notifications = null)
{
    private const string ThresholdSetting = "RefundOwnerApprovalThreshold";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<RefundPage> ListAsync(string? status, int page, int pageSize, CancellationToken ct)
    {
        page = Math.Clamp(page, 1, 5000);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var scopedOrders = branchScope.ForUserBranches(db.Orders.AsNoTracking());
        var query = from refund in db.RefundRecords.AsNoTracking()
                    join order in scopedOrders on refund.OrderId equals order.Id
                    select refund;
        if (Enum.TryParse<RefundRecordStatus>(status, true, out var parsed)) query = query.Where(x => x.Status == parsed);
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var items = new List<RefundResponse>(rows.Count);
        foreach (var refund in rows) items.Add(await ToResponseAsync(refund, ct));
        return new(items, page, pageSize, total, (int)Math.Ceiling(total / (double)pageSize));
    }

    public async Task<RefundResponse?> GetAsync(Guid refundId, CancellationToken ct)
    {
        var refund = await db.RefundRecords.SingleOrDefaultAsync(x => x.Id == refundId, ct);
        if (refund is null || !await branchScope.ForUserBranches(db.Orders).AnyAsync(x => x.Id == refund.OrderId, ct)) return null;
        return await ToResponseAsync(refund, ct);
    }

    public async Task<RefundOperationResult<RefundResponse>> RequestAsync(RefundRequest request, Guid? staffUserId, CancellationToken ct)
    {
        if (staffUserId.HasValue && !branchScope.HasPermission("refunds.request") && !branchScope.HasPermission("refunds.approve"))
            return Fail("FORBIDDEN", "Refund request permission is required.");
        if (string.IsNullOrWhiteSpace(request.IdempotencyKey) || request.IdempotencyKey.Length > 128)
            return Fail("IDEMPOTENCY_KEY_REQUIRED", "A valid Idempotency-Key is required.");
        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        var requestHash = Hash(JsonSerializer.Serialize(new { request.OrderId, request.PaymentId, request.Amount, reason = request.Reason.Trim(), destination = request.Destination }, JsonOptions));
        var existing = await db.RefundRecords.SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, ct);
        if (existing is not null)
            return existing.RequestHash == requestHash ? RefundOperationResult<RefundResponse>.Success(await ToResponseAsync(existing, ct)) :
                Fail("IDEMPOTENCY_CONFLICT", "This Idempotency-Key was used for a different refund request.");
        var order = await branchScope.ForUserBranches(db.Orders).SingleOrDefaultAsync(x => x.Id == request.OrderId, ct);
        if (order is null) return Fail("ORDER_NOT_FOUND", "Order not found.");
        if (request.Amount <= 0m || decimal.Round(request.Amount, 2) != request.Amount)
            return Fail("INVALID_AMOUNT", "Refund amount must be positive with at most two decimal places.");
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length > 1000)
            return Fail("REASON_REQUIRED", "A reason of at most 1000 characters is required.");
        if (request.Destination is not ("OriginalPaymentMethod" or "StoreCredit"))
            return Fail("INVALID_DESTINATION", "Destination must be OriginalPaymentMethod or StoreCredit.");
        if (request.Destination == "StoreCredit" && (!order.CustomerId.HasValue || !await IsWalletEnabledAsync(ct)))
            return Fail("WALLET_UNAVAILABLE", "Store credit refunds require a customer account and store credit enabled for this tenant.");

        var payment = request.PaymentId.HasValue
            ? await db.Payments.SingleOrDefaultAsync(x => x.Id == request.PaymentId.Value && x.OrderId == order.Id && x.Status == PaymentState.Confirmed, ct)
            : await db.Payments.Where(x => x.OrderId == order.Id && x.Status == PaymentState.Confirmed).OrderByDescending(x => x.ConfirmedAtUtc).FirstOrDefaultAsync(ct);
        if (payment is null) return Fail("PAYMENT_NOT_FOUND", "A confirmed payment for this order was not found.");
        var reserved = await db.RefundRecords.Where(x => x.PaymentId == payment.Id && x.Status != RefundRecordStatus.Rejected)
            .SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        var available = decimal.Round(payment.Amount - reserved, 2);
        if (request.Amount > available)
            return Fail("OVER_REFUND", $"Refund amount exceeds the refundable amount of {available:0.00} for this payment.");

        var refund = new RefundRecord
        {
            OrderId = order.Id, PaymentId = payment.Id, Amount = request.Amount, Reason = request.Reason.Trim(),
            Destination = request.Destination, Status = RefundRecordStatus.Requested, RequestedByUserId = staffUserId,
            IdempotencyKey = request.IdempotencyKey, RequestHash = requestHash
        };
        db.RefundRecords.Add(refund);
        db.AuditLogs.Add(new AuditLog { TenantId = order.TenantId, UserId = staffUserId, Action = "refund.requested",
            Entity = "RefundRecord", EntityId = refund.Id, At = DateTime.UtcNow,
            AfterJson = JsonSerializer.Serialize(new { refund.OrderId, refund.PaymentId, refund.Amount, refund.Destination }, JsonOptions) });
        await db.SaveChangesAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        await NotifyCustomerAsync(order, refund, "refund-requested", ct);
        return RefundOperationResult<RefundResponse>.Success(await ToResponseAsync(refund, ct));
    }

    public async Task<RefundOperationResult<RefundResponse>> ApproveAsync(Guid refundId, string idempotencyKey,
        string? note, Guid staffUserId, CancellationToken ct)
    {
        var refund = await FindScopedRefundAsync(refundId, ct);
        if (refund is null) return Fail("REFUND_NOT_FOUND", "Refund not found.");
        if (!ValidKey(idempotencyKey)) return Fail("IDEMPOTENCY_KEY_REQUIRED", "A valid Idempotency-Key is required.");
        if (refund.Status != RefundRecordStatus.Requested)
            return refund.Status == RefundRecordStatus.Approved && refund.DecisionIdempotencyKey == idempotencyKey
                ? RefundOperationResult<RefundResponse>.Success(await ToResponseAsync(refund, ct))
                : Fail("REFUND_NOT_REQUESTED", "Only requested refunds can be approved.");
        if (!branchScope.HasPermission("refunds.approve")) return Fail("FORBIDDEN", "Refund approval permission is required.");
        if (refund.RequestedByUserId == staffUserId) return Fail("SELF_APPROVAL_BLOCKED", "You cannot approve a refund you requested.");
        var owner = await HasRoleAsync(staffUserId, "business-owner", ct);
        var finance = await HasRoleAsync(staffUserId, "finance-manager", ct);
        if (!owner && !finance) return Fail("FORBIDDEN", "Refunds can only be approved by the Owner or Finance.");
        var threshold = await GetThresholdAmountAsync(ct);
        if (refund.Amount > threshold && !owner)
            return Fail("OWNER_APPROVAL_REQUIRED", "Refunds above this tenant's approval threshold require the Owner.");
        var payment = refund.PaymentId.HasValue ? await db.Payments.SingleOrDefaultAsync(x => x.Id == refund.PaymentId.Value, ct) : null;
        if (payment is null) return Fail("PAYMENT_NOT_FOUND", "The payment for this refund was not found.");
        var reserved = await db.RefundRecords.Where(x => x.PaymentId == payment.Id && x.Id != refund.Id && x.Status != RefundRecordStatus.Rejected)
            .SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        if (refund.Amount > payment.Amount - reserved) return Fail("OVER_REFUND", "The remaining refundable amount has changed; this request cannot be approved.");

        refund.Status = RefundRecordStatus.Approved;
        refund.ApprovedByUserId = staffUserId; refund.ReviewedByUserId = staffUserId;
        refund.ApprovedAtUtc = DateTime.UtcNow; refund.ReviewedAtUtc = refund.ApprovedAtUtc;
        refund.ReviewNote = note?.Trim(); refund.DecisionIdempotencyKey = idempotencyKey;
        await AuditAndSaveAsync(refund, staffUserId, "refund.approved", new { refund.Amount, refund.ApprovedByUserId, threshold }, ct);
        await NotifyForRefundAsync(refund, "refund-approved", ct);
        return RefundOperationResult<RefundResponse>.Success(await ToResponseAsync(refund, ct));
    }

    public async Task<RefundOperationResult<RefundResponse>> RejectAsync(Guid refundId, string idempotencyKey,
        string? note, Guid staffUserId, CancellationToken ct)
    {
        var refund = await FindScopedRefundAsync(refundId, ct);
        if (refund is null) return Fail("REFUND_NOT_FOUND", "Refund not found.");
        if (!ValidKey(idempotencyKey)) return Fail("IDEMPOTENCY_KEY_REQUIRED", "A valid Idempotency-Key is required.");
        if (refund.Status != RefundRecordStatus.Requested)
            return refund.Status == RefundRecordStatus.Rejected && refund.DecisionIdempotencyKey == idempotencyKey
                ? RefundOperationResult<RefundResponse>.Success(await ToResponseAsync(refund, ct))
                : Fail("REFUND_NOT_REQUESTED", "Only requested refunds can be rejected.");
        if (!branchScope.HasPermission("refunds.approve")) return Fail("FORBIDDEN", "Refund approval permission is required.");
        if (refund.RequestedByUserId == staffUserId) return Fail("SELF_APPROVAL_BLOCKED", "You cannot decide a refund you requested.");
        if (!await IsAuthorizedApproverAsync(staffUserId, ct)) return Fail("FORBIDDEN", "Refunds can only be decided by the Owner or Finance.");
        refund.Status = RefundRecordStatus.Rejected; refund.ApprovedByUserId = staffUserId;
        refund.ReviewedByUserId = staffUserId; refund.ApprovedAtUtc = DateTime.UtcNow; refund.ReviewedAtUtc = refund.ApprovedAtUtc;
        refund.ReviewNote = note?.Trim(); refund.DecisionIdempotencyKey = idempotencyKey;
        await AuditAndSaveAsync(refund, staffUserId, "refund.rejected", new { refund.Amount, refund.ReviewNote }, ct);
        await NotifyForRefundAsync(refund, "refund-rejected", ct);
        return RefundOperationResult<RefundResponse>.Success(await ToResponseAsync(refund, ct));
    }

    public async Task<RefundOperationResult<RefundResponse>> ExecuteAsync(Guid refundId, RefundExecutionRequest request,
        string idempotencyKey, Guid staffUserId, CancellationToken ct, bool retry = false)
    {
        var refund = await FindScopedRefundAsync(refundId, ct);
        if (refund is null) return Fail("REFUND_NOT_FOUND", "Refund not found.");
        if (!ValidKey(idempotencyKey)) return Fail("IDEMPOTENCY_KEY_REQUIRED", "A valid Idempotency-Key is required.");
        if (!branchScope.HasPermission("refunds.approve") || !await IsAuthorizedApproverAsync(staffUserId, ct))
            return Fail("FORBIDDEN", "Only Finance or the Owner can execute refunds.");
        if (refund.ExecutionIdempotencyKey == idempotencyKey && refund.Status is RefundRecordStatus.Processing or RefundRecordStatus.Paid or RefundRecordStatus.Failed)
            return RefundOperationResult<RefundResponse>.Success(await ToResponseAsync(refund, ct));
        if (retry ? refund.Status != RefundRecordStatus.Failed : refund.Status != RefundRecordStatus.Approved)
            return Fail("REFUND_NOT_EXECUTABLE", retry ? "Only failed refunds can be retried." : "Only approved refunds can be executed.");
        if (refund.Destination == "StoreCredit" && request.Method != "StoreCredit")
            return Fail("DESTINATION_MISMATCH", "This refund must be executed to store credit.");
        if (refund.Destination != "StoreCredit" && request.Method == "StoreCredit")
            return Fail("DESTINATION_MISMATCH", "Store credit execution requires a StoreCredit destination.");
        if (request.Method is "BankTransfer" or "Cash" && string.IsNullOrWhiteSpace(request.Reference))
            return Fail("REFERENCE_REQUIRED", "A manual refund requires a payment reference.");

        refund.Status = RefundRecordStatus.Processing;
        refund.ExecutionIdempotencyKey = idempotencyKey;
        refund.ExecutionMethod = request.Method;
        refund.FailureReason = null;
        await db.SaveChangesAsync(ct);

        if (request.Method == "StoreCredit")
        {
            try
            {
                await payments.CreditRefundToWalletAsync(refund, staffUserId, ct);
                refund.ExecutionReference = "REFUND-" + refund.Id.ToString("N");
                await MarkPaidAsync(refund, staffUserId, ct);
            }
            catch (InvalidOperationException exception)
            {
                await MarkFailedAsync(refund, staffUserId, exception.Message, ct);
                return Fail("WALLET_REFUND_FAILED", exception.Message);
            }
        }
        else if (request.Method is "Cash" or "BankTransfer")
        {
            refund.ExecutionReference = request.Reference!.Trim();
            await MarkPaidAsync(refund, staffUserId, ct);
        }
        else
        {
            var payment = refund.PaymentId.HasValue ? await db.Payments.SingleOrDefaultAsync(x => x.Id == refund.PaymentId.Value, ct) : null;
            var gateway = payment is null ? null : gateways.SingleOrDefault(x => x.Provider.Equals(payment.Provider, StringComparison.OrdinalIgnoreCase));
            if (payment is null || gateway is null || !gateway.IsConfigured)
            {
                const string reason = "The payment provider is unavailable or not configured for this refund.";
                await MarkFailedAsync(refund, staffUserId, reason, ct);
                return Fail("GATEWAY_UNAVAILABLE", reason);
            }
            try
            {
                var result = await gateway.RefundAsync(payment.Reference, payment.PayerReference, refund.Amount,
                    payment.Currency, "refund-" + refund.Id.ToString("N"), ct);
                if (!result.IsSuccess)
                {
                    await MarkFailedAsync(refund, staffUserId, result.ErrorMessage ?? "Gateway refund failed.", ct);
                    return Fail(result.ErrorCode ?? "GATEWAY_REFUND_FAILED", result.ErrorMessage ?? "Gateway refund failed.");
                }
                refund.ExecutionReference = result.ProviderReference ?? payment.Reference;
                await MarkPaidAsync(refund, staffUserId, ct);
            }
            catch (HttpRequestException exception)
            {
                await MarkFailedAsync(refund, staffUserId, "Gateway request failed: " + exception.Message, ct);
                return Fail("GATEWAY_REFUND_FAILED", "The gateway request failed. This refund can be retried.");
            }
        }
        await NotifyForRefundAsync(refund, "refund-issued", ct);
        return RefundOperationResult<RefundResponse>.Success(await ToResponseAsync(refund, ct));
    }

    public async Task<RefundThresholdResponse> GetThresholdAsync(CancellationToken ct) => new(await GetThresholdAmountAsync(ct));

    public async Task NotifyRequestedAsync(Guid refundId, CancellationToken ct)
    {
        var refund = await db.RefundRecords.SingleOrDefaultAsync(x => x.Id == refundId, ct);
        if (refund is not null) await NotifyForRefundAsync(refund, "refund-requested", ct);
    }

    public async Task<RefundOperationResult<RefundThresholdResponse>> UpdateThresholdAsync(decimal amount, Guid staffUserId, CancellationToken ct)
    {
        if (amount < 0m || decimal.Round(amount, 2) != amount) return RefundOperationResult<RefundThresholdResponse>.Failure("INVALID_THRESHOLD", "The threshold must be a non-negative amount with two decimal places or fewer.");
        var setting = await db.TenantSettings.SingleOrDefaultAsync(x => x.Key == ThresholdSetting, ct);
        var previous = setting?.Value;
        if (setting is null) db.TenantSettings.Add(new TenantSetting { Key = ThresholdSetting, Value = amount.ToString(System.Globalization.CultureInfo.InvariantCulture) });
        else setting.Value = amount.ToString(System.Globalization.CultureInfo.InvariantCulture);
        db.AuditLogs.Add(new AuditLog { TenantId = db.CurrentTenantId, UserId = staffUserId, Action = "refund.approval-threshold.updated",
            Entity = "TenantSetting", EntityId = db.CurrentTenantId, At = DateTime.UtcNow, BeforeJson = JsonSerializer.Serialize(new { threshold = previous }, JsonOptions),
            AfterJson = JsonSerializer.Serialize(new { threshold = amount }, JsonOptions) });
        await db.SaveChangesAsync(ct);
        return RefundOperationResult<RefundThresholdResponse>.Success(new(amount));
    }

    public async Task<RefundRecord?> CreateCancellationRefundAsync(Order order, decimal amount, string reason,
        string destination, Guid? requestedByUserId, string idempotencyKey, CancellationToken ct)
    {
        if (amount <= 0m) return null;
        var existing = await db.RefundRecords.FirstOrDefaultAsync(x => x.IdempotencyKey == idempotencyKey || x.IdempotencyKey.StartsWith(idempotencyKey + ":"), ct);
        if (existing is not null) return existing;
        var paymentsForOrder = await db.Payments.Where(x => x.OrderId == order.Id && x.Status == PaymentState.Confirmed)
            .OrderByDescending(x => x.ConfirmedAtUtc).ToListAsync(ct);
        var remaining = amount;
        RefundRecord? primary = null;
        var part = 0;
        foreach (var payment in paymentsForOrder)
        {
            var reserved = await db.RefundRecords.Where(x => x.PaymentId == payment.Id && x.Status != RefundRecordStatus.Rejected)
                .SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
            var available = Math.Max(0m, payment.Amount - reserved);
            var allocation = Math.Min(remaining, available);
            if (allocation <= 0m) continue;
            part++;
            var key = paymentsForOrder.Count == 1 ? idempotencyKey : idempotencyKey + ":" + part;
            var refund = new RefundRecord { OrderId = order.Id, PaymentId = payment.Id, Amount = allocation, Reason = reason,
                Destination = destination, Status = RefundRecordStatus.Requested, RequestedByUserId = requestedByUserId,
                IdempotencyKey = key, RequestHash = Hash($"{order.Id}:{payment.Id}:{allocation}:{reason}:{destination}") };
            db.RefundRecords.Add(refund);
            db.AuditLogs.Add(new AuditLog { TenantId = order.TenantId, UserId = requestedByUserId, Action = "refund.requested",
                Entity = "RefundRecord", EntityId = refund.Id, At = DateTime.UtcNow,
                AfterJson = JsonSerializer.Serialize(new { order.OrderNumber, refund.Amount, refund.Destination, cancellation = true }, JsonOptions) });
            primary ??= refund;
            remaining = decimal.Round(remaining - allocation, 2);
            if (remaining == 0m) break;
        }
        if (remaining > 0m) throw new InvalidOperationException("Cancellation refund exceeds the remaining confirmed payment amount.");
        return primary;
    }

    private async Task<RefundRecord?> FindScopedRefundAsync(Guid refundId, CancellationToken ct)
    {
        var refund = await db.RefundRecords.SingleOrDefaultAsync(x => x.Id == refundId, ct);
        return refund is not null && await branchScope.ForUserBranches(db.Orders).AnyAsync(x => x.Id == refund.OrderId, ct) ? refund : null;
    }

    private async Task MarkPaidAsync(RefundRecord refund, Guid staffUserId, CancellationToken ct)
    {
        refund.Status = RefundRecordStatus.Paid; refund.ProcessedAtUtc = DateTime.UtcNow; refund.FailureReason = null;
        await new LedgerService(db).PostRefundAsync(refund, ct);
        await db.SaveChangesAsync(ct);
        await RecalculateOrderAsync(refund, staffUserId, ct);
        await AuditAndSaveAsync(refund, staffUserId, "refund.paid", new { refund.Amount, refund.ExecutionMethod, refund.ExecutionReference }, ct);
    }

    private async Task MarkFailedAsync(RefundRecord refund, Guid staffUserId, string reason, CancellationToken ct)
    {
        refund.Status = RefundRecordStatus.Failed; refund.FailureReason = reason.Length > 1000 ? reason[..1000] : reason;
        await AuditAndSaveAsync(refund, staffUserId, "refund.failed", new { refund.Amount, refund.FailureReason }, ct);
        await NotifyForRefundAsync(refund, "refund-failed", ct);
    }

    private async Task RecalculateOrderAsync(RefundRecord refund, Guid staffUserId, CancellationToken ct)
    {
        var order = await db.Orders.SingleAsync(x => x.Id == refund.OrderId, ct);
        var confirmed = await db.Payments.Where(x => x.OrderId == order.Id && x.Status == PaymentState.Confirmed)
            .SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        var refunded = await db.RefundRecords.Where(x => x.OrderId == order.Id && x.Status == RefundRecordStatus.Paid)
            .SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        order.ApplyPaymentTotals(confirmed, refunded);
        if (confirmed > 0m && refunded >= confirmed && order.Status is OrderStatus.Cancelled or OrderStatus.Completed)
            await orders.TransitionAsStaffAsync(order.Id, OrderStatus.Refunded, "Refund paid in full", staffUserId, ct);
    }

    private async Task AuditAndSaveAsync(RefundRecord refund, Guid staffUserId, string action, object detail, CancellationToken ct)
    {
        db.AuditLogs.Add(new AuditLog { TenantId = refund.TenantId, UserId = staffUserId, Action = action,
            Entity = "RefundRecord", EntityId = refund.Id, At = DateTime.UtcNow, AfterJson = JsonSerializer.Serialize(detail, JsonOptions) });
        await db.SaveChangesAsync(ct);
    }

    private async Task NotifyForRefundAsync(RefundRecord refund, string eventKey, CancellationToken ct)
    {
        if (notifications is null) return;
        var order = await db.Orders.SingleOrDefaultAsync(x => x.Id == refund.OrderId, ct);
        if (order is not null) await NotifyCustomerAsync(order, refund, eventKey, ct);
    }

    private async Task NotifyCustomerAsync(Order order, RefundRecord refund, string eventKey, CancellationToken ct)
    {
        if (notifications is null || !order.CustomerId.HasValue) return;
        var customer = await db.Customers.AsNoTracking().Where(x => x.Id == order.CustomerId.Value)
            .Select(x => new { x.Name, x.Email }).SingleOrDefaultAsync(ct);
        if (customer is null || string.IsNullOrWhiteSpace(customer.Email)) return;
        await notifications.QueueAsync(eventKey, customer.Email, customer.Name,
            new Dictionary<string, string?> { ["name"] = customer.Name, ["orderNumber"] = order.OrderNumber,
                ["amount"] = refund.Amount.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
                ["status"] = refund.Status.ToString(), ["message"] = refund.FailureReason ?? refund.ReviewNote ?? string.Empty,
                ["orderUrl"] = $"/account/orders/{order.Id}" }, ct, $"refund:{refund.Id:N}:{eventKey}");
    }

    private async Task<decimal> GetThresholdAmountAsync(CancellationToken ct)
    {
        var value = await db.TenantSettings.Where(x => x.Key == ThresholdSetting).Select(x => x.Value).FirstOrDefaultAsync(ct);
        return decimal.TryParse(value, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var amount)
            ? Math.Max(0m, amount) : 0m;
    }

    private async Task<bool> IsWalletEnabledAsync(CancellationToken ct) =>
        await db.TenantSettings.AnyAsync(x => x.Key == "StoreCreditEnabled" && x.Value == "true", ct);

    private Task<bool> HasRoleAsync(Guid staffUserId, string roleCode, CancellationToken ct) =>
        (from userRole in db.UserRoles
         join role in db.Roles on userRole.RoleId equals role.Id
         where userRole.UserId == staffUserId && role.Code == roleCode
         select userRole.Id).AnyAsync(ct);

    private async Task<bool> IsAuthorizedApproverAsync(Guid staffUserId, CancellationToken ct) =>
        await HasRoleAsync(staffUserId, "business-owner", ct) || await HasRoleAsync(staffUserId, "finance-manager", ct);

    private async Task<RefundResponse> ToResponseAsync(RefundRecord refund, CancellationToken ct)
    {
        var currency = refund.PaymentId.HasValue
            ? await db.Payments.Where(x => x.Id == refund.PaymentId.Value).Select(x => x.Currency).FirstOrDefaultAsync(ct) ?? "NGN"
            : "NGN";
        return new(refund.Id, refund.OrderId, refund.PaymentId, refund.Amount, currency, refund.Reason,
            refund.Destination, refund.Status.ToString(), refund.RequestedByUserId, refund.ApprovedByUserId,
            refund.CreatedAt, refund.ApprovedAtUtc, refund.ProcessedAtUtc, refund.ExecutionMethod,
            refund.ExecutionReference, refund.FailureReason, refund.ReviewNote);
    }

    private static bool ValidKey(string key) => !string.IsNullOrWhiteSpace(key) && key.Length <= 128;
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    private static RefundOperationResult<T> Fail<T>(string code, string message) where T : class => RefundOperationResult<T>.Failure(code, message);
    private static RefundOperationResult<RefundResponse> Fail(string code, string message) => RefundOperationResult<RefundResponse>.Failure(code, message);
}
