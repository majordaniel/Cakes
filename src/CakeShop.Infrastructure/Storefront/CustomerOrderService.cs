using CakeShop.Application.Storefront;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.Storefront;

public sealed class CustomerOrderService(AppDbContext db, OrderService orderService)
{
    public async Task<CustomerOrderOperationResult<CustomerDashboardResponse>> DashboardAsync(Guid customerId, CancellationToken ct)
    {
        var orders = db.Orders.AsNoTracking().Where(x => x.CustomerId == customerId);
        var active = orders.Where(x => x.Status != OrderStatus.Cancelled && x.Status != OrderStatus.Completed && x.Status != OrderStatus.Refunded);
        var rows = await active.OrderBy(x => x.RequestedDate).Take(5).Select(x => new
        {
            Order = x,
            Branch = db.Branches.Where(b => b.Id == x.BranchId).Select(b => b.Name).FirstOrDefault() ?? "Store branch",
            Count = db.OrderItems.Count(i => i.OrderId == x.Id),
            Thumbnail = db.OrderAttachments.Where(a => a.OrderId == x.Id && a.Kind == "ProductImage").Select(a => a.Url).FirstOrDefault()
        }).ToListAsync(ct);
        var membership = await db.Customers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == customerId, ct);
        if (membership is null) return CustomerOrderOperationResult<CustomerDashboardResponse>.Failure("CUSTOMER_NOT_FOUND", "Customer membership not found.");
        var currentUtc = DateTime.UtcNow;
        var activeCount = await active.CountAsync(ct);
        var upcomingCount = await active.CountAsync(x => x.RequestedDate >= DateOnly.FromDateTime(currentUtc), ct);
        var outstanding = await active.SumAsync(x => (decimal?)x.BalanceDue, ct) ?? 0m;
        var available = await orderService.GetCustomerAvailableActionsAsync(rows.Select(x => x.Order).ToArray(), ct);
        var recent = rows.Select(x => ToListItem(x.Order, x.Branch, x.Count, x.Thumbnail, available[x.Order.Id])).ToArray();
        return CustomerOrderOperationResult<CustomerDashboardResponse>.Success(new(membership.Name, activeCount, upcomingCount, outstanding, recent));
    }

    public async Task<CustomerOrderOperationResult<CustomerOrderListResponse>> ListAsync(Guid customerId,
        string? status, DateOnly? from, DateOnly? to, string? query, string? fulfilmentType, int page, int pageSize, CancellationToken ct)
    {
        page = Math.Max(page, 1); pageSize = Math.Clamp(pageSize, 1, 100);
        var orders = db.Orders.AsNoTracking().Where(x => x.CustomerId == customerId);
        if (!string.IsNullOrWhiteSpace(status))
        {
            var statuses = status.Trim().ToLowerInvariant() switch
            {
                "active" => Enum.GetValues<OrderStatus>().Where(value => value is not (OrderStatus.Cancelled or OrderStatus.Completed or OrderStatus.Refunded)).ToArray(),
                "completed" => [OrderStatus.Completed],
                "cancelled" => [OrderStatus.Cancelled],
                _ => Enum.TryParse<OrderStatus>(status, true, out var parsed) ? [parsed] : []
            };
            orders = orders.Where(x => statuses.Contains(x.Status));
        }
        if (from.HasValue) orders = orders.Where(x => x.RequestedDate >= from.Value);
        if (to.HasValue) orders = orders.Where(x => x.RequestedDate <= to.Value);
        if (!string.IsNullOrWhiteSpace(query)) orders = orders.Where(x => x.OrderNumber.Contains(query.Trim()));
        if (!string.IsNullOrWhiteSpace(fulfilmentType)) orders = orders.Where(x => x.FulfilmentType == fulfilmentType.Trim().ToLowerInvariant());
        var count = await orders.CountAsync(ct);
        var pageRows = await orders.OrderByDescending(x => x.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).Select(x => new
        {
            Order = x,
            Branch = db.Branches.Where(b => b.Id == x.BranchId).Select(b => b.Name).FirstOrDefault() ?? "Store branch",
            Count = db.OrderItems.Count(i => i.OrderId == x.Id),
            Thumbnail = db.OrderAttachments.Where(a => a.OrderId == x.Id && a.Kind == "ProductImage").Select(a => a.Url).FirstOrDefault()
        }).ToListAsync(ct);
        var available = await orderService.GetCustomerAvailableActionsAsync(pageRows.Select(x => x.Order).ToArray(), ct);
        return CustomerOrderOperationResult<CustomerOrderListResponse>.Success(new(pageRows.Select(x => ToListItem(x.Order, x.Branch, x.Count, x.Thumbnail, available[x.Order.Id])).ToArray(), page, pageSize, count, (int)Math.Ceiling(count / (double)pageSize)));
    }

    public async Task<CustomerOrderOperationResult<CustomerOrderDetailResponse>> DetailAsync(Guid customerId, Guid orderId, CancellationToken ct)
    {
        var order = await db.Orders.AsNoTracking().SingleOrDefaultAsync(x => x.Id == orderId && x.CustomerId == customerId, ct);
        if (order is null) return CustomerOrderOperationResult<CustomerOrderDetailResponse>.Failure("ORDER_NOT_FOUND", "Order not found.");
        var branch = await db.Branches.AsNoTracking().SingleOrDefaultAsync(x => x.Id == order.BranchId, ct);
        var slot = await db.TimeSlots.AsNoTracking().SingleOrDefaultAsync(x => x.Id == order.TimeSlotId, ct);
        var lines = await db.OrderItems.AsNoTracking().Where(x => x.OrderId == order.Id).OrderBy(x => x.CreatedAt).ToListAsync(ct);
        var items = new List<CustomerOrderLineResponse>();
        foreach (var line in lines)
        {
            var options = await db.OrderItemOptions.AsNoTracking().Where(x => x.OrderItemId == line.Id)
                .OrderBy(x => x.CreatedAt).Select(x => x.GroupNameSnapshot + ": " + x.ValueNameSnapshot).ToArrayAsync(ct);
            var addOns = await db.OrderItemAddOns.AsNoTracking().Where(x => x.OrderItemId == line.Id)
                .OrderBy(x => x.CreatedAt).Select(x => x.NameSnapshot).ToArrayAsync(ct);
            var attachments = await db.OrderAttachments.AsNoTracking().Where(x => x.OrderItemId == line.Id || (x.OrderId == order.Id && x.OrderItemId == null))
                .OrderBy(x => x.CreatedAt).Select(x => x.Url).ToArrayAsync(ct);
            items.Add(new(line.Id, line.ProductId, line.ProductNameSnapshot, line.Quantity, line.UnitPriceSnapshot, line.LineTotalSnapshot,
                line.MessageOnCake, options, addOns, attachments));
        }
        var history = await db.OrderStatusHistory.AsNoTracking().Where(x => x.OrderId == order.Id)
            .OrderBy(x => x.ChangedAtUtc).ToListAsync(ct);
        var timeline = history.Select(x => new CustomerOrderTimelineEntry(x.NewStatus.ToString(), Label(x.NewStatus, order.FulfilmentType), x.ChangedAtUtc, x.Reason)).ToList();
        if (timeline.Count == 0) timeline.Add(new(order.Status.ToString(), Label(order.Status, order.FulfilmentType), order.CreatedAt, null));
        var payments = await db.Payments.AsNoTracking().Where(x => x.OrderId == order.Id).OrderBy(x => x.InitiatedAtUtc)
            .Select(x => new CustomerOrderPaymentResponse(x.Id, x.Amount, x.Currency, x.Method.ToString(), x.Provider,
                x.Reference, x.Status.ToString(), x.ProofUrl, x.InitiatedAtUtc, x.ConfirmedAtUtc)).ToArrayAsync(ct);
        var availableActions = (await orderService.GetCustomerAvailableActionsAsync([order], ct))[order.Id];
        var dto = new CustomerOrderDetailResponse(order.Id, order.OrderNumber, order.CreatedAt, order.Status.ToString(), Label(order.Status, order.FulfilmentType),
            order.PaymentStatus.ToString(), order.FulfilmentType, branch?.Name ?? "Store branch", branch?.Address, branch?.Phone,
            order.DeliveryAddressSnapshot, order.RequestedDate, slot?.StartsAt.ToString("HH:mm") ?? string.Empty,
            slot?.EndsAt.ToString("HH:mm") ?? string.Empty, order.Subtotal, order.DiscountTotal, order.DeliveryFee,
            order.TaxTotal, order.GrandTotal, order.AmountPaid, order.BalanceDue, items, timeline, payments, availableActions);
        return CustomerOrderOperationResult<CustomerOrderDetailResponse>.Success(dto);
    }

    public async Task<CustomerOrderOperationResult<PublicOrderTrackingResponse>> TrackAsync(PublicOrderTrackingRequest request, CancellationToken ct)
    {
        var number = request.OrderNumber.Trim(); var contact = request.Contact.Trim();
        if (number.Length is < 3 or > 40 || contact.Length is < 5 or > 254)
            return CustomerOrderOperationResult<PublicOrderTrackingResponse>.Failure("ORDER_NOT_FOUND", "Order not found.");
        var order = await db.Orders.AsNoTracking().SingleOrDefaultAsync(x => x.OrderNumber == number &&
            ((x.RecipientPhone != null && x.RecipientPhone == contact) || db.Customers.Any(c => c.Id == x.CustomerId && (c.Phone == contact || c.Email == contact))), ct);
        if (order is null) return CustomerOrderOperationResult<PublicOrderTrackingResponse>.Failure("ORDER_NOT_FOUND", "Order not found.");
        var lastUpdated = await db.OrderStatusHistory.Where(x => x.OrderId == order.Id).Select(x => (DateTime?)x.ChangedAtUtc).MaxAsync(ct) ?? order.CreatedAt;
        return CustomerOrderOperationResult<PublicOrderTrackingResponse>.Success(new(order.OrderNumber, order.Status.ToString(), Label(order.Status, order.FulfilmentType), lastUpdated));
    }

    public static string Label(OrderStatus status, string fulfilmentType) => status switch
    {
        OrderStatus.Draft or OrderStatus.PendingPayment => "Awaiting payment",
        OrderStatus.PaymentReview => "Payment under review",
        OrderStatus.Confirmed => "Order confirmed",
        OrderStatus.InProduction => "Being prepared",
        OrderStatus.QualityCheck => "Final checks",
        OrderStatus.ReadyForCollection => fulfilmentType == "delivery" ? "Ready for dispatch" : "Ready for pickup",
        OrderStatus.OutForDelivery => "On the way",
        OrderStatus.Delivered => "Delivered, awaiting your confirmation",
        OrderStatus.Collected => "Collected, awaiting your confirmation",
        OrderStatus.Completed => "Completed",
        OrderStatus.Cancelled => "Cancelled",
        OrderStatus.Refunded => "Refunded",
        _ => status.ToString()
    };

    private static CustomerOrderListItem ToListItem(Order order, string branch, int count, string? thumbnail, IReadOnlyList<string> availableActions) => new(
        order.Id, order.OrderNumber, order.CreatedAt, order.Status.ToString(), Label(order.Status, order.FulfilmentType),
        order.FulfilmentType, branch, order.RequestedDate, order.GrandTotal, order.BalanceDue, order.PaymentStatus.ToString(), count, thumbnail, availableActions);
}
