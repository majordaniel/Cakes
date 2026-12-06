using System.Text.Json;
using CakeShop.Application.Storefront;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure.Inventory;
using CakeShop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.Storefront;

public sealed class ProductionService(AppDbContext db, BranchScope branchScope, OrderService orders, InventoryService? inventory = null)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<ProductionAssigneeDto>?> ListAssigneesAsync(Guid branchId, CancellationToken ct)
    {
        if (!branchScope.HasPermission("production.manage") || !await branchScope.CanAccessAsync(branchId, ct)) return null;
        return await (from membership in db.UserBranches.AsNoTracking()
            join user in db.Users.AsNoTracking() on membership.UserId equals user.Id
            where membership.BranchId == branchId && user.IsActive && user.UserType == UserType.Staff
            orderby user.FullName
            select new ProductionAssigneeDto(user.Id, user.FullName, user.Email)).Distinct().ToListAsync(ct);
    }

    public async Task<ProductionTicketPage?> ListTicketsAsync(ProductionTicketQuery query, Guid userId, CancellationToken ct)
    {
        var canManage = branchScope.HasPermission("production.manage");
        var canView = branchScope.HasPermission("production.view");
        var canUpdateOwn = branchScope.HasPermission("production.update-own");
        if (!canManage && !canView && !canUpdateOwn) return null;

        IQueryable<ProductionTicket> tickets = db.ProductionTickets.AsNoTracking();
        if (canManage) tickets = branchScope.ForUserBranches(tickets);
        else if (canUpdateOwn) tickets = tickets.Where(x => x.AssignedBakerUserId == userId || x.AssignedDecoratorUserId == userId);
        else tickets = branchScope.ForUserBranches(tickets);
        if (query.BranchId is Guid branchId) tickets = tickets.Where(x => x.BranchId == branchId);
        if (query.Status is ProductionStatus status) tickets = tickets.Where(x => x.Status == status);
        if (query.DueDate is DateOnly date) tickets = tickets.Where(x => x.DueDate == date);
        var total = await tickets.LongCountAsync(ct);
        var rows = await tickets.OrderBy(x => x.DueDate).ThenBy(x => x.DueTime).ThenByDescending(x => x.Priority)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToListAsync(ct);
        return new(await ToDtosAsync(rows, ct), query.Page, query.PageSize, total);
    }

    public async Task<ProductionOperationResult<ProductionTicketDto>> AssignAsync(Guid id, ProductionAssignmentRequest request,
        Guid staffUserId, CancellationToken ct)
    {
        var ticket = await db.ProductionTickets.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (ticket is null) return ProductionOperationResult<ProductionTicketDto>.Failure("TICKET_NOT_FOUND");
        if (!branchScope.HasPermission("production.manage") || !await branchScope.CanAccessAsync(ticket.BranchId, ct))
            return ProductionOperationResult<ProductionTicketDto>.Failure("FORBIDDEN");
        if (!await ValidAssignmentAsync(request.BakerUserId, ticket.BranchId, ct) ||
            !await ValidAssignmentAsync(request.DecoratorUserId, ticket.BranchId, ct))
            return ProductionOperationResult<ProductionTicketDto>.Failure("INVALID_ASSIGNMENT");
        ticket.AssignedBakerUserId = request.BakerUserId;
        ticket.AssignedDecoratorUserId = request.DecoratorUserId;
        db.AuditLogs.Add(new AuditLog { TenantId = ticket.TenantId, UserId = staffUserId, Action = "production.ticket.assigned",
            Entity = "ProductionTicket", EntityId = ticket.Id, At = DateTime.UtcNow,
            AfterJson = JsonSerializer.Serialize(new { request.BakerUserId, request.DecoratorUserId }, JsonOptions) });
        await db.SaveChangesAsync(ct);
        return ProductionOperationResult<ProductionTicketDto>.Success((await ToDtosAsync([ticket], ct))[0]);
    }

    public async Task<ProductionOperationResult<ProductionTicketDto>> ChangeStatusAsync(Guid id, ProductionStatusRequest request,
        Guid staffUserId, CancellationToken ct)
    {
        var ticket = await db.ProductionTickets.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (ticket is null) return ProductionOperationResult<ProductionTicketDto>.Failure("TICKET_NOT_FOUND");
        var canManage = branchScope.HasPermission("production.manage") && await branchScope.CanAccessAsync(ticket.BranchId, ct);
        var assigned = ticket.AssignedBakerUserId == staffUserId || ticket.AssignedDecoratorUserId == staffUserId;
        if (!canManage && (!branchScope.HasPermission("production.update-own") || !assigned))
            return ProductionOperationResult<ProductionTicketDto>.Failure("FORBIDDEN");
        if (!CanTransition(ticket.Status, request.Status))
            return ProductionOperationResult<ProductionTicketDto>.Failure("INVALID_TRANSITION");
        if (request.Status is ProductionStatus.OnHold or ProductionStatus.Remake && string.IsNullOrWhiteSpace(request.Reason))
            return ProductionOperationResult<ProductionTicketDto>.Failure("REASON_REQUIRED");

        var previous = ticket.Status;
        ticket.Status = request.Status;
        if (request.Status == ProductionStatus.Remake) ticket.Priority = ProductionPriority.High;
        var statusHistory = new ProductionStatusHistory { ProductionTicketId = ticket.Id, PreviousStatus = previous,
            NewStatus = request.Status, ChangedByUserId = staffUserId, Reason = request.Reason?.Trim() };
        db.ProductionStatusHistory.Add(statusHistory);
        db.AuditLogs.Add(new AuditLog { TenantId = ticket.TenantId, UserId = staffUserId, Action = "production.ticket.status.changed",
            Entity = "ProductionTicket", EntityId = ticket.Id, At = DateTime.UtcNow,
            AfterJson = JsonSerializer.Serialize(new { previous = previous.ToString(), current = request.Status.ToString(), request.Reason }, JsonOptions) });
        if (request.Status == ProductionStatus.Ready && inventory is not null &&
            !await inventory.PrepareProductionDeductionAsync(ticket, statusHistory.Id, staffUserId, ct))
            return ProductionOperationResult<ProductionTicketDto>.Failure("INSUFFICIENT_INGREDIENT_STOCK");
        await db.SaveChangesAsync(ct);

        var order = await db.Orders.SingleOrDefaultAsync(x => x.Id == ticket.OrderId, ct);
        if (order is not null && request.Status == ProductionStatus.Baking && order.Status == OrderStatus.Confirmed)
            await orders.TransitionFromProductionAsync(order.Id, OrderStatus.InProduction, "Production started", staffUserId, ct);
        if (request.Status == ProductionStatus.Ready && order is not null)
        {
            var hasUnready = await db.ProductionTickets.AnyAsync(x => x.OrderId == order.Id && x.Status != ProductionStatus.Ready, ct);
            if (!hasUnready)
            {
                order = await db.Orders.SingleOrDefaultAsync(x => x.Id == order.Id, ct);
                if (order?.Status == OrderStatus.Confirmed)
                    await orders.TransitionFromProductionAsync(order.Id, OrderStatus.InProduction, "Production started", staffUserId, ct);
                order = await db.Orders.SingleOrDefaultAsync(x => x.Id == ticket.OrderId, ct);
                if (order?.Status == OrderStatus.InProduction)
                    await orders.TransitionFromProductionAsync(order.Id, OrderStatus.QualityCheck, "All production tickets are ready", staffUserId, ct);
            }
        }
        return ProductionOperationResult<ProductionTicketDto>.Success((await ToDtosAsync([ticket], ct))[0]);
    }

    public async Task<ProductionOperationResult<ProductionTicketDto>> SetUrgencyAsync(Guid id, ProductionUrgencyRequest request,
        Guid staffUserId, CancellationToken ct)
    {
        var ticket = await db.ProductionTickets.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (ticket is null) return ProductionOperationResult<ProductionTicketDto>.Failure("TICKET_NOT_FOUND");
        var canManage = branchScope.HasPermission("production.manage") && await branchScope.CanAccessAsync(ticket.BranchId, ct);
        var assigned = ticket.AssignedBakerUserId == staffUserId || ticket.AssignedDecoratorUserId == staffUserId;
        if (!canManage && (!branchScope.HasPermission("production.update-own") || !assigned))
            return ProductionOperationResult<ProductionTicketDto>.Failure("FORBIDDEN");
        ticket.IsUrgent = request.IsUrgent;
        ticket.Priority = request.IsUrgent ? ProductionPriority.Urgent : ProductionPriority.Normal;
        db.AuditLogs.Add(new AuditLog { TenantId = ticket.TenantId, UserId = staffUserId, Action = "production.ticket.priority.changed",
            Entity = "ProductionTicket", EntityId = ticket.Id, At = DateTime.UtcNow,
            AfterJson = JsonSerializer.Serialize(new { ticket.IsUrgent, priority = ticket.Priority.ToString() }, JsonOptions) });
        await db.SaveChangesAsync(ct);
        return ProductionOperationResult<ProductionTicketDto>.Success((await ToDtosAsync([ticket], ct))[0]);
    }

    public async Task<IReadOnlyList<DailyBakeSheetLine>?> GetDailyBakeSheetAsync(Guid branchId, DateOnly date, CancellationToken ct)
    {
        if (!branchScope.HasAnyPermission("production.view", "production.manage") || !await branchScope.CanAccessAsync(branchId, ct)) return null;
        var tickets = await db.ProductionTickets.AsNoTracking().Where(x => x.BranchId == branchId && x.DueDate == date)
            .OrderBy(x => x.ProductNameSnapshot).ToListAsync(ct);
        var rows = tickets.Select(ticket => new
        {
            Ticket = ticket,
            Options = DeserializeOptions(ticket.OptionsJson)
        }).Select(x => new
        {
            x.Ticket,
            Size = x.Options.FirstOrDefault(o => string.Equals(o.Kind, "Size", StringComparison.OrdinalIgnoreCase))?.Value,
            Variety = x.Options.FirstOrDefault(o => string.Equals(o.Kind, "Variety", StringComparison.OrdinalIgnoreCase))?.Value
        });
        return rows.GroupBy(x => new { x.Ticket.ProductId, x.Ticket.ProductNameSnapshot, x.Size, x.Variety })
            .Select(group => new DailyBakeSheetLine(group.Key.ProductId, group.Key.ProductNameSnapshot, group.Key.Size,
                group.Key.Variety, group.Count(), group.Sum(x => x.Ticket.Quantity), group.Any(x => x.Ticket.IsUrgent)))
            .OrderBy(x => x.ProductName).ThenBy(x => x.Size).ThenBy(x => x.Variety).ToArray();
    }

    public async Task<ProductionCapacitySummary?> GetCapacityAsync(Guid branchId, DateOnly date, CancellationToken ct)
    {
        if (!branchScope.HasAnyPermission("production.view", "production.manage") || !await branchScope.CanAccessAsync(branchId, ct)) return null;
        var capacity = await db.BranchCapacities.Where(x => x.BranchId == branchId &&
                (x.CapacityDate == date || x.DefaultDayOfWeek == date.DayOfWeek))
            .OrderByDescending(x => x.CapacityDate.HasValue).Select(x => x.CapacityUnits).FirstOrDefaultAsync(ct);
        var now = DateTime.UtcNow;
        var booked = await db.CapacityReservations.Where(x => x.BranchId == branchId && x.RequestedDate == date &&
                (x.Status == CapacityReservationStatus.Confirmed || x.Status == CapacityReservationStatus.Active && x.ExpiresAtUtc > now))
            .SumAsync(x => (int?)x.ProductionUnits, ct) ?? 0;
        return new(branchId, date, capacity, booked, Math.Max(0, capacity - booked));
    }

    public static bool CanTransition(ProductionStatus current, ProductionStatus next) => current switch
    {
        ProductionStatus.Queued => next is ProductionStatus.Baking or ProductionStatus.OnHold,
        ProductionStatus.Baking => next is ProductionStatus.Cooling or ProductionStatus.OnHold or ProductionStatus.Remake,
        ProductionStatus.Cooling => next is ProductionStatus.Decorating or ProductionStatus.OnHold or ProductionStatus.Remake,
        ProductionStatus.Decorating => next is ProductionStatus.Ready or ProductionStatus.OnHold or ProductionStatus.Remake,
        ProductionStatus.Ready => next is ProductionStatus.OnHold or ProductionStatus.Remake,
        ProductionStatus.OnHold => next is ProductionStatus.Queued or ProductionStatus.Baking or ProductionStatus.Cooling or ProductionStatus.Decorating or ProductionStatus.Remake,
        ProductionStatus.Remake => next is ProductionStatus.Queued or ProductionStatus.OnHold,
        _ => false
    };

    private async Task<bool> ValidAssignmentAsync(Guid? userId, Guid branchId, CancellationToken ct)
    {
        if (userId is null) return true;
        return await db.Users.AnyAsync(x => x.Id == userId && x.IsActive && x.UserType == UserType.Staff, ct) &&
               await db.UserBranches.AnyAsync(x => x.UserId == userId && x.BranchId == branchId, ct);
    }

    private async Task<IReadOnlyList<ProductionTicketDto>> ToDtosAsync(IReadOnlyList<ProductionTicket> tickets, CancellationToken ct)
    {
        var ids = tickets.Select(x => x.Id).ToArray();
        var orderIds = tickets.Select(x => x.OrderId).Distinct().ToArray();
        var ordersById = await db.Orders.Where(x => orderIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var history = await db.ProductionStatusHistory.AsNoTracking().Where(x => ids.Contains(x.ProductionTicketId))
            .OrderBy(x => x.ChangedAtUtc).ToListAsync(ct);
        return tickets.Select(ticket => new ProductionTicketDto(ticket.Id, ticket.OrderId, ordersById[ticket.OrderId].OrderNumber,
            ticket.OrderItemId, ticket.ProductId, ticket.ProductNameSnapshot, ticket.Quantity, ticket.BranchId,
            ticket.AssignedBakerUserId, ticket.AssignedDecoratorUserId, ticket.DueDate, ticket.DueTime, ticket.Status,
            ticket.Priority, ticket.IsUrgent, DeserializeOptions(ticket.OptionsJson), ticket.MessageOnCake, ticket.DesignNotes,
            ticket.Allergens, DeserializeStrings(ticket.ReferenceImagesJson), history.Where(x => x.ProductionTicketId == ticket.Id)
                .Select(x => new ProductionStatusHistoryDto(x.Id, x.PreviousStatus, x.NewStatus, x.ChangedByUserId, x.ChangedAtUtc, x.Reason)).ToArray())).ToArray();
    }

    private static IReadOnlyList<ProductionOptionDto> DeserializeOptions(string json)
    {
        try { return JsonSerializer.Deserialize<ProductionOptionDto[]>(json, JsonOptions) ?? []; }
        catch (JsonException) { return []; }
    }

    private static IReadOnlyList<string> DeserializeStrings(string json)
    {
        try { return JsonSerializer.Deserialize<string[]>(json, JsonOptions) ?? []; }
        catch (JsonException) { return []; }
    }
}

public sealed record ProductionOperationResult<T>(bool IsSuccess, T? Value, string? ErrorCode)
{
    public static ProductionOperationResult<T> Success(T value) => new(true, value, null);
    public static ProductionOperationResult<T> Failure(string code) => new(false, default, code);
}
