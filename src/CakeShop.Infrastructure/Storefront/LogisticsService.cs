using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Storefront;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CakeShop.Infrastructure.Storefront;

public sealed class LogisticsService(AppDbContext db, BranchScope branchScope, OrderService orders,
    INotificationQueue? notifications = null, IConfiguration? configuration = null)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<bool> CanUploadProofPhotoAsync(Guid deliveryId, Guid riderUserId, CancellationToken ct) =>
        branchScope.HasPermission("delivery.update-own") && await db.Deliveries.AnyAsync(x => x.Id == deliveryId &&
            x.RiderUserId == riderUserId && x.Status == DeliveryStatus.OutForDelivery, ct);

    public async Task<LogisticsOrdersPage?> GetOrdersAsync(LogisticsOrdersQuery query, CancellationToken ct)
    {
        if (!branchScope.HasAnyPermission("delivery.view", "delivery.manage")) return null;
        IQueryable<Order> source = branchScope.ForUserBranches(db.Orders.AsNoTracking()).Where(order =>
            db.CollectionRecords.Any(record => record.OrderId == order.Id && record.SignedOutAtUtc != null));
        if (query.BranchId is Guid branchId) source = source.Where(order => order.BranchId == branchId);
        if (query.Date is DateOnly date)
        {
            var tenant = await db.Tenants.AsNoTracking().SingleAsync(x => x.Id == db.CurrentTenantId, ct);
            var timezone = TimeZoneInfo.FindSystemTimeZoneById(tenant.TimeZone);
            var startLocal = DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);
            var endLocal = startLocal.AddDays(1);
            var startUtc = TimeZoneInfo.ConvertTimeToUtc(startLocal, timezone);
            var endUtc = TimeZoneInfo.ConvertTimeToUtc(endLocal, timezone);
            source = source.Where(order => order.FulfilmentType == "delivery"
                ? db.Deliveries.Any(delivery => delivery.OrderId == order.Id && delivery.ScheduledAtUtc >= startUtc && delivery.ScheduledAtUtc < endUtc) ||
                  !db.Deliveries.Any(delivery => delivery.OrderId == order.Id) && order.RequestedDate == date
                : order.RequestedDate == date);
        }
        if (!string.IsNullOrWhiteSpace(query.FulfilmentType))
            source = source.Where(order => order.FulfilmentType == query.FulfilmentType.ToLowerInvariant());
        var total = await source.LongCountAsync(ct);
        var pageOrders = await source.OrderBy(order => order.RequestedDate).ThenBy(order => order.CreatedAt)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToListAsync(ct);
        var items = await MapLogisticsOrdersAsync(pageOrders, ct);
        return new(items, query.Page, query.PageSize, total);
    }

    public async Task<IReadOnlyList<RiderDto>?> GetRidersAsync(Guid branchId, CancellationToken ct)
    {
        if (!branchScope.HasPermission("delivery.manage") || !await branchScope.CanAccessAsync(branchId, ct)) return null;
        var roleIds = await db.Roles.Where(x => x.Code == "dispatch-rider").Select(x => x.Id).ToArrayAsync(ct);
        var riderIds = await db.UserRoles.Where(x => roleIds.Contains(x.RoleId)).Select(x => x.UserId).Distinct().ToArrayAsync(ct);
        var users = await db.Users.AsNoTracking().Where(x => riderIds.Contains(x.Id) && x.IsActive && x.UserType == UserType.Staff &&
                db.UserBranches.Any(assignment => assignment.UserId == x.Id && assignment.BranchId == branchId))
            .OrderBy(x => x.FullName).Select(x => new RiderDto(x.Id, x.FullName, x.Phone, x.Email)).ToListAsync(ct);
        return users;
    }

    public async Task<DeliveryOperationResult<DeliveryAssignmentResponse>> AssignAsync(DeliveryAssignmentRequest request,
        Guid staffUserId, CancellationToken ct)
    {
        var order = await db.Orders.SingleOrDefaultAsync(x => x.Id == request.OrderId, ct);
        if (order is null) return DeliveryOperationResult<DeliveryAssignmentResponse>.Failure("ORDER_NOT_FOUND", "Order not found.");
        if (!await CanManageBranchAsync(order.BranchId, ct))
            return DeliveryOperationResult<DeliveryAssignmentResponse>.Failure("FORBIDDEN", "Delivery management permission is required for this branch.");
        var validation = await ValidateDispatchableOrderAsync(order, request.RiderUserId, ct);
        if (validation is not null) return DeliveryOperationResult<DeliveryAssignmentResponse>.Failure(validation.Value.Code, validation.Value.Message);
        var (delivery, otp, created) = await PrepareAssignmentAsync(order, request.RiderUserId, null, staffUserId, ct);
        if (delivery is null) return DeliveryOperationResult<DeliveryAssignmentResponse>.Failure("ASSIGNMENT_FAILED", "The delivery could not be assigned.");
        await db.SaveChangesAsync(ct);
        await NotifyEtaAsync(order, delivery, otp, ct);
        return DeliveryOperationResult<DeliveryAssignmentResponse>.Success(ToAssignmentResponse(delivery));
    }

    public async Task<DeliveryOperationResult<IReadOnlyList<DeliveryAssignmentResponse>>> AssignZoneBatchAsync(
        DeliveryBatchAssignmentRequest request, Guid staffUserId, CancellationToken ct)
    {
        if (!branchScope.HasPermission("delivery.manage") || !await branchScope.CanAccessAsync(request.BranchId, ct))
            return DeliveryOperationResult<IReadOnlyList<DeliveryAssignmentResponse>>.Failure("FORBIDDEN", "Delivery management permission is required for this branch.");
        if (!await IsRiderForBranchAsync(request.RiderUserId, request.BranchId, ct))
            return DeliveryOperationResult<IReadOnlyList<DeliveryAssignmentResponse>>.Failure("RIDER_NOT_AVAILABLE", "The rider is not assigned to this branch.");
        if (!await db.BranchDeliveryZones.AnyAsync(x => x.BranchId == request.BranchId && x.DeliveryZoneId == request.ZoneId, ct))
            return DeliveryOperationResult<IReadOnlyList<DeliveryAssignmentResponse>>.Failure("ZONE_NOT_SERVED", "The branch does not serve the selected delivery zone.");
        var ordersInZone = await db.Orders.Where(order => order.BranchId == request.BranchId && order.DeliveryZoneId == request.ZoneId &&
                order.RequestedDate == request.Date && order.FulfilmentType == "delivery" && order.Status == OrderStatus.ReadyForCollection &&
                db.CollectionRecords.Any(record => record.OrderId == order.Id && record.SignedOutAtUtc != null))
            .OrderBy(order => order.CreatedAt).ToListAsync(ct);
        if (ordersInZone.Count == 0)
            return DeliveryOperationResult<IReadOnlyList<DeliveryAssignmentResponse>>.Failure("NO_ELIGIBLE_ORDERS", "There are no signed-out delivery orders in this branch, zone, and day.");

        var assigned = new List<(Order Order, Delivery Delivery, string Otp)>();
        foreach (var order in ordersInZone)
        {
            var (delivery, otp, _) = await PrepareAssignmentAsync(order, request.RiderUserId, null, staffUserId, ct);
            if (delivery is null)
                return DeliveryOperationResult<IReadOnlyList<DeliveryAssignmentResponse>>.Failure("ASSIGNMENT_FAILED", "One of the zone deliveries could not be assigned.");
            assigned.Add((order, delivery, otp));
        }
        await db.SaveChangesAsync(ct);
        foreach (var entry in assigned) await NotifyEtaAsync(entry.Order, entry.Delivery, entry.Otp, ct);
        return DeliveryOperationResult<IReadOnlyList<DeliveryAssignmentResponse>>.Success(assigned.Select(x => ToAssignmentResponse(x.Delivery)).ToArray());
    }

    public async Task<RiderDeliveryPage?> GetRiderDeliveriesAsync(Guid riderUserId, DateOnly? date, int page, int pageSize, CancellationToken ct)
    {
        if (!branchScope.HasPermission("delivery.update-own")) return null;
        IQueryable<Delivery> source = db.Deliveries.AsNoTracking().Where(x => x.RiderUserId == riderUserId && x.Status != DeliveryStatus.Delivered);
        if (date is DateOnly dueDate) source = source.Where(x => x.ScheduledAtUtc.Date == dueDate.ToDateTime(TimeOnly.MinValue).Date);
        var total = await source.LongCountAsync(ct);
        var deliveries = await source.OrderBy(x => x.ScheduledAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var orderIds = deliveries.Select(x => x.OrderId).ToArray();
        var ordersById = await db.Orders.AsNoTracking().Where(x => orderIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var branchIds = deliveries.Select(x => x.BranchId).Distinct().ToArray();
        var branches = await db.Branches.AsNoTracking().Where(x => branchIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var zoneIds = deliveries.Where(x => x.ZoneId.HasValue).Select(x => x.ZoneId!.Value).Distinct().ToArray();
        var zones = await db.DeliveryZones.AsNoTracking().Where(x => zoneIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var customerIds = ordersById.Values.Where(x => x.CustomerId.HasValue).Select(x => x.CustomerId!.Value).Distinct().ToArray();
        var customers = await db.Customers.AsNoTracking().Where(x => customerIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var itemRows = await db.OrderItems.AsNoTracking().Where(x => orderIds.Contains(x.OrderId))
            .Select(x => new { x.OrderId, x.ProductNameSnapshot }).ToListAsync(ct);
        var itemNames = itemRows.GroupBy(x => x.OrderId).ToDictionary(x => x.Key, x => x.Select(y => y.ProductNameSnapshot).ToArray());
        var items = deliveries.Select(delivery =>
        {
            var order = ordersById[delivery.OrderId];
            customers.TryGetValue(order.CustomerId ?? Guid.Empty, out var customer);
            return new RiderDeliveryItem(delivery.Id, order.Id, order.OrderNumber, delivery.BranchId, branches[delivery.BranchId].Name,
                delivery.ZoneId is Guid zoneId && zones.TryGetValue(zoneId, out var zone) ? zone.Name : null, delivery.Status,
                order.Status.ToString(), delivery.ScheduledAtUtc, delivery.EtaAtUtc, customer?.Name ?? order.RecipientName,
                customer?.Phone ?? order.RecipientPhone, order.DeliveryAddressSnapshot, order.Notes,
                itemNames.GetValueOrDefault(order.Id) ?? []);
        }).ToArray();
        return new(items, page, pageSize, total);
    }

    public async Task<DeliveryOperationResult<DeliveryActionResponse>> StartDeliveryAsync(Guid deliveryId, Guid riderUserId, CancellationToken ct)
    {
        var delivery = await db.Deliveries.SingleOrDefaultAsync(x => x.Id == deliveryId && x.RiderUserId == riderUserId, ct);
        if (delivery is null) return DeliveryOperationResult<DeliveryActionResponse>.Failure("DELIVERY_NOT_FOUND", "Assigned delivery not found.");
        if (delivery.Status is not (DeliveryStatus.Assigned or DeliveryStatus.Rescheduled))
            return DeliveryOperationResult<DeliveryActionResponse>.Failure("INVALID_DELIVERY_STATUS", "Only an assigned or rescheduled delivery can start.");
        var order = await db.Orders.SingleOrDefaultAsync(x => x.Id == delivery.OrderId, ct);
        if (order is null || !await HasPassedSignOutAsync(order.Id, ct))
            return DeliveryOperationResult<DeliveryActionResponse>.Failure("SIGN_OUT_REQUIRED", "Collection sign-out is required before dispatch.");
        if (order.Status == OrderStatus.ReadyForCollection)
        {
            var transition = await orders.TransitionAsStaffAsync(order.Id, OrderStatus.OutForDelivery,
                "Rider started delivery", riderUserId, ct);
            if (transition != OrderTransitionResult.Success)
                return DeliveryOperationResult<DeliveryActionResponse>.Failure(transition.ToString().ToUpperInvariant(), "The order could not be marked OutForDelivery.");
        }
        else if (order.Status != OrderStatus.OutForDelivery)
            return DeliveryOperationResult<DeliveryActionResponse>.Failure("ORDER_NOT_READY", "The order is not ready to leave the branch.");

        var previous = delivery.Status;
        delivery.Status = DeliveryStatus.OutForDelivery;
        delivery.FailureReason = null;
        AddHistory(delivery, previous, DeliveryStatus.OutForDelivery, riderUserId, previous == DeliveryStatus.Rescheduled ? "Rescheduled delivery started" : "Rider departed branch");
        AddAudit("delivery.out-for-delivery", delivery, riderUserId, new { order.OrderNumber, previous });
        await db.SaveChangesAsync(ct);
        return DeliveryOperationResult<DeliveryActionResponse>.Success(new(delivery.Id, order.Id, delivery.Status, order.Status.ToString(), delivery.EtaAtUtc, DateTime.UtcNow));
    }

    public async Task<DeliveryOperationResult<DeliveryActionResponse>> MarkDeliveredAsync(Guid deliveryId,
        DeliveryProofRequest proof, Guid riderUserId, CancellationToken ct)
    {
        var delivery = await db.Deliveries.SingleOrDefaultAsync(x => x.Id == deliveryId && x.RiderUserId == riderUserId, ct);
        if (delivery is null) return DeliveryOperationResult<DeliveryActionResponse>.Failure("DELIVERY_NOT_FOUND", "Assigned delivery not found.");
        if (delivery.Status != DeliveryStatus.OutForDelivery)
            return DeliveryOperationResult<DeliveryActionResponse>.Failure("INVALID_DELIVERY_STATUS", "The delivery must be OutForDelivery before it can be completed.");
        var order = await db.Orders.SingleOrDefaultAsync(x => x.Id == delivery.OrderId, ct);
        if (order is null || order.Status != OrderStatus.OutForDelivery)
            return DeliveryOperationResult<DeliveryActionResponse>.Failure("ORDER_NOT_OUT_FOR_DELIVERY", "The order is not currently OutForDelivery.");
        if (!string.IsNullOrWhiteSpace(proof.Otp))
        {
            if (!FixedTimeEquals(delivery.DeliveryOtpHash, Hash(proof.Otp.Trim())))
                return DeliveryOperationResult<DeliveryActionResponse>.Failure("PROOF_INVALID", "The delivery OTP is invalid.");
            delivery.ProofType = DeliveryProofType.Otp;
            delivery.ProofUrl = null;
        }
        else if (!string.IsNullOrWhiteSpace(proof.PhotoUrl) && proof.PhotoUrl.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase))
        {
            delivery.ProofType = DeliveryProofType.Photo;
            delivery.ProofUrl = proof.PhotoUrl.Trim();
        }
        else return DeliveryOperationResult<DeliveryActionResponse>.Failure("PROOF_REQUIRED", "A valid OTP or tenant file photo URL is required.");

        var transition = await orders.TransitionAsStaffAsync(order.Id, OrderStatus.Delivered,
            "Delivery proof verified", riderUserId, ct);
        if (transition != OrderTransitionResult.Success)
            return DeliveryOperationResult<DeliveryActionResponse>.Failure(transition.ToString().ToUpperInvariant(), "The order could not be marked Delivered.");
        var previous = delivery.Status;
        var deliveredAt = DateTime.UtcNow;
        delivery.Status = DeliveryStatus.Delivered;
        delivery.DeliveredAtUtc = deliveredAt;
        delivery.DeliveryOtpHash = string.Empty;
        AddHistory(delivery, previous, DeliveryStatus.Delivered, riderUserId,
            delivery.ProofType == DeliveryProofType.Otp ? "Delivery OTP verified" : "Photo proof recorded");
        AddAudit("delivery.delivered", delivery, riderUserId, new { order.OrderNumber, proofType = delivery.ProofType.ToString(), deliveredAt });
        await db.SaveChangesAsync(ct);
        return DeliveryOperationResult<DeliveryActionResponse>.Success(new(delivery.Id, order.Id, delivery.Status, order.Status.ToString(), delivery.EtaAtUtc, deliveredAt));
    }

    public async Task<DeliveryOperationResult<DeliveryActionResponse>> FailDeliveryAsync(Guid deliveryId,
        DeliveryFailureRequest request, Guid riderUserId, CancellationToken ct)
    {
        var delivery = await db.Deliveries.SingleOrDefaultAsync(x => x.Id == deliveryId && x.RiderUserId == riderUserId, ct);
        if (delivery is null) return DeliveryOperationResult<DeliveryActionResponse>.Failure("DELIVERY_NOT_FOUND", "Assigned delivery not found.");
        if (delivery.Status != DeliveryStatus.OutForDelivery)
            return DeliveryOperationResult<DeliveryActionResponse>.Failure("INVALID_DELIVERY_STATUS", "Only an active delivery can be marked failed.");
        var order = await db.Orders.SingleOrDefaultAsync(x => x.Id == delivery.OrderId, ct);
        if (order is null || order.Status != OrderStatus.OutForDelivery)
            return DeliveryOperationResult<DeliveryActionResponse>.Failure("ORDER_NOT_OUT_FOR_DELIVERY", "The order is not currently OutForDelivery.");
        var previous = delivery.Status;
        delivery.Status = DeliveryStatus.Failed;
        delivery.FailureReason = request.Reason.Trim();
        delivery.FailedAtUtc = DateTime.UtcNow;
        AddHistory(delivery, previous, DeliveryStatus.Failed, riderUserId, delivery.FailureReason);
        AddAudit("delivery.failed", delivery, riderUserId, new { order.OrderNumber, reason = delivery.FailureReason });
        await db.SaveChangesAsync(ct);
        await NotifyCustomerAsync(order, "delivery-update", delivery.EtaAtUtc, null, delivery.FailureReason, ct);
        return DeliveryOperationResult<DeliveryActionResponse>.Success(new(delivery.Id, order.Id, delivery.Status, order.Status.ToString(), delivery.EtaAtUtc, delivery.FailedAtUtc));
    }

    public async Task<DeliveryOperationResult<DeliveryActionResponse>> RescheduleAsync(Guid deliveryId,
        DeliveryRescheduleRequest request, Guid dispatcherUserId, CancellationToken ct)
    {
        var delivery = await db.Deliveries.SingleOrDefaultAsync(x => x.Id == deliveryId, ct);
        if (delivery is null) return DeliveryOperationResult<DeliveryActionResponse>.Failure("DELIVERY_NOT_FOUND", "Delivery not found.");
        if (!await CanManageBranchAsync(delivery.BranchId, ct))
            return DeliveryOperationResult<DeliveryActionResponse>.Failure("FORBIDDEN", "Delivery management permission is required for this branch.");
        if (delivery.Status != DeliveryStatus.Failed || request.EtaAtUtc <= DateTime.UtcNow)
            return DeliveryOperationResult<DeliveryActionResponse>.Failure("RESCHEDULE_NOT_ALLOWED", "Only a failed delivery can be rescheduled to a future time.");
        var order = await db.Orders.SingleOrDefaultAsync(x => x.Id == delivery.OrderId, ct);
        if (order is null || order.Status != OrderStatus.OutForDelivery)
            return DeliveryOperationResult<DeliveryActionResponse>.Failure("ORDER_NOT_OUT_FOR_DELIVERY", "The order must remain OutForDelivery to retry a failed route.");
        var previous = delivery.Status;
        var otp = NewOtp();
        delivery.Status = DeliveryStatus.Rescheduled;
        delivery.ScheduledAtUtc = request.EtaAtUtc;
        delivery.EtaAtUtc = request.EtaAtUtc;
        delivery.DeliveryOtpHash = Hash(otp);
        delivery.RescheduleReason = request.Reason.Trim();
        delivery.RescheduledAtUtc = DateTime.UtcNow;
        AddHistory(delivery, previous, DeliveryStatus.Rescheduled, dispatcherUserId, delivery.RescheduleReason);
        AddAudit("delivery.rescheduled", delivery, dispatcherUserId, new { order.OrderNumber, delivery.EtaAtUtc, request.Reason });
        await db.SaveChangesAsync(ct);
        await NotifyCustomerAsync(order, "delivery-eta", delivery.EtaAtUtc, otp, request.Reason, ct);
        return DeliveryOperationResult<DeliveryActionResponse>.Success(new(delivery.Id, order.Id, delivery.Status, order.Status.ToString(), delivery.EtaAtUtc, delivery.RescheduledAtUtc));
    }

    public async Task<DeliveryStatusCheck?> GetStatusCheckAsync(Guid orderId, CancellationToken ct)
    {
        if (!branchScope.HasAnyPermission("delivery.view", "delivery.manage")) return null;
        var order = await db.Orders.SingleOrDefaultAsync(x => x.Id == orderId, ct);
        if (order is null || !await branchScope.CanAccessAsync(order.BranchId, ct)) return null;
        var signedOut = await HasPassedSignOutAsync(order.Id, ct);
        var delivery = await db.Deliveries.SingleOrDefaultAsync(x => x.OrderId == order.Id, ct);
        var customer = order.CustomerId.HasValue
            ? await db.Customers.Where(x => x.Id == order.CustomerId.Value).Select(x => new { x.Name }).SingleOrDefaultAsync(ct)
            : null;
        var rider = delivery is null ? null : await db.Users.Where(x => x.Id == delivery.RiderUserId).Select(x => x.FullName).SingleOrDefaultAsync(ct);
        return new(order.Id, order.OrderNumber, order.FulfilmentType, order.Status.ToString(), delivery?.Status.ToString(),
            signedOut, customer?.Name ?? order.RecipientName, order.DeliveryAddressSnapshot, delivery?.EtaAtUtc, rider);
    }

    private async Task<(Delivery? Delivery, string Otp, bool Created)> PrepareAssignmentAsync(Order order, Guid riderUserId,
        DateTime? etaOverrideUtc, Guid staffUserId, CancellationToken ct)
    {
        var (scheduledAt, etaAt) = await ScheduleForOrderAsync(order, etaOverrideUtc, ct);
        var delivery = await db.Deliveries.SingleOrDefaultAsync(x => x.OrderId == order.Id, ct);
        if (delivery?.Status is DeliveryStatus.OutForDelivery or DeliveryStatus.Delivered) return (null, string.Empty, false);
        var created = delivery is null;
        var otp = NewOtp();
        var previous = delivery?.Status;
        if (delivery is null)
        {
            delivery = new Delivery { OrderId = order.Id, BranchId = order.BranchId, ZoneId = order.DeliveryZoneId,
                RiderUserId = riderUserId, ScheduledAtUtc = scheduledAt, EtaAtUtc = etaAt, DeliveryOtpHash = Hash(otp), Status = DeliveryStatus.Assigned };
            db.Deliveries.Add(delivery);
        }
        else
        {
            delivery.RiderUserId = riderUserId;
            delivery.ZoneId = order.DeliveryZoneId;
            delivery.Status = DeliveryStatus.Assigned;
            delivery.ScheduledAtUtc = scheduledAt;
            delivery.EtaAtUtc = etaAt;
            delivery.DeliveryOtpHash = Hash(otp);
        }
        AddHistory(delivery, previous, DeliveryStatus.Assigned, staffUserId, created ? "Delivery assigned" : "Delivery reassigned");
        AddAudit("delivery.assigned", delivery, staffUserId, new { order.OrderNumber, riderUserId, etaAt, order.DeliveryZoneId });
        return (delivery, otp, created);
    }

    private async Task<(DateTime ScheduledAtUtc, DateTime EtaAtUtc)> ScheduleForOrderAsync(Order order, DateTime? etaOverrideUtc, CancellationToken ct)
    {
        var slot = await db.TimeSlots.SingleOrDefaultAsync(x => x.Id == order.TimeSlotId && x.BranchId == order.BranchId, ct);
        var tenant = await db.Tenants.AsNoTracking().SingleAsync(x => x.Id == order.TenantId, ct);
        var timezone = TimeZoneInfo.FindSystemTimeZoneById(tenant.TimeZone);
        var local = DateTime.SpecifyKind(order.RequestedDate.ToDateTime(slot?.StartsAt ?? TimeOnly.MinValue), DateTimeKind.Unspecified);
        var scheduled = TimeZoneInfo.ConvertTimeToUtc(local, timezone);
        return (scheduled, etaOverrideUtc ?? scheduled);
    }

    private async Task<(string Code, string Message)?> ValidateDispatchableOrderAsync(Order order, Guid riderUserId, CancellationToken ct)
    {
        if (!string.Equals(order.FulfilmentType, "delivery", StringComparison.OrdinalIgnoreCase) || order.DeliveryZoneId is null)
            return ("DELIVERY_ORDER_REQUIRED", "The order is not a delivery order with a delivery zone.");
        if (order.Status != OrderStatus.ReadyForCollection || !await HasPassedSignOutAsync(order.Id, ct))
            return ("SIGN_OUT_REQUIRED", "Only signed-out orders in ReadyForCollection can be assigned to a rider.");
        if (!await IsRiderForBranchAsync(riderUserId, order.BranchId, ct))
            return ("RIDER_NOT_AVAILABLE", "The rider is not an active dispatch rider assigned to this branch.");
        return null;
    }

    private async Task<bool> IsRiderForBranchAsync(Guid riderUserId, Guid branchId, CancellationToken ct)
    {
        return await db.Users.AnyAsync(user => user.Id == riderUserId && user.IsActive && user.UserType == UserType.Staff &&
            db.UserRoles.Any(userRole => userRole.UserId == user.Id && db.Roles.Any(role => role.Id == userRole.RoleId && role.Code == "dispatch-rider")) &&
            db.UserBranches.Any(assignment => assignment.UserId == user.Id && assignment.BranchId == branchId), ct);
    }

    private async Task<bool> CanManageBranchAsync(Guid branchId, CancellationToken ct) =>
        branchScope.HasPermission("delivery.manage") && await branchScope.CanAccessAsync(branchId, ct);

    private Task<bool> HasPassedSignOutAsync(Guid orderId, CancellationToken ct) =>
        db.CollectionRecords.AnyAsync(record => record.OrderId == orderId && record.Outcome == CollectionCheckOutcome.Passed && record.SignedOutAtUtc != null, ct);

    private async Task<IReadOnlyList<LogisticsOrderDto>> MapLogisticsOrdersAsync(IReadOnlyList<Order> ordersInPage, CancellationToken ct)
    {
        var orderIds = ordersInPage.Select(x => x.Id).ToArray();
        var branchIds = ordersInPage.Select(x => x.BranchId).Distinct().ToArray();
        var branches = await db.Branches.AsNoTracking().Where(x => branchIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var deliveries = await db.Deliveries.AsNoTracking().Where(x => orderIds.Contains(x.OrderId)).ToDictionaryAsync(x => x.OrderId, ct);
        var customerIds = ordersInPage.Where(x => x.CustomerId.HasValue).Select(x => x.CustomerId!.Value).Distinct().ToArray();
        var customers = await db.Customers.AsNoTracking().Where(x => customerIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        return ordersInPage.Select(order =>
        {
            customers.TryGetValue(order.CustomerId ?? Guid.Empty, out var customer);
            deliveries.TryGetValue(order.Id, out var delivery);
            return new LogisticsOrderDto(order.Id, order.OrderNumber, delivery?.Id, order.BranchId, branches[order.BranchId].Name,
                order.FulfilmentType, order.RequestedDate, order.Status.ToString(), delivery?.Status.ToString(), delivery?.RiderUserId,
                customer?.Name ?? order.RecipientName, customer?.Phone ?? order.RecipientPhone,
                order.DeliveryAddressSnapshot, delivery?.EtaAtUtc, order.BalanceDue);
        }).ToArray();
    }

    private async Task<IReadOnlyList<RiderDeliveryItem>> MapRiderDeliveriesAsync(IReadOnlyList<Delivery> deliveries, CancellationToken ct)
    {
        var orders = await db.Orders.AsNoTracking().Where(x => deliveries.Select(d => d.OrderId).Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var branchIds = deliveries.Select(x => x.BranchId).Distinct().ToArray();
        var branches = await db.Branches.AsNoTracking().Where(x => branchIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var zoneIds = deliveries.Where(x => x.ZoneId.HasValue).Select(x => x.ZoneId!.Value).Distinct().ToArray();
        var zones = await db.DeliveryZones.AsNoTracking().Where(x => zoneIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var orderIds = deliveries.Select(x => x.OrderId).ToArray();
        var names = await db.OrderItems.AsNoTracking().Where(x => orderIds.Contains(x.OrderId))
            .GroupBy(x => x.OrderId).Select(group => new { Id = group.Key, Names = group.Select(x => x.ProductNameSnapshot).ToArray() })
            .ToDictionaryAsync(x => x.Id, x => x.Names, ct);
        var customerIds = orders.Values.Where(x => x.CustomerId.HasValue).Select(x => x.CustomerId!.Value).Distinct().ToArray();
        var customers = await db.Customers.AsNoTracking().Where(x => customerIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        return deliveries.Select(delivery =>
        {
            var order = orders[delivery.OrderId];
            customers.TryGetValue(order.CustomerId ?? Guid.Empty, out var customer);
            return new RiderDeliveryItem(delivery.Id, order.Id, order.OrderNumber, delivery.BranchId, branches[delivery.BranchId].Name,
                delivery.ZoneId is Guid zoneId && zones.TryGetValue(zoneId, out var zone) ? zone.Name : null, delivery.Status,
                order.Status.ToString(), delivery.ScheduledAtUtc, delivery.EtaAtUtc, customer?.Name ?? order.RecipientName,
                customer?.Phone ?? order.RecipientPhone, order.DeliveryAddressSnapshot, order.Notes,
                names.GetValueOrDefault(order.Id) ?? []);
        }).ToArray();
    }

    private async Task NotifyEtaAsync(Order order, Delivery delivery, string otp, CancellationToken ct) =>
        await NotifyCustomerAsync(order, "delivery-eta", delivery.EtaAtUtc, otp, null, ct);

    private async Task NotifyCustomerAsync(Order order, string eventKey, DateTime etaUtc, string? otp, string? note, CancellationToken ct)
    {
        if (notifications is null || !order.CustomerId.HasValue) return;
        var customer = await db.Customers.Where(x => x.Id == order.CustomerId.Value)
            .Select(x => new { x.Email, x.Name }).SingleOrDefaultAsync(ct);
        if (customer is null || string.IsNullOrWhiteSpace(customer.Email)) return;
        await notifications.QueueAsync(eventKey, customer.Email, customer.Name, new Dictionary<string, string?>
        {
            ["name"] = customer.Name, ["orderNumber"] = order.OrderNumber,
            ["eta"] = etaUtc.ToString("O", System.Globalization.CultureInfo.InvariantCulture), ["deliveryOtp"] = otp, ["note"] = note,
            ["orderUrl"] = await NotificationLinkBuilder.OrderUrlAsync(db, order.Id,
                configuration ?? new ConfigurationBuilder().Build(), ct)
        }, ct);
    }

    private static DeliveryAssignmentResponse ToAssignmentResponse(Delivery delivery) =>
        new(delivery.Id, delivery.OrderId, delivery.RiderUserId, delivery.Status, delivery.ScheduledAtUtc, delivery.EtaAtUtc);

    private void AddHistory(Delivery delivery, DeliveryStatus? previous, DeliveryStatus next, Guid? userId, string? reason) =>
        db.DeliveryStatusHistory.Add(new DeliveryStatusHistory { DeliveryId = delivery.Id, PreviousStatus = previous,
            NewStatus = next, ChangedByUserId = userId, Reason = reason });

    private void AddAudit(string action, Delivery delivery, Guid? userId, object after) => db.AuditLogs.Add(new AuditLog
    {
        TenantId = db.CurrentTenantId, UserId = userId, Action = action, Entity = "Delivery", EntityId = delivery.Id,
        AfterJson = JsonSerializer.Serialize(after, JsonOptions), At = DateTime.UtcNow
    });

    private static string NewOtp() => RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static bool FixedTimeEquals(string expectedHash, string providedHash)
    {
        try { return CryptographicOperations.FixedTimeEquals(Convert.FromHexString(expectedHash), Convert.FromHexString(providedHash)); }
        catch (FormatException) { return false; }
    }
}
