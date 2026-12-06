using System.Security.Cryptography;
using System.Text;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Common;
using CakeShop.Application.Storefront;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure.Finance;
using CakeShop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using CakeShop.Infrastructure;

namespace CakeShop.Infrastructure.Storefront;

public sealed class OrderManagementService(AppDbContext db, OrderService orders, CartService carts,
    StorefrontBranchService branches, StorefrontCatalogService catalog, AvailabilityService availability, PaymentsService payments,
    BranchScope branchScope, INotificationQueue? notifications = null, IConfiguration? configuration = null,
    RefundService? refundService = null)
{
    private static readonly string[] AssistedChannels = ["Phone", "WhatsApp", "Instagram", "WalkIn"];

    public async Task<PagedResult<AdminOrderListItem>> ListAsync(AdminOrderQuery query, CancellationToken ct)
    {
        var page = Math.Clamp(query.Page, 1, 5000);
        var size = Math.Clamp(query.PageSize, 1, 100);
        var source = branchScope.ForUserBranches(db.Orders.AsNoTracking());
        if (query.BranchId.HasValue) source = source.Where(x => x.BranchId == query.BranchId.Value);
        if (Enum.TryParse<OrderStatus>(query.Status, true, out var status)) source = source.Where(x => x.Status == status);
        if (query.From.HasValue) source = source.Where(x => x.RequestedDate >= query.From.Value);
        if (query.To.HasValue) source = source.Where(x => x.RequestedDate <= query.To.Value);
        if (!string.IsNullOrWhiteSpace(query.Channel)) source = source.Where(x => x.Channel == query.Channel);
        if (!string.IsNullOrWhiteSpace(query.FulfilmentType)) source = source.Where(x => x.FulfilmentType == query.FulfilmentType);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            var customerIds = db.Customers.AsNoTracking().Where(x => x.Name.Contains(term) ||
                (x.Phone != null && x.Phone.Contains(term)) || (x.Email != null && x.Email.Contains(term))).Select(x => x.Id);
            source = source.Where(x => x.OrderNumber.Contains(term) || (x.CustomerId.HasValue && customerIds.Contains(x.CustomerId.Value)) ||
                (x.RecipientName != null && x.RecipientName.Contains(term)) || (x.RecipientPhone != null && x.RecipientPhone.Contains(term)));
        }
        var total = await source.CountAsync(ct);
        var rows = await (from order in source
                          join customer in db.Customers.AsNoTracking() on order.CustomerId equals customer.Id into customers
                          from customer in customers.DefaultIfEmpty()
                          orderby order.RequestedDate, order.CreatedAt
                          select new AdminOrderListItem(order.Id, order.OrderNumber, customer == null ? order.RecipientName : customer.Name,
                              customer == null ? order.RecipientPhone : customer.Phone, order.BranchId, order.Channel,
                              order.FulfilmentType, order.RequestedDate, order.Status.ToString(), order.PaymentStatus.ToString(),
                              order.GrandTotal, order.AmountPaid, order.BalanceDue, order.CreatedAt))
            .Skip((page - 1) * size).Take(size).ToListAsync(ct);
        return new PagedResult<AdminOrderListItem>(rows, page, size, total);
    }

    public async Task<AdminOrderDetail?> DetailAsync(Guid id, CancellationToken ct)
    {
        var order = await branchScope.ForUserBranches(db.Orders.AsNoTracking()).SingleOrDefaultAsync(x => x.Id == id, ct);
        return order is null ? null : await MapDetailAsync(order, ct);
    }

    public async Task<IReadOnlyList<OrderCustomerLookupResult>> LookupCustomersAsync(string search, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(search)) return [];
        var term = search.Trim();
        return await db.Customers.AsNoTracking().Where(x => x.Name.Contains(term) ||
                (x.Phone != null && x.Phone.Contains(term)) || (x.Email != null && x.Email.Contains(term)))
            .OrderBy(x => x.Name).Take(20)
            .Select(x => new OrderCustomerLookupResult(x.Id, x.Name, x.Phone, x.Email, x.CustomerAccountId.HasValue))
            .ToListAsync(ct);
    }

    public async Task<AdminOrderPage> ListCustomerOrdersAsync(Guid customerId, int page, int pageSize, CancellationToken ct)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        if (!await db.Customers.AnyAsync(x => x.Id == customerId && x.Status == "Active", ct)) return new([], page, pageSize, 0, 0);
        var query = db.Orders.AsNoTracking().Where(x => x.CustomerId == customerId);
        var count = await query.CountAsync(ct);
        var items = await (from order in query
                           join customer in db.Customers.AsNoTracking() on order.CustomerId equals customer.Id into customers
                           from customer in customers.DefaultIfEmpty()
                           orderby order.CreatedAt descending
                           select new AdminOrderListItem(order.Id, order.OrderNumber, customer == null ? order.RecipientName : customer.Name,
                               customer == null ? order.RecipientPhone : customer.Phone, order.BranchId, order.Channel, order.FulfilmentType,
                               order.RequestedDate, order.Status.ToString(), order.PaymentStatus.ToString(), order.GrandTotal,
                               order.AmountPaid, order.BalanceDue, order.CreatedAt))
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new(items, page, pageSize, count, (int)Math.Ceiling(count / (double)pageSize));
    }

    public async Task<OrderManagementResult<AssistedOrderResponse>> CreateAssistedAsync(AssistedOrderRequest request,
        Guid staffUserId, CancellationToken ct)
    {
        if (!AssistedChannels.Contains(request.Channel, StringComparer.OrdinalIgnoreCase))
            return OrderManagementResult<AssistedOrderResponse>.Failure("INVALID_CHANNEL", "Assisted orders must use Phone, WhatsApp, Instagram, or WalkIn.");
        var channel = AssistedChannels.Single(x => x.Equals(request.Channel, StringComparison.OrdinalIgnoreCase));
        if (!branchScope.HasPermission("orders.create") || !await branchScope.CanAccessAsync(request.BranchId, ct))
            return OrderManagementResult<AssistedOrderResponse>.Failure("FORBIDDEN", "You cannot create orders for this branch.");
        if (request.Payment is not null && !branchScope.HasPermission("payments.manage"))
            return OrderManagementResult<AssistedOrderResponse>.Failure("FORBIDDEN", "Payment management permission is required.");
        var customer = await ResolveCustomerAsync(request.Customer, ct);
        if (customer is null) return OrderManagementResult<AssistedOrderResponse>.Failure("CUSTOMER_NOT_FOUND", "The customer membership could not be found.");
        var fulfillment = request.FulfilmentType.Equals("delivery", StringComparison.OrdinalIgnoreCase) ? "delivery" : "pickup";
        var token = "staff-assisted-" + Guid.NewGuid().ToString("N");
        foreach (var line in request.Items)
        {
            var add = await carts.AddItemAsync(null, token, new CartItemRequest(request.BranchId, fulfillment,
                request.DeliveryZoneId, request.DeliveryAddress, line.ProductId, line.OptionValueIds, line.AddOnIds,
                line.MessageOnCake, line.ReferenceImageUrl, line.Quantity), ct);
            if (!add.IsSuccess)
                return OrderManagementResult<AssistedOrderResponse>.Failure(add.ErrorCode ?? "ITEM_UNAVAILABLE", add.ErrorMessage ?? "An item cannot be added.");
        }

        var checkout = await orders.CheckoutAssistedAsync(customer.Id, token, channel, "staff-" + Guid.NewGuid().ToString("N"),
            new CheckoutRequest(request.RequestedDate, request.TimeSlotId, customer.Name, customer.Phone,
                null, request.Notes), ct);
        if (!checkout.IsSuccess)
            return OrderManagementResult<AssistedOrderResponse>.Failure(checkout.ErrorCode ?? "ORDER_CREATE_FAILED", checkout.ErrorMessage ?? "The order could not be created.");

        var createdOrder = await db.Orders.SingleAsync(x => x.Id == checkout.Value!.Id, ct);
        var createdLines = await db.OrderItems.Where(x => x.OrderId == createdOrder.Id).OrderBy(x => x.CreatedAt).ToListAsync(ct);
        foreach (var tuple in createdLines.Zip(request.Items))
            tuple.First.DesignNotes = tuple.Second.DesignNotes;
        db.AuditLogs.Add(new AuditLog { TenantId = db.CurrentTenantId, UserId = staffUserId, Action = "order.assisted-created",
            Entity = "Order", EntityId = createdOrder.Id, AfterJson = System.Text.Json.JsonSerializer.Serialize(new { channel, request.BranchId }), At = DateTime.UtcNow });
        await db.SaveChangesAsync(ct);

        string? paymentUrl = null;
        if (request.Payment is not null)
        {
            var method = request.Payment.Method;
            if (method.Equals("Gateway", StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(request.Payment.Provider))
                    return OrderManagementResult<AssistedOrderResponse>.Failure("PROVIDER_REQUIRED", "Choose a payment gateway.");
                var initiated = await payments.InitiateAsync(customer.Id, null, "staff-link-" + Guid.NewGuid().ToString("N"),
                    new InitiatePaymentRequest(createdOrder.Id, request.Payment.Provider, request.Payment.Amount, customer.Email), ct);
                if (!initiated.IsSuccess)
                    return OrderManagementResult<AssistedOrderResponse>.Failure(initiated.ErrorCode ?? "PAYMENT_LINK_FAILED", initiated.ErrorMessage ?? "Could not create a payment link.");
                paymentUrl = initiated.Value!.PaymentUrl;
            }
            else
            {
                var recorded = await RecordAssistedPaymentAsync(createdOrder, request.Payment, staffUserId, ct);
                if (!recorded.IsSuccess)
                    return OrderManagementResult<AssistedOrderResponse>.Failure(recorded.ErrorCode!, recorded.ErrorMessage!);
            }
        }
        createdOrder = await db.Orders.SingleAsync(x => x.Id == createdOrder.Id, ct);
        return OrderManagementResult<AssistedOrderResponse>.Success(new(await MapDetailAsync(createdOrder, ct), paymentUrl));
    }

    public async Task<OrderTransitionResult> TransitionAsync(Guid id, OrderStatus status, string reason, Guid staffUserId, CancellationToken ct) =>
        await orders.TransitionAsStaffAsync(id, status, reason, staffUserId, ct);

    public async Task<OrderManagementResult<AdminOrderNote>> AddNoteAsync(Guid id, AddOrderNoteRequest request, Guid staffUserId, CancellationToken ct)
    {
        var order = await branchScope.ForUserBranches(db.Orders).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (order is null) return OrderManagementResult<AdminOrderNote>.Failure("ORDER_NOT_FOUND", "Order not found.");
        if (!branchScope.HasPermission("orders.manage")) return OrderManagementResult<AdminOrderNote>.Failure("FORBIDDEN", "Order management permission is required.");
        var note = new OrderNote { OrderId = id, CreatedByUserId = staffUserId, IsCustomerVisible = request.IsCustomerVisible, Body = request.Body.Trim() };
        db.OrderNotes.Add(note);
        AddAudit("order.note.added", id, new { request.IsCustomerVisible }, staffUserId);
        await db.SaveChangesAsync(ct);
        if (request.IsCustomerVisible) await NotifyCustomerAsync(order, "order-updated", new Dictionary<string, string?> { ["note"] = request.Body }, ct);
        return OrderManagementResult<AdminOrderNote>.Success(new(note.Id, note.Body, note.IsCustomerVisible, staffUserId, note.CreatedAt));
    }

    public async Task<OrderManagementResult<AdminOrderAttachment>> AddAttachmentAsync(Guid id, AddOrderAttachmentRequest request, Guid staffUserId, CancellationToken ct)
    {
        var order = await branchScope.ForUserBranches(db.Orders).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (order is null) return OrderManagementResult<AdminOrderAttachment>.Failure("ORDER_NOT_FOUND", "Order not found.");
        if (!branchScope.HasPermission("orders.manage")) return OrderManagementResult<AdminOrderAttachment>.Failure("FORBIDDEN", "Order management permission is required.");
        if (request.OrderItemId.HasValue && !await db.OrderItems.AnyAsync(x => x.Id == request.OrderItemId && x.OrderId == id, ct))
            return OrderManagementResult<AdminOrderAttachment>.Failure("ORDER_ITEM_NOT_FOUND", "The item is not part of this order.");
        var attachment = new OrderAttachment { OrderId = id, OrderItemId = request.OrderItemId, Url = request.Url,
            Kind = request.Kind, FileName = request.FileName };
        db.OrderAttachments.Add(attachment);
        AddAudit("order.attachment.added", id, new { request.Kind, request.FileName }, staffUserId);
        await db.SaveChangesAsync(ct);
        return OrderManagementResult<AdminOrderAttachment>.Success(new(attachment.Id, attachment.OrderItemId, attachment.Url, attachment.Kind, attachment.FileName, attachment.CreatedAt));
    }

    public async Task<OrderManagementResult<AdminOrderDetail>> EditAsync(Guid id, EditOrderRequest request, Guid staffUserId, CancellationToken ct)
    {
        var order = await branchScope.ForUserBranches(db.Orders).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (order is null) return OrderManagementResult<AdminOrderDetail>.Failure("ORDER_NOT_FOUND", "Order not found.");
        if (!branchScope.HasPermission("orders.manage")) return OrderManagementResult<AdminOrderDetail>.Failure("FORBIDDEN", "Order management permission is required.");
        if (order.Status is OrderStatus.OutForDelivery or OrderStatus.Delivered or OrderStatus.Collected or OrderStatus.Completed or OrderStatus.Cancelled or OrderStatus.Refunded)
            return OrderManagementResult<AdminOrderDetail>.Failure("ORDER_NO_LONGER_EDITABLE", "A fulfilled or closed order cannot be edited.");
        var productionStarted = order.Status is OrderStatus.InProduction or OrderStatus.QualityCheck or OrderStatus.ReadyForCollection;
        if (productionStarted && (!request.ManagerOverride || !branchScope.HasPermission("orders.override-production-edit")))
            return OrderManagementResult<AdminOrderDetail>.Failure("PRODUCTION_ALREADY_STARTED", "This order cannot be edited after production starts without the manager override permission.");
        var before = new { order.RequestedDate, order.TimeSlotId, order.RecipientName, order.RecipientPhone, order.Notes };
        if ((request.RequestedDate.HasValue && request.RequestedDate.Value != order.RequestedDate) ||
            (request.TimeSlotId.HasValue && request.TimeSlotId.Value != order.TimeSlotId))
        {
            var date = request.RequestedDate ?? order.RequestedDate;
            var slotId = request.TimeSlotId ?? order.TimeSlotId;
            var items = await db.OrderItems.Where(x => x.OrderId == id).Select(x => x.ProductId).Distinct().ToArrayAsync(ct);
            var optionIds = await db.OrderItemOptions.Where(x => db.OrderItems.Any(i => i.Id == x.OrderItemId && i.OrderId == id) && x.OptionValueId.HasValue)
                .Select(x => x.OptionValueId!.Value).ToArrayAsync(ct);
            var available = await availability.GetAvailabilityAsync(new(order.BranchId, string.Join(',', items), date, string.Join(',', optionIds)), ct);
            if (available is null || !available.Dates.Any(d => d.Date == date && d.TimeSlots.Any(s => s.Id == slotId)))
                return OrderManagementResult<AdminOrderDetail>.Failure("SLOT_UNAVAILABLE", "That date and time slot is no longer available.");
            order.RequestedDate = date; order.TimeSlotId = slotId;
            var reservations = await db.CapacityReservations.Where(x => x.OrderId == id &&
                (x.Status == CapacityReservationStatus.Active || x.Status == CapacityReservationStatus.Confirmed)).ToListAsync(ct);
            foreach (var reservation in reservations) { reservation.RequestedDate = date; reservation.TimeSlotId = slotId; }
        }
        if (order.FulfilmentType == "delivery" && request.DeliveryAddress is not null)
        {
            var zone = await branches.MatchZoneAsync(order.DeliveryZoneId, request.DeliveryAddress, ct);
            if (zone is null || zone.Id != order.DeliveryZoneId ||
                !await db.BranchDeliveryZones.AnyAsync(x => x.BranchId == order.BranchId && x.DeliveryZoneId == zone.Id, ct))
                return OrderManagementResult<AdminOrderDetail>.Failure("DELIVERY_ZONE_UNAVAILABLE", "The new address is outside this branch's delivery area.");
            order.DeliveryZoneId = zone.Id;
        }
        if (request.Items is not null)
        {
            foreach (var line in request.Items)
            {
                var item = await db.OrderItems.SingleOrDefaultAsync(x => x.Id == line.OrderItemId && x.OrderId == id, ct);
                if (item is null) return OrderManagementResult<AdminOrderDetail>.Failure("ORDER_ITEM_NOT_FOUND", "An edited item is not part of this order.");
                item.MessageOnCake = line.MessageOnCake;
                item.DesignNotes = line.DesignNotes;
            }
        }
        order.RecipientName = request.RecipientName?.Trim() ?? order.RecipientName;
        order.RecipientPhone = request.RecipientPhone?.Trim() ?? order.RecipientPhone;
        order.DeliveryAddressSnapshot = request.DeliveryAddress?.Trim() ?? order.DeliveryAddressSnapshot;
        order.GiftMessage = request.GiftMessage?.Trim() ?? order.GiftMessage;
        order.Notes = request.Notes?.Trim() ?? order.Notes;
        AddAudit("order.edited", id, new { before, request.ManagerOverride, request.OverrideReason }, staffUserId);
        await db.SaveChangesAsync(ct);
        await NotifyCustomerAsync(order, "order-updated", new Dictionary<string, string?> { ["orderNumber"] = order.OrderNumber }, ct);
        return OrderManagementResult<AdminOrderDetail>.Success(await MapDetailAsync(order, ct));
    }

    public async Task<OrderManagementResult<AdminOrderDetail>> ReassignBranchAsync(Guid id, ReassignOrderBranchRequest request, Guid staffUserId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Reason)) return OrderManagementResult<AdminOrderDetail>.Failure("REASON_REQUIRED", "A reassignment reason is required.");
        var order = await branchScope.ForUserBranches(db.Orders).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (order is null) return OrderManagementResult<AdminOrderDetail>.Failure("ORDER_NOT_FOUND", "Order not found.");
        if (!branchScope.HasPermission("orders.reassign-branch") || !await branchScope.CanAccessAsync(request.BranchId, ct))
            return OrderManagementResult<AdminOrderDetail>.Failure("FORBIDDEN", "Branch reassignment permission is required for both branches.");
        if (order.BranchId == request.BranchId)
            return OrderManagementResult<AdminOrderDetail>.Failure("SAME_BRANCH", "The order is already assigned to this branch.");
        if (order.Status is not (OrderStatus.Draft or OrderStatus.PendingPayment or OrderStatus.PaymentReview or OrderStatus.Confirmed))
            return OrderManagementResult<AdminOrderDetail>.Failure("PRODUCTION_ALREADY_STARTED", "An order can only be reassigned before production starts.");
        var productIds = await db.OrderItems.Where(x => x.OrderId == id).Select(x => x.ProductId).Distinct().ToArrayAsync(ct);
        var options = await branches.GetOptionsAsync(new(order.FulfilmentType, string.Join(',', productIds), order.DeliveryZoneId,
            null, null, order.DeliveryAddressSnapshot), ct);
        if (!options.Any(x => x.Id == request.BranchId))
            return OrderManagementResult<AdminOrderDetail>.Failure("BRANCH_UNAVAILABLE", "The selected branch cannot fulfil every item in this order.");
        var selectedOptionIds = await db.OrderItemOptions.Where(x => db.OrderItems.Any(i => i.Id == x.OrderItemId && i.OrderId == id) && x.OptionValueId.HasValue)
            .Select(x => x.OptionValueId!.Value).ToArrayAsync(ct);
        var oldSlot = await db.TimeSlots.AsNoTracking().SingleOrDefaultAsync(x => x.Id == order.TimeSlotId, ct);
        if (oldSlot is null) return OrderManagementResult<AdminOrderDetail>.Failure("TIME_SLOT_NOT_FOUND", "The order time slot no longer exists.");
        var available = await availability.GetAvailabilityAsync(new(request.BranchId, string.Join(',', productIds), order.RequestedDate,
            string.Join(',', selectedOptionIds)), ct);
        var replacementSlot = available?.Dates.Where(d => d.Date == order.RequestedDate).SelectMany(d => d.TimeSlots)
            .FirstOrDefault(s => s.StartsAt == oldSlot.StartsAt && s.EndsAt == oldSlot.EndsAt);
        if (replacementSlot is null)
            return OrderManagementResult<AdminOrderDetail>.Failure("CAPACITY_UNAVAILABLE", "The new branch has no capacity for the requested date and slot.");
        var lines = await db.OrderItems.Where(x => x.OrderId == id).ToListAsync(ct);
        foreach (var line in lines)
        {
            var valueIds = await db.OrderItemOptions.Where(x => x.OrderItemId == line.Id && x.OptionValueId.HasValue)
                .Select(x => x.OptionValueId!.Value).ToArrayAsync(ct);
            var addonIds = await db.OrderItemAddOns.Where(x => x.OrderItemId == line.Id && x.AddOnId.HasValue)
                .Select(x => x.AddOnId!.Value).ToArrayAsync(ct);
            var quote = await catalog.QuoteAsync(line.ProductSlugSnapshot, new(request.BranchId, valueIds, addonIds), ct);
            if (!quote.IsSuccess || quote.Value!.Total != line.UnitPriceSnapshot)
                return OrderManagementResult<AdminOrderDetail>.Failure("PRICE_CHANGED", "The new branch has a different price for at least one order item.");
        }
        var previousBranch = order.BranchId;
        order.BranchId = request.BranchId; order.TimeSlotId = replacementSlot.Id;
        var reservations = await db.CapacityReservations.Where(x => x.OrderId == id &&
            (x.Status == CapacityReservationStatus.Active || x.Status == CapacityReservationStatus.Confirmed)).ToListAsync(ct);
        foreach (var reservation in reservations) { reservation.BranchId = request.BranchId; reservation.TimeSlotId = replacementSlot.Id; }
        AddAudit("order.branch.reassigned", id, new { previousBranch, request.BranchId, request.Reason }, staffUserId);
        await db.SaveChangesAsync(ct);
        await NotifyCustomerAsync(order, "order-updated", new Dictionary<string, string?> { ["orderNumber"] = order.OrderNumber }, ct);
        await NotifyBranchStaffAsync(previousBranch, order, "order reassigned away", ct);
        await NotifyBranchStaffAsync(request.BranchId, order, "order reassigned to this branch", ct);
        return OrderManagementResult<AdminOrderDetail>.Success(await MapDetailAsync(order, ct));
    }

    public async Task<OrderManagementResult<RefundRecordResponse>> CancelAsync(Guid id, string reason, Guid staffUserId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(reason)) return OrderManagementResult<RefundRecordResponse>.Failure("REASON_REQUIRED", "A cancellation reason is required.");
        var order = await branchScope.ForUserBranches(db.Orders).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (order is null) return OrderManagementResult<RefundRecordResponse>.Failure("ORDER_NOT_FOUND", "Order not found.");
        if (!branchScope.HasPermission("orders.manage")) return OrderManagementResult<RefundRecordResponse>.Failure("FORBIDDEN", "Order management permission is required.");
        await using var transaction = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        var transition = await orders.TransitionAsStaffAsync(id, OrderStatus.Cancelled, reason, staffUserId, ct);
        if (transition != OrderTransitionResult.Success)
            return OrderManagementResult<RefundRecordResponse>.Failure(transition.ToString().ToUpperInvariant(), "The order cannot be cancelled in its current state.");
        var paid = await db.Payments.Where(x => x.OrderId == id && x.Status == PaymentState.Confirmed).SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        var refundPaymentId = await db.Payments.Where(x => x.OrderId == id && x.Status == PaymentState.Confirmed)
            .OrderByDescending(x => x.ConfirmedAtUtc).Select(x => (Guid?)x.Id).FirstOrDefaultAsync(ct);
        var refund = paid > 0m && refundService is not null
            ? await refundService.CreateCancellationRefundAsync(order, paid, reason.Trim(), "OriginalPaymentMethod", staffUserId,
                "staff-cancel-refund:" + id.ToString("N"), ct)
            : null;
        if (refund is not null) AddAudit("refund.requested", id, new { refund.Amount, refund.Status }, staffUserId);
        await db.SaveChangesAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        if (refund is not null && refundService is not null) await refundService.NotifyRequestedAsync(refund.Id, ct);
        return OrderManagementResult<RefundRecordResponse>.Success(refund is null
            ? new RefundRecordResponse(Guid.Empty, id, 0m, reason.Trim(), "Paid", DateTime.UtcNow, null, null, null)
            : ToResponse(refund));
    }

    public async Task<OrderManagementResult<RefundRecordResponse>> ReviewRefundAsync(Guid refundId, string decision,
        string? note, Guid staffUserId, CancellationToken ct)
    {
        if (refundService is null) return OrderManagementResult<RefundRecordResponse>.Failure("REFUND_WORKFLOW_UNAVAILABLE", "Refund workflow is unavailable.");
        var result = decision.Equals("rejected", StringComparison.OrdinalIgnoreCase)
            ? await refundService.RejectAsync(refundId, $"legacy-refund:{refundId:N}:reject", note, staffUserId, ct)
            : decision.Equals("paid", StringComparison.OrdinalIgnoreCase) || decision.Equals("approved", StringComparison.OrdinalIgnoreCase)
                ? await refundService.ApproveAsync(refundId, $"legacy-refund:{refundId:N}:approve", note, staffUserId, ct)
                : null;
        if (result is null) return OrderManagementResult<RefundRecordResponse>.Failure("INVALID_DECISION", "Decision must be Approved or Rejected.");
        if (!result.IsSuccess) return OrderManagementResult<RefundRecordResponse>.Failure(result.ErrorCode!, result.ErrorMessage!);
        var value = result.Value!;
        return OrderManagementResult<RefundRecordResponse>.Success(new(value.Id, value.OrderId, value.Amount, value.Reason,
            value.Status, value.CreatedAt, value.ApprovedByUserId, value.ApprovedAtUtc, value.ReviewNote));
    }

    private async Task<OrderManagementResult<PaymentSummary>> RecordAssistedPaymentAsync(Order order, AssistedPaymentRequest input,
        Guid staffUserId, CancellationToken ct)
    {
        if (!branchScope.HasPermission("payments.manage")) return OrderManagementResult<PaymentSummary>.Failure("FORBIDDEN", "Payment management permission is required.");
        if (!Enum.TryParse<PaymentMethod>(input.Method, true, out var method) || method is PaymentMethod.Gateway)
            return OrderManagementResult<PaymentSummary>.Failure("INVALID_PAYMENT_METHOD", "Assisted payments must be cash, POS, or bank transfer.");
        var amount = input.Amount ?? order.BalanceDue;
        if (amount <= 0m || amount > order.BalanceDue) return OrderManagementResult<PaymentSummary>.Failure("INVALID_PAYMENT_AMOUNT", "Payment amount must be positive and no greater than the balance due.");
        var isTransfer = method == PaymentMethod.BankTransfer;
        var payment = new Payment { OrderId = order.Id, CustomerId = order.CustomerId, Method = method,
            Provider = "staff-assisted", Reference = "STAFF-" + Guid.NewGuid().ToString("N"), PayerReference = input.Reference,
            IdempotencyKey = "assisted-" + Guid.NewGuid().ToString("N"), IdempotencyScopeHash = Hash(order.Id.ToString()),
            RequestHash = Hash($"{order.Id}:{amount}:{method}"), Amount = amount, Status = isTransfer ? PaymentState.PendingReview : PaymentState.Confirmed,
            ReceivedByUserId = staffUserId, ConfirmedByUserId = isTransfer ? null : staffUserId,
            ConfirmedAtUtc = isTransfer ? null : DateTime.UtcNow };
        db.Payments.Add(payment);
        if (isTransfer)
        {
            var transition = await orders.TransitionAsStaffAsync(order.Id, OrderStatus.PaymentReview, "Assisted bank transfer recorded", staffUserId, ct);
            if (transition != OrderTransitionResult.Success) return OrderManagementResult<PaymentSummary>.Failure(transition.ToString(), "Could not move order to payment review.");
        }
        else
        {
            var previous = await db.Payments.Where(x => x.OrderId == order.Id && x.Status == PaymentState.Confirmed)
                .SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
            order.ApplyConfirmedPaymentTotal(previous + amount);
            if (order.Status == OrderStatus.PendingPayment && order.AmountPaid >= order.MinimumDepositAmount)
            {
                var transition = await orders.TransitionAsStaffAsync(order.Id, OrderStatus.Confirmed, "Assisted payment recorded", staffUserId, ct);
                if (transition != OrderTransitionResult.Success) return OrderManagementResult<PaymentSummary>.Failure(transition.ToString(), "Could not confirm the order.");
            }
        }
        AddAudit("payment.assisted-recorded", order.Id, new { method, amount, isTransfer }, staffUserId);
        await db.SaveChangesAsync(ct);
        return OrderManagementResult<PaymentSummary>.Success(new(payment.Id, payment.Method.ToString(), payment.Provider,
            payment.Reference, payment.Amount, payment.Status.ToString(), payment.InitiatedAtUtc, payment.ConfirmedAtUtc));
    }

    private async Task<Customer?> ResolveCustomerAsync(AssistedCustomerRequest input, CancellationToken ct)
    {
        if (input.CustomerId.HasValue) return await db.Customers.SingleOrDefaultAsync(x => x.Id == input.CustomerId.Value, ct);
        var phone = Normalize(input.Phone); var email = input.Email?.Trim().ToLowerInvariant();
        var customer = await db.Customers.FirstOrDefaultAsync(x => (phone != null && x.Phone == phone) ||
            (email != null && x.Email != null && x.Email.ToLower() == email), ct);
        if (customer is not null) return customer;
        customer = new Customer { Name = input.Name.Trim(), Phone = phone, Email = email, CustomerAccountId = null };
        db.Customers.Add(customer);
        await db.SaveChangesAsync(ct);
        return customer;
    }

    private async Task<AdminOrderDetail> MapDetailAsync(Order order, CancellationToken ct)
    {
        var customer = order.CustomerId.HasValue ? await db.Customers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == order.CustomerId, ct) : null;
        var items = await db.OrderItems.AsNoTracking().Where(x => x.OrderId == order.Id).OrderBy(x => x.CreatedAt).ToListAsync(ct);
        var itemIds = items.Select(x => x.Id).ToArray();
        var options = await db.OrderItemOptions.AsNoTracking().Where(x => itemIds.Contains(x.OrderItemId)).ToListAsync(ct);
        var addons = await db.OrderItemAddOns.AsNoTracking().Where(x => itemIds.Contains(x.OrderItemId)).ToListAsync(ct);
        var lines = items.Select(x => new AdminOrderLine(x.Id, x.ProductId, x.ProductNameSnapshot, x.Quantity,
            x.UnitPriceSnapshot, x.LineTotalSnapshot, x.MessageOnCake, x.DesignNotes,
            options.Where(o => o.OrderItemId == x.Id).Select(o => new OrderSnapshotOption(o.GroupNameSnapshot, o.ValueNameSnapshot, o.KindSnapshot, o.PriceAdjustmentSnapshot)).ToArray(),
            addons.Where(a => a.OrderItemId == x.Id).Select(a => new OrderSnapshotAddOn(a.NameSnapshot, a.UnitPriceSnapshot)).ToArray())).ToArray();
        var timeline = await db.OrderStatusHistory.AsNoTracking().Where(x => x.OrderId == order.Id).OrderBy(x => x.ChangedAtUtc)
            .Select(x => new AdminOrderTimelineItem(x.PreviousStatus.HasValue ? x.PreviousStatus.Value.ToString() : null,
                x.NewStatus.ToString(), x.ActorType, x.Reason, x.ChangedAtUtc)).ToListAsync(ct);
        var notes = await db.OrderNotes.AsNoTracking().Where(x => x.OrderId == order.Id).OrderBy(x => x.CreatedAt)
            .Select(x => new AdminOrderNote(x.Id, x.Body, x.IsCustomerVisible, x.CreatedByUserId, x.CreatedAt)).ToListAsync(ct);
        var attachments = await db.OrderAttachments.AsNoTracking().Where(x => x.OrderId == order.Id).OrderBy(x => x.CreatedAt)
            .Select(x => new AdminOrderAttachment(x.Id, x.OrderItemId, x.Url, x.Kind, x.FileName, x.CreatedAt)).ToListAsync(ct);
        var paymentRows = await db.Payments.AsNoTracking().Where(x => x.OrderId == order.Id).OrderBy(x => x.InitiatedAtUtc)
            .Select(x => new PaymentSummary(x.Id, x.Method.ToString(), x.Provider, x.Reference, x.Amount, x.Status.ToString(), x.InitiatedAtUtc, x.ConfirmedAtUtc)).ToListAsync(ct);
        return new(order.Id, order.OrderNumber, order.CustomerId, customer?.Name ?? order.RecipientName,
            customer?.Phone ?? order.RecipientPhone, customer?.Email, order.BranchId, order.Channel, order.FulfilmentType,
            order.DeliveryZoneId, order.RequestedDate, order.TimeSlotId, order.Status.ToString(), order.PaymentStatus.ToString(),
            order.Subtotal, order.DiscountTotal, order.DeliveryFee, order.TaxTotal, order.GrandTotal, order.AmountPaid, order.BalanceDue,
            order.RecipientName, order.RecipientPhone, order.DeliveryAddressSnapshot, order.GiftMessage, order.Notes,
            order.CreatedAt, lines, timeline, notes, attachments, paymentRows);
    }

    private async Task NotifyCustomerAsync(Order order, string eventKey, Dictionary<string, string?> values, CancellationToken ct)
    {
        if (notifications is null || !order.CustomerId.HasValue) return;
        var recipient = await db.Customers.Where(x => x.Id == order.CustomerId.Value).Select(x => new { x.Name, x.Email }).SingleOrDefaultAsync(ct);
        values["name"] = recipient?.Name; values["orderNumber"] = order.OrderNumber; values["status"] = order.Status.ToString();
        values.TryAdd("note", string.Empty);
        values["orderUrl"] = await NotificationLinkBuilder.OrderUrlAsync(db, order.Id,
            configuration ?? new ConfigurationBuilder().Build(), ct);
        await notifications.QueueAsync(eventKey, recipient?.Email, recipient?.Name, values, ct);
    }

    private async Task NotifyBranchStaffAsync(Guid branchId, Order order, string message, CancellationToken ct)
    {
        if (notifications is null) return;
        var staff = await db.Users.Where(x => x.IsActive && db.UserBranches.Any(a => a.BranchId == branchId && a.UserId == x.Id))
            .Select(x => new { x.Email, x.FullName }).ToListAsync(ct);
        foreach (var member in staff)
            await notifications.QueueAsync("order-updated", member.Email, member.FullName,
                new Dictionary<string, string?> { ["name"] = member.FullName, ["orderNumber"] = order.OrderNumber,
                    ["status"] = order.Status.ToString(), ["note"] = message }, ct);
    }

    private void AddAudit(string action, Guid orderId, object details, Guid userId) => db.AuditLogs.Add(new AuditLog
    {
        TenantId = db.CurrentTenantId, UserId = userId, Action = action, Entity = "Order", EntityId = orderId,
        AfterJson = System.Text.Json.JsonSerializer.Serialize(details), At = DateTime.UtcNow
    });
    private static RefundRecordResponse ToResponse(RefundRecord value) => new(value.Id, value.OrderId, value.Amount,
        value.Reason, value.Status.ToString(), value.CreatedAt, value.ReviewedByUserId, value.ReviewedAtUtc, value.ReviewNote);
    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}
