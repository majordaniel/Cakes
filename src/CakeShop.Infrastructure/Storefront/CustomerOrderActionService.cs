using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CakeShop.Application.Abstractions;
using CakeShop.Application.BusinessSetup;
using CakeShop.Application.Common;
using CakeShop.Application.Storefront;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure.Finance;
using CakeShop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.Storefront;

public sealed class CustomerOrderActionService(AppDbContext db, OrderService orders, BranchScope branchScope,
    INotificationQueue? notifications = null, RefundService? refunds = null)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<CustomerOrderOperationResult<CustomerCancellationQuoteResponse>> CancellationQuoteAsync(
        Guid customerId, Guid orderId, CancellationToken ct)
    {
        var order = await db.Orders.AsNoTracking().SingleOrDefaultAsync(x => x.Id == orderId && x.CustomerId == customerId, ct);
        if (order is null) return CustomerOrderOperationResult<CustomerCancellationQuoteResponse>.Failure("ORDER_NOT_FOUND", "Order not found.");
        var actions = await orders.GetCustomerAvailableActionsAsync([order], ct);
        if (!actions[order.Id].Contains("cancel") && !actions[order.Id].Contains("requestCancellation"))
            return CustomerOrderOperationResult<CustomerCancellationQuoteResponse>.Failure("CANCELLATION_NOT_AVAILABLE", "Cancellation is not available for this order.");
        return CustomerOrderOperationResult<CustomerCancellationQuoteResponse>.Success(await orders.GetCancellationQuoteAsync(order, ct));
    }

    public async Task<CustomerOrderOperationResult<CustomerOrderActionResponse>> CancelAsync(Guid customerId, Guid orderId,
        string reason, string idempotencyKey, CancellationToken ct)
    {
        var order = await db.Orders.SingleOrDefaultAsync(x => x.Id == orderId && x.CustomerId == customerId, ct);
        if (order is null) return NotFound();
        if (string.IsNullOrWhiteSpace(reason)) return Failure("REASON_REQUIRED", "A cancellation reason is required.");
        if (!ValidIdempotencyKey(idempotencyKey)) return Failure("IDEMPOTENCY_KEY_REQUIRED", "A valid Idempotency-Key header is required.");
        var hash = Hash(reason.Trim());
        var existing = await db.OrderCancellationRequests.SingleOrDefaultAsync(x => x.CustomerId == customerId && x.IdempotencyKey == idempotencyKey, ct);
        if (existing is not null) return existing.RequestHash == hash && existing.RequestKind == "Instant"
            ? Success(new(order.Id, order.OrderNumber, order.Status.ToString(), existing.Status, existing.RefundRecordId, existing.QuotedRefundAmount))
            : Failure("IDEMPOTENCY_CONFLICT", "This Idempotency-Key was already used for a different request.");
        var actions = await orders.GetCustomerAvailableActionsAsync([order], ct);
        if (!actions[order.Id].Contains("cancel")) return Failure("CANCELLATION_NOT_AVAILABLE", "This order is outside the instant cancellation window.");
        var quote = await orders.GetCancellationQuoteAsync(order, ct);
        await using var transaction = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        var request = new OrderCancellationRequest
        {
            OrderId = order.Id, CustomerId = customerId, RequestKind = "Instant", Reason = reason.Trim(),
            QuotedRefundAmount = quote.RefundAmount, QuotedFeeAmount = quote.FeeAmount,
            RefundDestination = quote.Destination, PolicySnapshot = quote.Policy, Status = "Completed",
            IdempotencyKey = idempotencyKey, RequestHash = hash, DecidedAtUtc = DateTime.UtcNow, DecisionNote = "Instant cancellation"
        };
        db.OrderCancellationRequests.Add(request);
        var refund = await CreateRefundAsync(order, quote, reason.Trim(), null, "customer-cancel-refund:" + request.Id.ToString("N"), ct);
        request.RefundRecordId = refund?.Id;
        var transition = await orders.CancelByCustomerAsync(order.Id, customerId, reason.Trim(), ct);
        if (transition != OrderTransitionResult.Success)
        {
            if (transaction is not null) await transaction.RollbackAsync(ct);
            return transition == OrderTransitionResult.NotFound ? NotFound() : Failure("CANCELLATION_NOT_AVAILABLE", "This order can no longer be cancelled instantly.");
        }
        if (transaction is not null) await transaction.CommitAsync(ct);
        if (refund is not null && refunds is not null) await refunds.NotifyRequestedAsync(refund.Id, ct);
        await NotifyBranchStaffAsync(order, "Customer cancelled the order", $"customer-cancel:{request.Id:N}", ct);
        return Success(new(order.Id, order.OrderNumber, order.Status.ToString(), request.Status, refund?.Id, quote.RefundAmount));
    }

    public async Task<CustomerOrderOperationResult<CustomerOrderActionResponse>> RequestCancellationAsync(Guid customerId,
        Guid orderId, string reason, string idempotencyKey, CancellationToken ct)
    {
        var order = await db.Orders.SingleOrDefaultAsync(x => x.Id == orderId && x.CustomerId == customerId, ct);
        if (order is null) return NotFound();
        if (string.IsNullOrWhiteSpace(reason)) return Failure("REASON_REQUIRED", "A cancellation reason is required.");
        if (!ValidIdempotencyKey(idempotencyKey)) return Failure("IDEMPOTENCY_KEY_REQUIRED", "A valid Idempotency-Key header is required.");
        var hash = Hash(reason.Trim());
        var existing = await db.OrderCancellationRequests.SingleOrDefaultAsync(x => x.CustomerId == customerId && x.IdempotencyKey == idempotencyKey, ct);
        if (existing is not null) return existing.RequestHash == hash && existing.RequestKind == "Review"
            ? Success(new(order.Id, order.OrderNumber, order.Status.ToString(), existing.Status, existing.RefundRecordId, existing.QuotedRefundAmount))
            : Failure("IDEMPOTENCY_CONFLICT", "This Idempotency-Key was already used for a different request.");
        var actions = await orders.GetCustomerAvailableActionsAsync([order], ct);
        if (!actions[order.Id].Contains("requestCancellation")) return Failure("CANCELLATION_NOT_AVAILABLE", "A cancellation request is not available for this order.");
        if (await db.OrderCancellationRequests.AnyAsync(x => x.OrderId == order.Id && x.Status == "Pending", ct))
            return Failure("REQUEST_PENDING", "A cancellation request is already awaiting review.");
        var quote = await orders.GetCancellationQuoteAsync(order, ct);
        var request = new OrderCancellationRequest
        {
            OrderId = order.Id, CustomerId = customerId, RequestKind = "Review", Reason = reason.Trim(),
            QuotedRefundAmount = quote.RefundAmount, QuotedFeeAmount = quote.FeeAmount,
            RefundDestination = quote.Destination, PolicySnapshot = quote.Policy,
            IdempotencyKey = idempotencyKey, RequestHash = hash
        };
        db.OrderCancellationRequests.Add(request);
        orders.RecordCustomerAction(order, customerId, "cancellation-requested", reason.Trim());
        await db.SaveChangesAsync(ct);
        await NotifyParticipantsAsync(order, "Cancellation requested", $"cancellation-request:{request.Id:N}:created", true, ct);
        return Success(new(order.Id, order.OrderNumber, order.Status.ToString(), request.Status,
            RefundAmount: request.QuotedRefundAmount));
    }

    public async Task<CustomerOrderOperationResult<CustomerOrderActionResponse>> RequestChangeAsync(Guid customerId,
        Guid orderId, string details, string idempotencyKey, CancellationToken ct)
    {
        var order = await db.Orders.SingleOrDefaultAsync(x => x.Id == orderId && x.CustomerId == customerId, ct);
        if (order is null) return NotFound();
        if (string.IsNullOrWhiteSpace(details)) return Failure("DETAILS_REQUIRED", "Describe the change you are requesting.");
        if (!ValidIdempotencyKey(idempotencyKey)) return Failure("IDEMPOTENCY_KEY_REQUIRED", "A valid Idempotency-Key header is required.");
        var hash = Hash(details.Trim());
        var existing = await db.OrderChangeRequests.SingleOrDefaultAsync(x => x.CustomerId == customerId && x.IdempotencyKey == idempotencyKey, ct);
        if (existing is not null) return existing.RequestHash == hash
            ? Success(new(order.Id, order.OrderNumber, order.Status.ToString(), existing.Status))
            : Failure("IDEMPOTENCY_CONFLICT", "This Idempotency-Key was already used for a different request.");
        var actions = await orders.GetCustomerAvailableActionsAsync([order], ct);
        if (!actions[order.Id].Contains("requestChange")) return Failure("CHANGE_NOT_AVAILABLE", "A change request is not available for this order.");
        if (await db.OrderChangeRequests.AnyAsync(x => x.OrderId == order.Id && x.Status == "Pending", ct))
            return Failure("REQUEST_PENDING", "A change request is already awaiting review.");
        var request = new OrderChangeRequest { OrderId = order.Id, CustomerId = customerId, Details = details.Trim(),
            IdempotencyKey = idempotencyKey, RequestHash = hash };
        db.OrderChangeRequests.Add(request);
        orders.RecordCustomerAction(order, customerId, "change-requested", details.Trim());
        await db.SaveChangesAsync(ct);
        await NotifyParticipantsAsync(order, "Customer requested an order change", $"change-request:{request.Id:N}:created", true, ct);
        return Success(new(order.Id, order.OrderNumber, order.Status.ToString(), request.Status));
    }

    public async Task<PagedResult<CustomerOrderRequestQueueItem>> ListCancellationRequestsAsync(string? status, PageQuery page, CancellationToken ct)
    {
        if (!branchScope.HasPermission("orders.manage")) return new([], page.SafePage, page.SafePageSize, 0);
        var query = from request in db.OrderCancellationRequests.AsNoTracking()
                    join order in branchScope.ForUserBranches(db.Orders.AsNoTracking()) on request.OrderId equals order.Id
                    join customer in db.Customers.AsNoTracking() on request.CustomerId equals customer.Id into customers
                    from customer in customers.DefaultIfEmpty()
                    where request.RequestKind == "Review" && (string.IsNullOrWhiteSpace(status) || request.Status == status)
                    orderby request.CreatedAt
                    select new CustomerOrderRequestQueueItem(request.Id, order.Id, order.OrderNumber, request.CustomerId,
                        customer == null ? null : customer.Name, customer == null ? null : customer.Phone, request.Reason,
                        null, request.Status, request.RequestKind, request.QuotedRefundAmount, request.QuotedFeeAmount,
                        request.RefundDestination, request.PolicySnapshot, request.CreatedAt, request.DecidedAtUtc, request.DecisionNote);
        var total = await query.LongCountAsync(ct);
        var items = await query.Skip((page.SafePage - 1) * page.SafePageSize).Take(page.SafePageSize).ToListAsync(ct);
        return new(items, page.SafePage, page.SafePageSize, total);
    }

    public async Task<PagedResult<CustomerOrderRequestQueueItem>> ListChangeRequestsAsync(string? status, PageQuery page, CancellationToken ct)
    {
        if (!branchScope.HasPermission("orders.manage")) return new([], page.SafePage, page.SafePageSize, 0);
        var query = from request in db.OrderChangeRequests.AsNoTracking()
                    join order in branchScope.ForUserBranches(db.Orders.AsNoTracking()) on request.OrderId equals order.Id
                    join customer in db.Customers.AsNoTracking() on request.CustomerId equals customer.Id into customers
                    from customer in customers.DefaultIfEmpty()
                    where string.IsNullOrWhiteSpace(status) || request.Status == status
                    orderby request.CreatedAt
                    select new CustomerOrderRequestQueueItem(request.Id, order.Id, order.OrderNumber, request.CustomerId,
                        customer == null ? null : customer.Name, customer == null ? null : customer.Phone, string.Empty,
                        request.Details, request.Status, null, null, null, null, null, request.CreatedAt, request.DecidedAtUtc, request.DecisionNote);
        var total = await query.LongCountAsync(ct);
        var items = await query.Skip((page.SafePage - 1) * page.SafePageSize).Take(page.SafePageSize).ToListAsync(ct);
        return new(items, page.SafePage, page.SafePageSize, total);
    }

    public async Task<OrderManagementResult<CustomerOrderRequestQueueItem>> DecideCancellationAsync(Guid requestId,
        CustomerOrderRequestDecision request, string idempotencyKey, Guid staffUserId, CancellationToken ct)
    {
        if (!branchScope.HasPermission("orders.manage")) return AdminFailure("FORBIDDEN", "Order management permission is required.");
        if (!ValidIdempotencyKey(idempotencyKey)) return AdminFailure("IDEMPOTENCY_KEY_REQUIRED", "A valid Idempotency-Key header is required.");
        if (!IsDecision(request.Decision)) return AdminFailure("INVALID_DECISION", "Decision must be Approve or Reject.");
        var item = await db.OrderCancellationRequests.SingleOrDefaultAsync(x => x.Id == requestId && x.RequestKind == "Review", ct);
        if (item is null) return AdminFailure("REQUEST_NOT_FOUND", "Cancellation request not found.");
        var order = await branchScope.ForUserBranches(db.Orders).SingleOrDefaultAsync(x => x.Id == item.OrderId, ct);
        if (order is null) return AdminFailure("REQUEST_NOT_FOUND", "Cancellation request not found.");
        if (item.Status != "Pending")
            return item.DecisionIdempotencyKey == idempotencyKey && item.Status.Equals(request.Decision == "Approve" ? "Approved" : "Rejected", StringComparison.OrdinalIgnoreCase)
                ? OrderManagementResult<CustomerOrderRequestQueueItem>.Success(await MapCancellationQueueItemAsync(item, order, ct))
                : AdminFailure("REQUEST_ALREADY_DECIDED", "This request has already been decided.");
        var approve = request.Decision.Equals("Approve", StringComparison.OrdinalIgnoreCase);
        await using var transaction = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        RefundRecord? refund = null;
        if (approve)
        {
            if (!OrderService.CanTransition(order.Status, OrderStatus.Cancelled) || order.Status is OrderStatus.ReadyForCollection or OrderStatus.OutForDelivery)
                return AdminFailure("INVALID_TRANSITION", "The order can no longer be cancelled.");
            var quote = new CustomerCancellationQuoteResponse(order.Id, order.OrderNumber, order.AmountPaid,
                item.QuotedRefundAmount, item.QuotedFeeAmount, item.RefundDestination, item.PolicySnapshot);
            refund = await CreateRefundAsync(order, quote, item.Reason, staffUserId, "cancellation-approval-refund:" + item.Id.ToString("N"), ct);
            item.RefundRecordId = refund?.Id;
        }
        item.Status = approve ? "Approved" : "Rejected";
        item.DecisionIdempotencyKey = idempotencyKey;
        item.DecidedByUserId = staffUserId; item.DecidedAtUtc = DateTime.UtcNow; item.DecisionNote = request.Note?.Trim();
        if (approve)
        {
            var transition = await orders.TransitionAsStaffAsync(order.Id, OrderStatus.Cancelled,
                $"Customer cancellation approved: {item.Reason}", staffUserId, ct);
            if (transition != OrderTransitionResult.Success)
            {
                if (transaction is not null) await transaction.RollbackAsync(ct);
                return AdminFailure(transition.ToString().ToUpperInvariant(), "The order could not be cancelled.");
            }
        }
        else
        {
            orders.RecordStaffAction(order, staffUserId, "cancellation-rejected", request.Note ?? item.Reason);
            await db.SaveChangesAsync(ct);
        }
        if (transaction is not null) await transaction.CommitAsync(ct);
        if (refund is not null && refunds is not null) await refunds.NotifyRequestedAsync(refund.Id, ct);
        await NotifyParticipantsAsync(order, approve ? "Cancellation approved" : "Cancellation rejected",
            $"cancellation-request:{item.Id:N}:decision:{item.Status}", !approve, ct);
        return OrderManagementResult<CustomerOrderRequestQueueItem>.Success(await MapCancellationQueueItemAsync(item, order, ct));
    }

    public async Task<OrderManagementResult<CustomerOrderRequestQueueItem>> DecideChangeAsync(Guid requestId,
        CustomerOrderRequestDecision request, string idempotencyKey, Guid staffUserId, CancellationToken ct)
    {
        if (!branchScope.HasPermission("orders.manage")) return AdminFailure("FORBIDDEN", "Order management permission is required.");
        if (!ValidIdempotencyKey(idempotencyKey)) return AdminFailure("IDEMPOTENCY_KEY_REQUIRED", "A valid Idempotency-Key header is required.");
        if (!IsDecision(request.Decision)) return AdminFailure("INVALID_DECISION", "Decision must be Approve or Reject.");
        var item = await db.OrderChangeRequests.SingleOrDefaultAsync(x => x.Id == requestId, ct);
        if (item is null) return AdminFailure("REQUEST_NOT_FOUND", "Change request not found.");
        var order = await branchScope.ForUserBranches(db.Orders).SingleOrDefaultAsync(x => x.Id == item.OrderId, ct);
        if (order is null) return AdminFailure("REQUEST_NOT_FOUND", "Change request not found.");
        var approve = request.Decision.Equals("Approve", StringComparison.OrdinalIgnoreCase);
        if (item.Status != "Pending")
            return item.DecisionIdempotencyKey == idempotencyKey && item.Status.Equals(approve ? "Approved" : "Rejected", StringComparison.OrdinalIgnoreCase)
                ? OrderManagementResult<CustomerOrderRequestQueueItem>.Success(await MapChangeQueueItemAsync(item, order, ct))
                : AdminFailure("REQUEST_ALREADY_DECIDED", "This request has already been decided.");
        if (approve && order.Status is OrderStatus.ReadyForCollection or OrderStatus.OutForDelivery or OrderStatus.Delivered or OrderStatus.Collected or OrderStatus.Completed or OrderStatus.Cancelled or OrderStatus.Refunded)
            return AdminFailure("INVALID_TRANSITION", "The order can no longer be changed.");
        item.Status = approve ? "Approved" : "Rejected";
        item.DecisionIdempotencyKey = idempotencyKey;
        item.DecidedByUserId = staffUserId; item.DecidedAtUtc = DateTime.UtcNow; item.DecisionNote = request.Note?.Trim();
        orders.RecordStaffAction(order, staffUserId, approve ? "change-approved" : "change-rejected", request.Note ?? item.Details);
        await db.SaveChangesAsync(ct);
        await NotifyParticipantsAsync(order, approve ? "Change request approved" : "Change request rejected",
            $"change-request:{item.Id:N}:decision:{item.Status}", true, ct);
        return OrderManagementResult<CustomerOrderRequestQueueItem>.Success(await MapChangeQueueItemAsync(item, order, ct));
    }

    public async Task<TenantCancellationSettingsResponse> GetSettingsAsync(CancellationToken ct)
    {
        var values = await db.TenantSettings.AsNoTracking().Where(x => x.Key == "CancellationCutoffHours" ||
            x.Key == "CancellationRefundPolicy" || x.Key == "CancellationFeePercentage")
            .ToDictionaryAsync(x => x.Key, x => x.Value, StringComparer.OrdinalIgnoreCase, ct);
        var hours = int.TryParse(values.GetValueOrDefault("CancellationCutoffHours"), out var parsedHours) ? Math.Clamp(parsedHours, 0, 720) : 24;
        var policy = OrderService.NormalizeRefundPolicy(values.GetValueOrDefault("CancellationRefundPolicy"));
        var fee = decimal.TryParse(values.GetValueOrDefault("CancellationFeePercentage"), System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture, out var parsedFee) ? Math.Clamp(parsedFee, 0m, 100m) : 0m;
        return new(hours, policy, fee);
    }

    public async Task<TenantCancellationSettingsResponse> UpdateSettingsAsync(TenantCancellationSettingsRequest request,
        Guid staffUserId, CancellationToken ct)
    {
        var policy = OrderService.NormalizeRefundPolicy(request.RefundPolicy);
        await UpsertSettingAsync("CancellationCutoffHours", request.CancellationCutoffHours.ToString(System.Globalization.CultureInfo.InvariantCulture), ct);
        await UpsertSettingAsync("CancellationRefundPolicy", policy, ct);
        await UpsertSettingAsync("CancellationFeePercentage", request.CancellationFeePercentage.ToString(System.Globalization.CultureInfo.InvariantCulture), ct);
        db.AuditLogs.Add(new AuditLog { TenantId = db.CurrentTenantId, UserId = staffUserId, Action = "tenant.cancellation-policy.updated",
            Entity = "TenantSetting", EntityId = db.CurrentTenantId, At = DateTime.UtcNow,
            AfterJson = JsonSerializer.Serialize(new { request.CancellationCutoffHours, RefundPolicy = policy, request.CancellationFeePercentage }, JsonOptions) });
        await db.SaveChangesAsync(ct);
        return new(request.CancellationCutoffHours, policy, request.CancellationFeePercentage);
    }

    private async Task UpsertSettingAsync(string key, string value, CancellationToken ct)
    {
        var setting = await db.TenantSettings.SingleOrDefaultAsync(x => x.Key == key, ct);
        if (setting is null) db.TenantSettings.Add(new TenantSetting { Key = key, Value = value });
        else setting.Value = value;
    }

    private Task<RefundRecord?> CreateRefundAsync(Order order, CustomerCancellationQuoteResponse quote,
        string reason, Guid? staffUserId, string idempotencyKey, CancellationToken ct) =>
        refunds?.CreateCancellationRefundAsync(order, quote.RefundAmount, reason, quote.Destination, staffUserId, idempotencyKey, ct)
        ?? Task.FromResult<RefundRecord?>(null);

    private async Task NotifyParticipantsAsync(Order order, string message, string dedupeKey, bool notifyCustomer, CancellationToken ct)
    {
        if (notifications is null) return;
        if (notifyCustomer && order.CustomerId.HasValue)
        {
            var customer = await db.Customers.Where(x => x.Id == order.CustomerId.Value).Select(x => new { x.Name, x.Email }).SingleOrDefaultAsync(ct);
            if (customer is not null)
                await notifications.QueueAsync("order-updated", customer.Email, customer.Name,
                    new Dictionary<string, string?> { ["name"] = customer.Name, ["orderNumber"] = order.OrderNumber,
                        ["status"] = order.Status.ToString(), ["note"] = message,
                        ["orderUrl"] = $"/account/orders/{order.Id}" }, ct, dedupeKey + ":customer");
        }
        await NotifyBranchStaffAsync(order, message, dedupeKey + ":staff", ct);
    }

    private async Task NotifyBranchStaffAsync(Order order, string message, string dedupeKey, CancellationToken ct)
    {
        if (notifications is null) return;
        var staff = await db.Users.Where(x => x.IsActive && db.UserBranches.Any(a => a.BranchId == order.BranchId && a.UserId == x.Id))
            .Select(x => new { x.Email, x.FullName }).ToListAsync(ct);
        foreach (var member in staff)
            await notifications.QueueAsync("order-updated", member.Email, member.FullName,
                new Dictionary<string, string?> { ["name"] = member.FullName, ["orderNumber"] = order.OrderNumber,
                    ["status"] = order.Status.ToString(), ["note"] = message }, ct, dedupeKey + ":" + member.Email);
    }

    private async Task<CustomerOrderRequestQueueItem> MapCancellationQueueItemAsync(OrderCancellationRequest item, Order order, CancellationToken ct)
    {
        var customer = await db.Customers.Where(x => x.Id == item.CustomerId).Select(x => new { x.Name, x.Phone }).SingleOrDefaultAsync(ct);
        return new(item.Id, order.Id, order.OrderNumber, item.CustomerId, customer?.Name, customer?.Phone, item.Reason, null,
            item.Status, item.RequestKind, item.QuotedRefundAmount, item.QuotedFeeAmount, item.RefundDestination,
            item.PolicySnapshot, item.CreatedAt, item.DecidedAtUtc, item.DecisionNote);
    }

    private async Task<CustomerOrderRequestQueueItem> MapChangeQueueItemAsync(OrderChangeRequest item, Order order, CancellationToken ct)
    {
        var customer = await db.Customers.Where(x => x.Id == item.CustomerId).Select(x => new { x.Name, x.Phone }).SingleOrDefaultAsync(ct);
        return new(item.Id, order.Id, order.OrderNumber, item.CustomerId, customer?.Name, customer?.Phone, string.Empty,
            item.Details, item.Status, null, null, null, null, null, item.CreatedAt, item.DecidedAtUtc, item.DecisionNote);
    }

    private static bool ValidIdempotencyKey(string? key) => !string.IsNullOrWhiteSpace(key) && key.Length <= 128;
    private static bool IsDecision(string? decision) => decision?.Equals("Approve", StringComparison.OrdinalIgnoreCase) == true ||
        decision?.Equals("Reject", StringComparison.OrdinalIgnoreCase) == true;
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static CustomerOrderOperationResult<CustomerOrderActionResponse> Success(CustomerOrderActionResponse value) =>
        CustomerOrderOperationResult<CustomerOrderActionResponse>.Success(value);
    private static CustomerOrderOperationResult<CustomerOrderActionResponse> Failure(string code, string message) => CustomerOrderOperationResult<CustomerOrderActionResponse>.Failure(code, message);
    private static CustomerOrderOperationResult<CustomerOrderActionResponse> NotFound() => Failure("ORDER_NOT_FOUND", "Order not found.");
    private static OrderManagementResult<CustomerOrderRequestQueueItem> AdminFailure(string code, string message) => OrderManagementResult<CustomerOrderRequestQueueItem>.Failure(code, message);
}
