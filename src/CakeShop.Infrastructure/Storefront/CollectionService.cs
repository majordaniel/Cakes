using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CakeShop.Application.Storefront;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.Storefront;

public sealed class CollectionService(AppDbContext db, BranchScope branchScope, OrderService orders)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<CollectionQueuePage?> GetQueueAsync(CollectionQueueQuery query, CancellationToken ct)
    {
        if (!branchScope.HasAnyPermission("collection.view", "collection.manage")) return null;
        IQueryable<Order> source = branchScope.ForUserBranches(db.Orders.AsNoTracking())
            .Where(order => order.Status == OrderStatus.QualityCheck &&
                db.ProductionTickets.Any(ticket => ticket.OrderId == order.Id) &&
                !db.ProductionTickets.Any(ticket => ticket.OrderId == order.Id && ticket.Status != ProductionStatus.Ready));
        if (query.BranchId is Guid branchId) source = source.Where(order => order.BranchId == branchId);
        if (query.Date is DateOnly date) source = source.Where(order => order.RequestedDate == date);
        var total = await source.LongCountAsync(ct);
        var ordersPage = await source.OrderBy(order => order.RequestedDate).ThenBy(order => order.CreatedAt)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToListAsync(ct);
        var orderIds = ordersPage.Select(x => x.Id).ToArray();
        var customerIds = ordersPage.Where(x => x.CustomerId.HasValue).Select(x => x.CustomerId!.Value).Distinct().ToArray();
        var branchIds = ordersPage.Select(x => x.BranchId).Distinct().ToArray();
        var slotIds = ordersPage.Select(x => x.TimeSlotId).Distinct().ToArray();
        var customers = await db.Customers.AsNoTracking().Where(x => customerIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var branches = await db.Branches.AsNoTracking().Where(x => branchIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var slots = await db.TimeSlots.AsNoTracking().Where(x => slotIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var counts = await db.OrderItems.AsNoTracking().Where(x => orderIds.Contains(x.OrderId))
            .GroupBy(x => x.OrderId).Select(x => new { OrderId = x.Key, Count = x.Count() }).ToDictionaryAsync(x => x.OrderId, x => x.Count, ct);
        var results = ordersPage.Select(order => new CollectionQueueItem(order.Id, order.OrderNumber,
            order.CustomerId is Guid customerId && customers.TryGetValue(customerId, out var customer) ? customer.Name : order.RecipientName,
            order.CustomerId is Guid contactId && customers.TryGetValue(contactId, out var contact) ? contact.Phone ?? order.RecipientPhone : order.RecipientPhone,
            order.BranchId, branches[order.BranchId].Name, order.FulfilmentType, order.RequestedDate,
            slots.TryGetValue(order.TimeSlotId, out var slot) ? slot.StartsAt : TimeOnly.MinValue,
            counts.GetValueOrDefault(order.Id), order.BalanceDue, order.CreatedAt)).ToArray();
        return new(results, query.Page, query.PageSize, total);
    }

    public async Task<CollectionOperationResult<CollectionChecklistResponse>> GetChecklistAsync(Guid orderId, CancellationToken ct)
    {
        if (!branchScope.HasAnyPermission("collection.view", "collection.manage"))
            return CollectionOperationResult<CollectionChecklistResponse>.Failure("FORBIDDEN", "Collection view permission is required.");
        var order = await GetAccessibleOrderAsync(orderId, ct);
        if (order is null) return CollectionOperationResult<CollectionChecklistResponse>.Failure("ORDER_NOT_FOUND", "The collection order was not found.");
        if (order.Status != OrderStatus.QualityCheck || !await AllTicketsReadyAsync(order.Id, ct))
            return CollectionOperationResult<CollectionChecklistResponse>.Failure("NOT_READY_FOR_COLLECTION_CHECK", "All production tickets must be Ready before collection checks.");
        return CollectionOperationResult<CollectionChecklistResponse>.Success(await BuildChecklistAsync(order, ct));
    }

    public async Task<CollectionOperationResult<CollectionCheckResponse>> RecordCheckAsync(Guid orderId, CollectionCheckRequest request,
        Guid staffUserId, CancellationToken ct)
    {
        var order = await GetAccessibleOrderAsync(orderId, ct);
        if (order is null) return CollectionOperationResult<CollectionCheckResponse>.Failure("ORDER_NOT_FOUND", "The collection order was not found.");
        if (!branchScope.HasPermission("collection.manage")) return CollectionOperationResult<CollectionCheckResponse>.Failure("FORBIDDEN", "Collection management permission is required.");
        if (order.Status != OrderStatus.QualityCheck || !await AllTicketsReadyAsync(order.Id, ct))
            return CollectionOperationResult<CollectionCheckResponse>.Failure("NOT_READY_FOR_COLLECTION_CHECK", "All production tickets must be Ready before collection checks.");
        var checklist = await BuildChecklistAsync(order, ct);
        var keys = checklist.Items.Select(x => x.Key).ToHashSet(StringComparer.Ordinal);
        if (request.CheckedItems.Keys.Any(key => !keys.Contains(key)))
            return CollectionOperationResult<CollectionCheckResponse>.Failure("INVALID_CHECKLIST_ITEM", "The checklist contains an unknown item.");
        var filled = checklist.Items.Select(item => item with
        {
            IsChecked = request.CheckedItems.TryGetValue(item.Key, out var isChecked) && isChecked
        }).ToArray();
        if (request.Passed && filled.Any(item => !item.IsChecked))
            return CollectionOperationResult<CollectionCheckResponse>.Failure("CHECKLIST_INCOMPLETE", "Every checklist item must be checked before the inspection can pass.");
        if (request.Passed && filled.Any(item => !item.CanPass))
            return CollectionOperationResult<CollectionCheckResponse>.Failure("BALANCE_NOT_CLEARED", "The order balance must be cleared before the cake can pass collection checks.");
        if (!request.Passed && (string.IsNullOrWhiteSpace(request.Reason) || request.FailureDisposition is not (ProductionStatus.OnHold or ProductionStatus.Remake)))
            return CollectionOperationResult<CollectionCheckResponse>.Failure("FAILURE_DETAILS_REQUIRED", "A failure reason and OnHold or Remake disposition are required.");

        var record = new CollectionRecord { OrderId = order.Id, BranchId = order.BranchId,
            Outcome = request.Passed ? CollectionCheckOutcome.Passed : CollectionCheckOutcome.Failed,
            ChecklistJson = JsonSerializer.Serialize(filled, JsonOptions), Reason = request.Reason?.Trim(), CheckedByUserId = staffUserId };
        db.CollectionRecords.Add(record);
        var targetStatus = order.Status;
        if (!request.Passed)
        {
            var tickets = await db.ProductionTickets.Where(x => x.OrderId == order.Id).ToListAsync(ct);
            foreach (var ticket in tickets)
            {
                var previous = ticket.Status;
                ticket.Status = request.FailureDisposition!.Value;
                if (ticket.Status == ProductionStatus.Remake) ticket.Priority = ProductionPriority.High;
                db.ProductionStatusHistory.Add(new ProductionStatusHistory { ProductionTicketId = ticket.Id,
                    PreviousStatus = previous, NewStatus = ticket.Status, ChangedByUserId = staffUserId, Reason = request.Reason!.Trim() });
                AddAudit("collection.failed-ticket.returned", "ProductionTicket", ticket.Id, staffUserId,
                    new { order.OrderNumber, reason = request.Reason, disposition = ticket.Status.ToString() });
            }
            var transition = await orders.TransitionAsStaffAsync(order.Id, OrderStatus.InProduction,
                $"Collection check failed: {request.Reason!.Trim()}", staffUserId, ct);
            if (transition != OrderTransitionResult.Success)
                return CollectionOperationResult<CollectionCheckResponse>.Failure(transition.ToString().ToUpperInvariant(), "The order could not be returned to production.");
            targetStatus = OrderStatus.InProduction;
        }
        else
        {
            AddAudit("collection.check.passed", "CollectionRecord", record.Id, staffUserId, new { order.OrderNumber });
            await db.SaveChangesAsync(ct);
        }
        return CollectionOperationResult<CollectionCheckResponse>.Success(new(record.Id, order.Id, record.Outcome,
            record.Reason, record.CheckedAtUtc, targetStatus));
    }

    public async Task<CollectionOperationResult<CollectionSlipData>> PrintSlipAsync(Guid orderId, string format,
        Guid staffUserId, CancellationToken ct)
    {
        var order = await GetAccessibleOrderAsync(orderId, ct);
        if (order is null) return CollectionOperationResult<CollectionSlipData>.Failure("ORDER_NOT_FOUND", "The collection order was not found.");
        if (!branchScope.HasPermission("collection.manage")) return CollectionOperationResult<CollectionSlipData>.Failure("FORBIDDEN", "Collection management permission is required.");
        var record = await db.CollectionRecords.Where(x => x.OrderId == order.Id && x.Outcome == CollectionCheckOutcome.Passed)
            .OrderByDescending(x => x.CheckedAtUtc).FirstOrDefaultAsync(ct);
        if (record is null) return CollectionOperationResult<CollectionSlipData>.Failure("CHECKLIST_NOT_PASSED", "The slip is available after a passed collection check.");
        var branch = await db.Branches.AsNoTracking().SingleAsync(x => x.Id == order.BranchId, ct);
        var customer = order.CustomerId.HasValue ? await db.Customers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == order.CustomerId.Value, ct) : null;
        var items = await BuildSlipItemsAsync(order.Id, ct);
        var fulfilment = string.Equals(order.FulfilmentType, "pickup", StringComparison.OrdinalIgnoreCase)
            ? $"PICKUP at {branch.Name}"
            : $"DELIVERY to {order.DeliveryAddressSnapshot ?? string.Empty} from {branch.Name}";
        var printedAt = DateTime.UtcNow;
        var printLog = new CollectionSlipPrintLog { CollectionRecordId = record.Id, OrderId = order.Id,
            BranchId = order.BranchId, PrintedByUserId = staffUserId, PrintedAtUtc = printedAt,
            Format = string.Equals(format, "thermal", StringComparison.OrdinalIgnoreCase) ? "Thermal" : "A5" };
        db.CollectionSlipPrintLogs.Add(printLog);
        AddAudit("collection.slip.printed", "CollectionSlipPrintLog", printLog.Id, staffUserId,
            new { order.OrderNumber, format = printLog.Format });
        await db.SaveChangesAsync(ct);
        return CollectionOperationResult<CollectionSlipData>.Success(new(printLog.Id, order.OrderNumber,
            customer?.Name ?? order.RecipientName, customer?.Phone ?? order.RecipientPhone, items, fulfilment,
            $"cakeshop-order:{order.TenantId:N}:{order.OrderNumber}", order.GrandTotal, order.AmountPaid,
            order.BalanceDue, printedAt));
    }

    public async Task<CollectionOperationResult<CollectionSignOutResponse>> SignOutAsync(Guid orderId, Guid staffUserId, CancellationToken ct)
    {
        var order = await GetAccessibleOrderAsync(orderId, ct);
        if (order is null) return CollectionOperationResult<CollectionSignOutResponse>.Failure("ORDER_NOT_FOUND", "The collection order was not found.");
        if (!branchScope.HasPermission("collection.sign-out")) return CollectionOperationResult<CollectionSignOutResponse>.Failure("FORBIDDEN", "Collection sign-out permission is required.");
        if (order.Status != OrderStatus.QualityCheck)
            return CollectionOperationResult<CollectionSignOutResponse>.Failure("SIGN_OUT_NOT_ALLOWED", "Only an order in QualityCheck can be signed out.");
        var record = await db.CollectionRecords.Where(x => x.OrderId == order.Id).OrderByDescending(x => x.CheckedAtUtc).FirstOrDefaultAsync(ct);
        if (record?.Outcome != CollectionCheckOutcome.Passed)
            return CollectionOperationResult<CollectionSignOutResponse>.Failure("CHECKLIST_NOT_PASSED", "A passed collection checklist is required before sign-out.");
        if (!await AllTicketsReadyAsync(order.Id, ct))
            return CollectionOperationResult<CollectionSignOutResponse>.Failure("TICKETS_NOT_READY", "All production tickets must still be Ready.");

        var (pickupCode, pickupCodeHash) = await GeneratePickupCodeAsync(ct);
        var signedOutAt = DateTime.UtcNow;
        record.SignedOutByUserId = staffUserId;
        record.SignedOutAtUtc = signedOutAt;
        record.PickupCodeHash = pickupCodeHash;
        AddAudit("collection.order.signed-out", "CollectionRecord", record.Id, staffUserId, new { order.OrderNumber, signedOutAt });
        var transition = await orders.TransitionAsStaffAsync(order.Id, OrderStatus.ReadyForCollection,
            "Collection checklist passed and cake signed out", staffUserId, ct,
            new Dictionary<string, string?> { ["pickupCode"] = pickupCode });
        if (transition != OrderTransitionResult.Success)
            return CollectionOperationResult<CollectionSignOutResponse>.Failure(transition.ToString().ToUpperInvariant(), "The order could not be signed out.");
        return CollectionOperationResult<CollectionSignOutResponse>.Success(new(order.Id, order.OrderNumber,
            pickupCode, staffUserId, signedOutAt, order.Status));
    }

    public async Task<CollectionOperationResult<PickupReleaseResponse>> ReleasePickupAsync(Guid orderId,
        PickupReleaseRequest request, Guid staffUserId, CancellationToken ct)
    {
        var order = await GetAccessibleOrderAsync(orderId, ct);
        if (order is null) return CollectionOperationResult<PickupReleaseResponse>.Failure("ORDER_NOT_FOUND", "The collection order was not found.");
        if (!branchScope.HasPermission("collection.sign-out")) return CollectionOperationResult<PickupReleaseResponse>.Failure("FORBIDDEN", "Collection sign-out permission is required.");
        if (order.Status != OrderStatus.ReadyForCollection || !string.Equals(order.FulfilmentType, "pickup", StringComparison.OrdinalIgnoreCase))
            return CollectionOperationResult<PickupReleaseResponse>.Failure("PICKUP_NOT_READY", "Only signed-out pickup orders can be released.");
        if (order.BalanceDue > 0m)
            return CollectionOperationResult<PickupReleaseResponse>.Failure("BALANCE_DUE", "The order balance must be cleared before pickup release.");
        var codeHash = HashPickupCode(request.VerificationValue.Trim());
        var codeMatches = await db.CollectionRecords.AnyAsync(x => x.OrderId == order.Id && x.SignedOutAtUtc != null && x.PickupCodeHash == codeHash, ct);
        var numberMatches = string.Equals(order.OrderNumber, request.VerificationValue.Trim(), StringComparison.OrdinalIgnoreCase);
        if (!codeMatches && !numberMatches)
            return CollectionOperationResult<PickupReleaseResponse>.Failure("VERIFICATION_FAILED", "The order number or pickup code is invalid.");
        var record = await db.CollectionRecords.Where(x => x.OrderId == order.Id && x.SignedOutAtUtc != null)
            .OrderByDescending(x => x.SignedOutAtUtc).FirstOrDefaultAsync(ct);
        if (record is null) return CollectionOperationResult<PickupReleaseResponse>.Failure("SIGN_OUT_REQUIRED", "The order has no sign-out record.");
        var releasedAt = DateTime.UtcNow;
        record.PickupReleasedByUserId = staffUserId;
        record.PickupReleasedAtUtc = releasedAt;
        AddAudit("collection.pickup.released", "CollectionRecord", record.Id, staffUserId,
            new { order.OrderNumber, verification = numberMatches ? "OrderNumber" : "PickupCode", releasedAt });
        var transition = await orders.TransitionAsStaffAsync(order.Id, OrderStatus.Collected,
            "Pickup identity and cleared balance verified", staffUserId, ct);
        if (transition != OrderTransitionResult.Success)
            return CollectionOperationResult<PickupReleaseResponse>.Failure(transition.ToString().ToUpperInvariant(), "The pickup order could not be released.");
        return CollectionOperationResult<PickupReleaseResponse>.Success(new(order.Id, order.OrderNumber, staffUserId, releasedAt, order.Status));
    }

    private async Task<Order?> GetAccessibleOrderAsync(Guid orderId, CancellationToken ct)
    {
        var order = await db.Orders.SingleOrDefaultAsync(x => x.Id == orderId, ct);
        return order is not null && await branchScope.CanAccessAsync(order.BranchId, ct) ? order : null;
    }

    private async Task<bool> AllTicketsReadyAsync(Guid orderId, CancellationToken ct) =>
        await db.ProductionTickets.AnyAsync(x => x.OrderId == orderId, ct) &&
        !await db.ProductionTickets.AnyAsync(x => x.OrderId == orderId && x.Status != ProductionStatus.Ready, ct);

    private async Task<CollectionChecklistResponse> BuildChecklistAsync(Order order, CancellationToken ct)
    {
        var items = await db.OrderItems.AsNoTracking().Where(x => x.OrderId == order.Id).OrderBy(x => x.CreatedAt).ToListAsync(ct);
        var ids = items.Select(x => x.Id).ToArray();
        var options = await db.OrderItemOptions.AsNoTracking().Where(x => ids.Contains(x.OrderItemId)).ToListAsync(ct);
        var addOns = await db.OrderItemAddOns.AsNoTracking().Where(x => ids.Contains(x.OrderItemId)).ToListAsync(ct);
        var tickets = await db.ProductionTickets.AsNoTracking().Where(x => x.OrderId == order.Id).ToDictionaryAsync(x => x.OrderItemId, ct);
        var customerName = order.CustomerId.HasValue
            ? await db.Customers.AsNoTracking().Where(x => x.Id == order.CustomerId.Value).Select(x => x.Name).SingleOrDefaultAsync(ct)
            : order.RecipientName;
        var checklist = new List<CollectionChecklistItem>();
        foreach (var item in items)
        {
            var prefix = $"item:{item.Id:N}";
            var itemOptions = options.Where(x => x.OrderItemId == item.Id).ToList();
            AddOption("Size", "Size", "size");
            AddOption("Variety", "Variety", "variety");
            AddOption("Colour", "Colour", "colour");
            checklist.Add(new($"{prefix}:message", "Message", $"{item.ProductNameSnapshot} message on cake",
                item.MessageOnCake ?? "No message", false, true));
            var matchingAddOns = addOns.Where(x => x.OrderItemId == item.Id).Select(x => x.NameSnapshot).ToArray();
            checklist.Add(new($"{prefix}:addons", "Add-ons", $"{item.ProductNameSnapshot} add-ons",
                matchingAddOns.Length == 0 ? "No add-ons" : string.Join(", ", matchingAddOns), false, true));
            var allergens = tickets.TryGetValue(item.Id, out var productionTicket) ? productionTicket.Allergens : null;
            checklist.Add(new($"{prefix}:allergens", "Allergens", $"{item.ProductNameSnapshot} allergens",
                allergens ?? "No allergen information", false, true));
            checklist.Add(new($"{prefix}:design", "Design", $"{item.ProductNameSnapshot} design notes",
                item.DesignNotes ?? "No design notes", false, true));

            void AddOption(string kind, string label, string key)
            {
                var match = itemOptions.FirstOrDefault(x => string.Equals(x.KindSnapshot, kind, StringComparison.OrdinalIgnoreCase) ||
                    key == "colour" && string.Equals(x.KindSnapshot, "Color", StringComparison.OrdinalIgnoreCase));
                checklist.Add(new($"{prefix}:{key}", label, $"{item.ProductNameSnapshot} {label.ToLowerInvariant()}",
                    match?.ValueNameSnapshot ?? "Not specified", false, true));
            }
        }
        checklist.Add(new("order:balance", "Payment", "Order balance", order.BalanceDue == 0m ? "Cleared" : $"Due {order.BalanceDue:0.00}", false, order.BalanceDue == 0m));
        return new(order.Id, order.OrderNumber, customerName, checklist, order.BalanceDue, order.BalanceDue == 0m);
    }

    private async Task<IReadOnlyList<CollectionSlipItem>> BuildSlipItemsAsync(Guid orderId, CancellationToken ct)
    {
        var items = await db.OrderItems.AsNoTracking().Where(x => x.OrderId == orderId).OrderBy(x => x.CreatedAt).ToListAsync(ct);
        var ids = items.Select(x => x.Id).ToArray();
        var options = await db.OrderItemOptions.AsNoTracking().Where(x => ids.Contains(x.OrderItemId)).ToListAsync(ct);
        var addOns = await db.OrderItemAddOns.AsNoTracking().Where(x => ids.Contains(x.OrderItemId)).ToListAsync(ct);
        var tickets = await db.ProductionTickets.AsNoTracking().Where(x => x.OrderId == orderId).ToDictionaryAsync(x => x.OrderItemId, ct);
        return items.Select(item =>
        {
            var itemOptions = options.Where(x => x.OrderItemId == item.Id).ToArray();
            string GetOption(params string[] kinds) => itemOptions.FirstOrDefault(x => kinds.Contains(x.KindSnapshot, StringComparer.OrdinalIgnoreCase))?.ValueNameSnapshot ?? string.Empty;
            return new CollectionSlipItem(item.ProductNameSnapshot, item.Quantity, GetOption("Size"), GetOption("Variety"),
                GetOption("Colour", "Color"), item.MessageOnCake, item.DesignNotes,
                tickets.TryGetValue(item.Id, out var ticket) ? ticket.Allergens : null,
                addOns.Where(x => x.OrderItemId == item.Id).Select(x => x.NameSnapshot).ToArray());
        }).ToArray();
    }

    private async Task<(string Code, string Hash)> GeneratePickupCodeAsync(CancellationToken ct)
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
            var hash = HashPickupCode(code);
            var existsLocally = db.CollectionRecords.Local.Any(x => x.PickupCodeHash == hash);
            if (!existsLocally && !await db.CollectionRecords.AnyAsync(x => x.PickupCodeHash == hash, ct)) return (code, hash);
        }
        throw new InvalidOperationException("Unable to issue a unique pickup code.");
    }

    private void AddAudit(string action, string entity, Guid entityId, Guid userId, object after) => db.AuditLogs.Add(new AuditLog
    {
        TenantId = db.CurrentTenantId, UserId = userId, Action = action, Entity = entity, EntityId = entityId,
        AfterJson = JsonSerializer.Serialize(after, JsonOptions), At = DateTime.UtcNow
    });

    private static string HashPickupCode(string pickupCode) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(pickupCode)));
}

public sealed record CollectionQueuePage(IReadOnlyList<CollectionQueueItem> Items, int Page, int PageSize, long TotalCount);
