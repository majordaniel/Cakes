using CakeShop.Application.Abstractions;
using CakeShop.Application.Inventory;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Collections.Concurrent;
using System.Text.Json;

namespace CakeShop.Infrastructure.Inventory;

public sealed class InventoryService(AppDbContext db, BranchScope branches, ICurrentUser currentUser, INotificationQueue? notifications = null)
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> StockLocks = new(StringComparer.Ordinal);
    private Guid? UserId => Guid.TryParse(currentUser.UserId, out var id) ? id : null;
    private bool CanView => branches.HasAnyPermission("inventory.view", "inventory.manage");
    private bool CanManage => branches.HasPermission("inventory.manage");

    public async Task<bool> PrepareProductionDeductionAsync(ProductionTicket ticket, Guid historyId, Guid staffUserId, CancellationToken ct)
    {
        var enabled = await db.TenantSettings.AsNoTracking().AnyAsync(x => x.Key == "Inventory.DeductOnProductionReady" && x.Value.ToLower() == "true", ct);
        if (!enabled) return true;
        var alreadyPosted = await db.StockMovements.AnyAsync(x => x.Reference == $"production-ready:{historyId}", ct);
        if (alreadyPosted) return true;
        var item = await db.OrderItems.AsNoTracking().Where(x => x.Id == ticket.OrderItemId)
            .Select(x => new { x.ProductId, x.Quantity }).SingleOrDefaultAsync(ct);
        if (item is null) return false;
        var productUnits = await db.Products.AsNoTracking().Where(x => x.Id == item.ProductId).Select(x => (decimal)x.ProductionUnits).SingleOrDefaultAsync(ct);
        var selectedOptions = await db.OrderItemOptions.AsNoTracking().Where(x => x.OrderItemId == ticket.OrderItemId && x.OptionValueId != null)
            .Select(x => new { OptionValueId = x.OptionValueId!.Value, x.ProductionUnitsDeltaSnapshot }).ToListAsync(ct);
        var selectedOptionIds = selectedOptions.Select(x => x.OptionValueId).ToArray();
        var recipeRows = await (from recipe in db.Recipes.AsNoTracking()
            join line in db.RecipeLines.AsNoTracking() on recipe.Id equals line.RecipeId
            where recipe.IsActive && (recipe.ProductId == item.ProductId || recipe.OptionValueId != null && selectedOptionIds.Contains(recipe.OptionValueId.Value))
            select new { line.IngredientId, line.QuantityPerProductionUnit, recipe.ProductionUnits }).ToListAsync(ct);
        var unitsToProduce = item.Quantity * (productUnits + selectedOptions.Sum(x => x.ProductionUnitsDeltaSnapshot));
        var requirements = recipeRows.GroupBy(x => x.IngredientId).Select(g => new
        { IngredientId = g.Key, Quantity = g.Sum(x => x.QuantityPerProductionUnit * unitsToProduce / x.ProductionUnits) }).ToList();
        foreach (var requirement in requirements)
        {
            var stock = await db.IngredientStocks.SingleOrDefaultAsync(x => x.BranchId == ticket.BranchId && x.IngredientId == requirement.IngredientId, ct);
            if (stock is null || stock.Quantity < requirement.Quantity) return false;
            stock.Quantity -= requirement.Quantity;
            var movement = new StockMovement { BranchId = ticket.BranchId, IngredientId = requirement.IngredientId, Type = "Production", Quantity = -requirement.Quantity, Reference = $"production-ready:{historyId}", SourceId = ticket.Id, CreatedByUserId = staffUserId };
            db.StockMovements.Add(movement);
            Audit("inventory.stock.production", "StockMovement", movement.Id, new { ticket.BranchId, requirement.IngredientId, quantity = -requirement.Quantity, ticket.Id });
        }
        return true;
    }

    public async Task<IReadOnlyList<SupplierResponse>?> SuppliersAsync(CancellationToken ct) => CanView
        ? await db.Suppliers.AsNoTracking().OrderBy(x => x.Name).Select(x => new SupplierResponse(x.Id, x.Name, x.ContactName, x.Email, x.Phone, x.Address, x.IsActive)).ToListAsync(ct) : null;
    public async Task<SupplierResponse?> SaveSupplierAsync(Guid? id, SupplierRequest request, CancellationToken ct)
    {
        if (!CanManage || string.IsNullOrWhiteSpace(request.Name)) return null;
        Supplier? item = id.HasValue ? await db.Suppliers.SingleOrDefaultAsync(x => x.Id == id, ct) : null;
        if (id.HasValue && item is null) return null;
        var isNew = item is null; item ??= new Supplier(); item.Name = request.Name.Trim(); item.ContactName = request.ContactName?.Trim(); item.Email = request.Email?.Trim(); item.Phone = request.Phone?.Trim(); item.Address = request.Address?.Trim();
        if (isNew) db.Suppliers.Add(item);
        Audit(isNew ? "inventory.supplier.created" : "inventory.supplier.updated", "Supplier", item.Id, new { item.Name, item.IsActive });
        await db.SaveChangesAsync(ct); return new(item.Id, item.Name, item.ContactName, item.Email, item.Phone, item.Address, item.IsActive);
    }

    public async Task<bool> SetSupplierActiveAsync(Guid id, bool isActive, CancellationToken ct)
    {
        var item = CanManage ? await db.Suppliers.SingleOrDefaultAsync(x => x.Id == id, ct) : null;
        if (item is null) return false; item.IsActive = isActive; Audit("inventory.supplier.active-changed", "Supplier", item.Id, new { isActive }); await db.SaveChangesAsync(ct); return true;
    }

    public async Task<IReadOnlyList<IngredientResponse>?> IngredientsAsync(CancellationToken ct) => CanView
        ? await db.Ingredients.AsNoTracking().OrderBy(x => x.Name).Select(x => new IngredientResponse(x.Id, x.Name, x.Unit, x.ReorderLevel, x.CostPerUnit, x.Currency, x.IsActive)).ToListAsync(ct) : null;

    public async Task<IngredientResponse?> SaveIngredientAsync(Guid? id, IngredientRequest request, CancellationToken ct)
    {
        if (!CanManage || string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Unit) || request.ReorderLevel < 0 || request.CostPerUnit < 0) return null;
        var item = id.HasValue ? await db.Ingredients.SingleOrDefaultAsync(x => x.Id == id.Value, ct) : null;
        if (id.HasValue && item is null) return null;
        var isNew = item is null; item ??= new Ingredient(); item.Name = request.Name.Trim(); item.Unit = request.Unit.Trim(); item.ReorderLevel = request.ReorderLevel; item.CostPerUnit = request.CostPerUnit; item.Currency = request.Currency.ToUpperInvariant();
        if (isNew) db.Ingredients.Add(item);
        Audit(isNew ? "inventory.ingredient.created" : "inventory.ingredient.updated", "Ingredient", item.Id, new { item.Name, item.Unit, item.ReorderLevel, item.CostPerUnit, item.Currency, item.IsActive });
        await db.SaveChangesAsync(ct); return new(item.Id, item.Name, item.Unit, item.ReorderLevel, item.CostPerUnit, item.Currency, item.IsActive);
    }

    public async Task<bool> SetIngredientActiveAsync(Guid id, bool isActive, CancellationToken ct)
    {
        var item = CanManage ? await db.Ingredients.SingleOrDefaultAsync(x => x.Id == id, ct) : null;
        if (item is null) return false; item.IsActive = isActive; Audit("inventory.ingredient.active-changed", "Ingredient", item.Id, new { isActive }); await db.SaveChangesAsync(ct); return true;
    }

    public async Task<IReadOnlyList<StockResponse>?> StockAsync(Guid? branchId, CancellationToken ct)
    {
        if (!CanView) return null;
        if (branchId.HasValue && !await branches.CanAccessAsync(branchId.Value, ct)) return null;
        var allowedBranches = branches.Apply(db.Branches.AsNoTracking());
        var query = from branch in allowedBranches
            from ingredient in db.Ingredients.AsNoTracking().Where(x => x.IsActive)
            join stock in db.IngredientStocks.AsNoTracking() on new { BranchId = branch.Id, IngredientId = ingredient.Id } equals new { stock.BranchId, stock.IngredientId } into stockRows
            from stock in stockRows.DefaultIfEmpty()
            where !branchId.HasValue || branch.Id == branchId.Value
            select new StockResponse(branch.Id, ingredient.Id, ingredient.Name, ingredient.Unit, stock == null ? 0m : stock.Quantity,
                ingredient.ReorderLevel, (stock == null ? 0m : stock.Quantity) * ingredient.CostPerUnit);
        return await query.OrderBy(x => x.IngredientName).ToListAsync(ct);
    }

    public async Task<StockResponse?> AdjustStockAsync(StockAdjustmentRequest request, CancellationToken ct)
    {
        if (!CanManage || request.QuantityDelta == 0 || string.IsNullOrWhiteSpace(request.Reason) || !await branches.CanAccessAsync(request.BranchId, ct)) return null;
        var ingredient = await db.Ingredients.SingleOrDefaultAsync(x => x.Id == request.IngredientId, ct); if (ingredient is null) return null;
        await ChangeStockAsync(request.BranchId, request.IngredientId, request.QuantityDelta, "Adjustment", "manual-adjustment", ct, request.Reason.Trim());
        var updated = await db.IngredientStocks.AsNoTracking().SingleAsync(x => x.BranchId == request.BranchId && x.IngredientId == request.IngredientId, ct);
        return new(updated.BranchId, ingredient.Id, ingredient.Name, ingredient.Unit, updated.Quantity, ingredient.ReorderLevel, updated.Quantity * ingredient.CostPerUnit);
    }

    public async Task<IReadOnlyList<PurchaseOrderResponse>?> ListPurchaseOrdersAsync(Guid? branchId, CancellationToken ct)
    {
        if (!CanView) return null;
        var query = branches.ForUserBranches(db.PurchaseOrders.AsNoTracking());
        if (branchId.HasValue) query = query.Where(x => x.BranchId == branchId.Value);
        var rows = await query.OrderByDescending(x => x.OrderedDate).Take(200).ToListAsync(ct);
        return rows.Count == 0 ? [] : await Task.WhenAll(rows.Select(x => ToPurchaseOrderResponseAsync(x, ct)));
    }

    public async Task<PurchaseOrderResponse?> CreatePurchaseOrderAsync(PurchaseOrderRequest request, CancellationToken ct)
    {
        if (!CanManage || request.Lines.Count == 0 || !await branches.CanAccessAsync(request.BranchId, ct) || !await db.Suppliers.AnyAsync(x => x.Id == request.SupplierId, ct)) return null;
        var ingredientIds = request.Lines.Select(x => x.IngredientId).Distinct().ToArray();
        if (request.Lines.Any(x => x.Quantity <= 0 || x.UnitCost < 0) || await db.Ingredients.CountAsync(i => ingredientIds.Contains(i.Id), ct) != ingredientIds.Length) return null;
        var po = new PurchaseOrder { BranchId = request.BranchId, SupplierId = request.SupplierId, Number = $"PO-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}"[..27], OrderedDate = DateOnly.FromDateTime(DateTime.UtcNow), ExpectedDate = request.ExpectedDate, Note = request.Note?.Trim() };
        db.PurchaseOrders.Add(po);
        Audit("inventory.purchase-order.created", "PurchaseOrder", po.Id, new { po.BranchId, po.SupplierId, po.Number, lineCount = request.Lines.Count });
        foreach (var line in request.Lines) db.PurchaseOrderLines.Add(new PurchaseOrderLine { PurchaseOrderId = po.Id, IngredientId = line.IngredientId, QuantityOrdered = line.Quantity, UnitCost = line.UnitCost });
        await db.SaveChangesAsync(ct); return await ToPurchaseOrderResponseAsync(po, ct);
    }

    public async Task<PurchaseOrderResponse?> ReceivePurchaseOrderAsync(Guid id, ReceivePurchaseOrderRequest request, CancellationToken ct)
    {
        var po = await db.PurchaseOrders.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (po is null || !CanManage || !await branches.CanAccessAsync(po.BranchId, ct) || po.Status == "Received" || request.Lines.Count == 0 || request.Lines.Select(x => x.LineId).Distinct().Count() != request.Lines.Count) return null;
        var pendingLines = await db.PurchaseOrderLines.Where(x => x.PurchaseOrderId == id).ToListAsync(ct);
        if (request.Lines.Any(x => x.Quantity <= 0 || pendingLines.All(line => line.Id != x.LineId) || pendingLines.Single(line => line.Id == x.LineId).QuantityReceived + x.Quantity > pendingLines.Single(line => line.Id == x.LineId).QuantityOrdered)) return null;
        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        foreach (var received in request.Lines)
        {
            var line = pendingLines.Single(x => x.Id == received.LineId);
            var ingredient = await db.Ingredients.SingleAsync(x => x.Id == line.IngredientId, ct);
            var beforeQuantity = await db.IngredientStocks.Where(x => x.BranchId == po.BranchId && x.IngredientId == line.IngredientId).Select(x => (decimal?)x.Quantity).SingleOrDefaultAsync(ct) ?? 0m;
            line.QuantityReceived += received.Quantity;
            ingredient.CostPerUnit = decimal.Round(((beforeQuantity * ingredient.CostPerUnit) + (received.Quantity * line.UnitCost)) / (beforeQuantity + received.Quantity), 2, MidpointRounding.AwayFromZero);
            Audit("inventory.ingredient.cost-updated", "Ingredient", ingredient.Id, new { ingredient.CostPerUnit, line.UnitCost, received.Quantity });
            await ChangeStockAsync(po.BranchId, line.IngredientId, received.Quantity, "Purchase", $"purchase-order:{po.Id}", ct);
        }
        var lines = await db.PurchaseOrderLines.Where(x => x.PurchaseOrderId == id).ToListAsync(ct);
        po.Status = lines.All(x => x.QuantityReceived == x.QuantityOrdered) ? "Received" : "PartiallyReceived";
        if (po.Status == "Received") po.ReceivedDate = request.ReceivedDate;
        Audit("inventory.purchase-order.received", "PurchaseOrder", po.Id, new { po.Status, receivedLines = request.Lines.Count });
        await db.SaveChangesAsync(ct); if (tx is not null) await tx.CommitAsync(ct); return await ToPurchaseOrderResponseAsync(po, ct);
    }

    public async Task<IReadOnlyList<StockTransferResponse>?> ListTransfersAsync(Guid? branchId, CancellationToken ct)
    {
        if (!CanView) return null;
        var rows = await db.StockTransfers.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).Take(200).ToListAsync(ct);
        var visible = new List<StockTransferResponse>();
        foreach (var row in rows)
        {
            if (branchId.HasValue && row.FromBranchId != branchId.Value && row.ToBranchId != branchId.Value) continue;
            if (await branches.CanAccessAsync(row.FromBranchId, ct) || await branches.CanAccessAsync(row.ToBranchId, ct)) visible.Add(await ToTransferResponseAsync(row, ct));
        }
        return visible;
    }

    public async Task<StockTransferResponse?> CreateTransferAsync(StockTransferRequest request, CancellationToken ct)
    {
        if (!CanManage || request.FromBranchId == request.ToBranchId || request.Lines.Count == 0 ||
            !await branches.CanAccessAsync(request.FromBranchId, ct) || !await branches.CanAccessAsync(request.ToBranchId, ct) || request.Lines.Any(x => x.Quantity <= 0) || request.Lines.Select(x => x.IngredientId).Distinct().Count() != request.Lines.Count) return null;
        var transferIngredientIds = request.Lines.Select(x => x.IngredientId).ToArray();
        if (await db.Ingredients.CountAsync(x => transferIngredientIds.Contains(x.Id), ct) != transferIngredientIds.Length) return null;
        var transfer = new StockTransfer { FromBranchId = request.FromBranchId, ToBranchId = request.ToBranchId, DiscrepancyNote = request.Note?.Trim() };
        db.StockTransfers.Add(transfer);
        Audit("inventory.transfer.created", "StockTransfer", transfer.Id, new { transfer.FromBranchId, transfer.ToBranchId, lineCount = request.Lines.Count });
        foreach (var line in request.Lines) db.StockTransferLines.Add(new StockTransferLine { StockTransferId = transfer.Id, IngredientId = line.IngredientId, QuantitySent = line.Quantity });
        await db.SaveChangesAsync(ct); return await ToTransferResponseAsync(transfer, ct);
    }

    public async Task<StockTransferResponse?> SendTransferAsync(Guid id, CancellationToken ct)
    {
        var transfer = await db.StockTransfers.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (transfer is null || !CanManage || transfer.Status != "Draft" || !await branches.CanAccessAsync(transfer.FromBranchId, ct)) return null;
        var lines = await db.StockTransferLines.Where(x => x.StockTransferId == id).ToListAsync(ct);
        if (await db.IngredientStocks.Where(x => x.BranchId == transfer.FromBranchId && lines.Select(l => l.IngredientId).Contains(x.IngredientId)).CountAsync(ct) != lines.Select(l => l.IngredientId).Distinct().Count()) return null;
        foreach (var line in lines)
            if ((await db.IngredientStocks.Where(x => x.BranchId == transfer.FromBranchId && x.IngredientId == line.IngredientId).Select(x => (decimal?)x.Quantity).SingleOrDefaultAsync(ct) ?? 0m) < line.QuantitySent) return null;
        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        foreach (var line in lines) await ChangeStockAsync(transfer.FromBranchId, line.IngredientId, -line.QuantitySent, "Transfer", $"transfer:{id}:out", ct);
        transfer.Status = "InTransit"; transfer.SentAtUtc = DateTime.UtcNow; transfer.SentByUserId = UserId;
        Audit("inventory.transfer.sent", "StockTransfer", transfer.Id, new { transfer.FromBranchId, transfer.ToBranchId, lineCount = lines.Count });
        await db.SaveChangesAsync(ct); if (tx is not null) await tx.CommitAsync(ct); return await ToTransferResponseAsync(transfer, ct);
    }

    public async Task<StockTransferResponse?> ReceiveTransferAsync(Guid id, ReceiveStockTransferRequest request, CancellationToken ct)
    {
        var transfer = await db.StockTransfers.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (transfer is null || !CanManage || transfer.Status != "InTransit" || !await branches.CanAccessAsync(transfer.ToBranchId, ct)) return null;
        var lines = await db.StockTransferLines.Where(x => x.StockTransferId == id).ToListAsync(ct);
        if (request.Lines.Count != lines.Count || request.Lines.Select(x => x.LineId).Distinct().Count() != request.Lines.Count || request.Lines.Any(x => x.QuantityReceived < 0 || lines.All(l => l.Id != x.LineId))) return null;
        var hasDifference = lines.Any(line => request.Lines.Single(x => x.LineId == line.Id).QuantityReceived != line.QuantitySent);
        if (hasDifference && string.IsNullOrWhiteSpace(request.DiscrepancyNote)) return null;
        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        foreach (var line in lines)
        {
            var received = request.Lines.Single(x => x.LineId == line.Id).QuantityReceived;
            line.QuantityReceived = received;
            if (received > 0) await ChangeStockAsync(transfer.ToBranchId, line.IngredientId, received, "Transfer", $"transfer:{id}:in", ct);
        }
        transfer.DiscrepancyNote = hasDifference ? request.DiscrepancyNote?.Trim() : null;
        transfer.Status = hasDifference ? "Discrepancy" : "Received"; transfer.ReceivedAtUtc = DateTime.UtcNow; transfer.ReceivedByUserId = UserId;
        Audit("inventory.transfer.received", "StockTransfer", transfer.Id, new { transfer.Status, transfer.DiscrepancyNote });
        await db.SaveChangesAsync(ct); if (tx is not null) await tx.CommitAsync(ct); return await ToTransferResponseAsync(transfer, ct);
    }

    public async Task<WastageResponse?> RecordWastageAsync(WastageRequest request, CancellationToken ct)
    {
        if (!CanManage || request.Quantity <= 0 || string.IsNullOrWhiteSpace(request.Reason) || !await branches.CanAccessAsync(request.BranchId, ct)) return null;
        if (!await db.Ingredients.AnyAsync(x => x.Id == request.IngredientId, ct)) return null;
        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        var record = new WastageRecord { BranchId = request.BranchId, IngredientId = request.IngredientId, Quantity = request.Quantity, Reason = request.Reason.Trim(), WastedOn = request.WastedOn, RecordedByUserId = UserId };
        await ChangeStockAsync(request.BranchId, request.IngredientId, -request.Quantity, "Wastage", $"wastage:{record.Id}", ct);
        db.WastageRecords.Add(record); await db.SaveChangesAsync(ct); if (tx is not null) await tx.CommitAsync(ct); return new(record.Id, record.BranchId, record.IngredientId, record.Quantity, record.Reason, record.WastedOn);
    }

    public async Task<StockCountResponse?> CreateStockCountAsync(StockCountRequest request, CancellationToken ct)
    {
        if (!CanManage || request.Lines.Count == 0 || !await branches.CanAccessAsync(request.BranchId, ct) || request.Lines.Any(x => x.CountedQuantity < 0) || request.Lines.Select(x => x.IngredientId).Distinct().Count() != request.Lines.Count) return null;
        var countIngredientIds = request.Lines.Select(x => x.IngredientId).ToArray();
        if (await db.Ingredients.CountAsync(x => countIngredientIds.Contains(x.Id), ct) != countIngredientIds.Length) return null;
        var count = new StockCount { BranchId = request.BranchId, CountDate = request.CountDate, Note = request.Note?.Trim(), CountedByUserId = UserId };
        db.StockCounts.Add(count);
        Audit("inventory.stock-count.created", "StockCount", count.Id, new { count.BranchId, count.CountDate, lineCount = request.Lines.Count });
        foreach (var line in request.Lines)
        {
            var expected = await db.IngredientStocks.Where(x => x.BranchId == request.BranchId && x.IngredientId == line.IngredientId).Select(x => (decimal?)x.Quantity).SingleOrDefaultAsync(ct) ?? 0m;
            db.StockCountLines.Add(new StockCountLine { StockCountId = count.Id, IngredientId = line.IngredientId, ExpectedQuantity = expected, CountedQuantity = line.CountedQuantity });
        }
        await db.SaveChangesAsync(ct); return await ToStockCountResponseAsync(count, ct);
    }

    public async Task<StockCountResponse?> ApproveStockCountAsync(Guid id, CancellationToken ct)
    {
        var count = await db.StockCounts.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (count is null || !CanManage || count.Status != "PendingApproval" || !await branches.CanAccessAsync(count.BranchId, ct)) return null;
        var lines = await db.StockCountLines.Where(x => x.StockCountId == id).ToListAsync(ct);
        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        foreach (var line in lines)
        {
            var delta = line.CountedQuantity - line.ExpectedQuantity;
            if (delta != 0) await ChangeStockAsync(count.BranchId, line.IngredientId, delta, "Adjustment", $"stock-count:{id}", ct);
        }
        count.Status = "Approved"; count.ApprovedByUserId = UserId; count.ApprovedAtUtc = DateTime.UtcNow;
        Audit("inventory.stock-count.approved", "StockCount", count.Id, new { count.BranchId, lineCount = lines.Count });
        await db.SaveChangesAsync(ct); if (tx is not null) await tx.CommitAsync(ct); return await ToStockCountResponseAsync(count, ct);
    }

    public async Task<IReadOnlyList<StockResponse>?> LowStockAsync(Guid? branchId, CancellationToken ct)
    {
        var stocks = await StockAsync(branchId, ct); return stocks?.Where(x => x.Quantity <= x.ReorderLevel).ToArray();
    }

    public async Task<IReadOnlyList<RecipeResponse>?> RecipesAsync(CancellationToken ct)
    {
        if (!CanView) return null;
        var rows = await db.Recipes.AsNoTracking().OrderBy(x => x.Name).Take(500).ToListAsync(ct);
        return await Task.WhenAll(rows.Select(x => ToRecipeResponseAsync(x, ct)));
    }
    public async Task<RecipeResponse?> SaveRecipeAsync(Guid? id, RecipeRequest request, CancellationToken ct)
    {
        if (!CanManage || string.IsNullOrWhiteSpace(request.Name) || request.ProductionUnits <= 0 || (request.ProductId is null && request.OptionValueId is null) || request.Lines.Count == 0 || request.Lines.Any(x => x.QuantityPerProductionUnit <= 0)) return null;
        if (request.ProductId is Guid productId && !await db.Products.AnyAsync(x => x.Id == productId, ct)) return null;
        if (request.OptionValueId is Guid optionValueId && !await db.OptionValues.AnyAsync(x => x.Id == optionValueId, ct)) return null;
        var recipeIngredientIds = request.Lines.Select(x => x.IngredientId).Distinct().ToArray();
        if (await db.Ingredients.CountAsync(x => recipeIngredientIds.Contains(x.Id), ct) != recipeIngredientIds.Length) return null;
        var recipe = id.HasValue ? await db.Recipes.SingleOrDefaultAsync(x => x.Id == id.Value, ct) : null;
        if (id.HasValue && recipe is null) return null;
        var isNew = recipe is null; recipe ??= new Recipe(); recipe.ProductId = request.ProductId; recipe.OptionValueId = request.OptionValueId; recipe.Name = request.Name.Trim(); recipe.ProductionUnits = request.ProductionUnits;
        if (isNew) db.Recipes.Add(recipe); else db.RecipeLines.RemoveRange(db.RecipeLines.Where(x => x.RecipeId == recipe.Id));
        Audit(isNew ? "inventory.recipe.created" : "inventory.recipe.updated", "Recipe", recipe.Id, new { recipe.ProductId, recipe.OptionValueId, recipe.Name, recipe.ProductionUnits, lineCount = request.Lines.Count });
        foreach (var line in request.Lines) db.RecipeLines.Add(new RecipeLine { RecipeId = recipe.Id, IngredientId = line.IngredientId, QuantityPerProductionUnit = line.QuantityPerProductionUnit });
        await db.SaveChangesAsync(ct); return await ToRecipeResponseAsync(recipe, ct);
    }

    public async Task<IReadOnlyList<RecipeCostResponse>?> ProductCostsAsync(CancellationToken ct)
    {
        if (!CanView) return null;
        var products = await db.Products.AsNoTracking().Select(x => new { x.Id, x.BasePrice }).ToListAsync(ct);
        var costs = await (from recipe in db.Recipes.AsNoTracking() join line in db.RecipeLines.AsNoTracking() on recipe.Id equals line.RecipeId
            join ingredient in db.Ingredients.AsNoTracking() on line.IngredientId equals ingredient.Id
            join product in db.Products.AsNoTracking() on recipe.ProductId equals product.Id where recipe.IsActive && recipe.ProductId != null
            group new { line, ingredient, recipe, product } by recipe.ProductId!.Value into g
            select new { ProductId = g.Key, Cost = g.Sum(x => x.line.QuantityPerProductionUnit * x.ingredient.CostPerUnit * x.product.ProductionUnits / x.recipe.ProductionUnits) }).ToListAsync(ct);
        return products.Join(costs, x => x.Id, x => x.ProductId, (p, c) => new RecipeCostResponse(p.Id, c.Cost, p.BasePrice, p.BasePrice - c.Cost, p.BasePrice == 0 ? 0 : decimal.Round((p.BasePrice - c.Cost) / p.BasePrice * 100m, 2))).ToArray();
    }

    public async Task<IReadOnlyList<StockMovementResponse>?> MovementsAsync(Guid? branchId, Guid? ingredientId, CancellationToken ct)
    {
        if (!CanView) return null;
        var query = branches.ForUserBranches(db.StockMovements.AsNoTracking());
        if (branchId.HasValue) query = query.Where(x => x.BranchId == branchId.Value);
        if (ingredientId.HasValue) query = query.Where(x => x.IngredientId == ingredientId.Value);
        return await query.OrderByDescending(x => x.MovedAtUtc).Take(500).Select(x => new StockMovementResponse(x.Id, x.BranchId, x.IngredientId, x.Type, x.Quantity, x.Reference, x.Note, x.MovedAtUtc)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<WastageResponse>?> WastageAsync(Guid? branchId, CancellationToken ct)
    {
        if (!CanView) return null;
        var query = branches.ForUserBranches(db.WastageRecords.AsNoTracking());
        if (branchId.HasValue) query = query.Where(x => x.BranchId == branchId.Value);
        return await query.OrderByDescending(x => x.WastedOn).Take(200).Select(x => new WastageResponse(x.Id, x.BranchId, x.IngredientId, x.Quantity, x.Reason, x.WastedOn)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<StockCountResponse>?> StockCountsAsync(Guid? branchId, CancellationToken ct)
    {
        if (!CanView) return null;
        var query = branches.ForUserBranches(db.StockCounts.AsNoTracking());
        if (branchId.HasValue) query = query.Where(x => x.BranchId == branchId.Value);
        var rows = await query.OrderByDescending(x => x.CountDate).Take(200).ToListAsync(ct);
        return await Task.WhenAll(rows.Select(x => ToStockCountResponseAsync(x, ct)));
    }

    private async Task<PurchaseOrderResponse> ToPurchaseOrderResponseAsync(PurchaseOrder po, CancellationToken ct)
    {
        var lines = await db.PurchaseOrderLines.AsNoTracking().Where(x => x.PurchaseOrderId == po.Id)
            .Select(x => new PurchaseOrderLineResponse(x.Id, x.IngredientId, x.QuantityOrdered, x.QuantityReceived, x.UnitCost)).ToListAsync(ct);
        return new(po.Id, po.BranchId, po.SupplierId, po.Number, po.Status, po.OrderedDate, po.ExpectedDate, po.ReceivedDate, po.Note, lines);
    }

    private async Task<StockTransferResponse> ToTransferResponseAsync(StockTransfer transfer, CancellationToken ct)
    {
        var lines = await db.StockTransferLines.AsNoTracking().Where(x => x.StockTransferId == transfer.Id)
            .Select(x => new StockTransferLineResponse(x.Id, x.IngredientId, x.QuantitySent, x.QuantityReceived)).ToListAsync(ct);
        return new(transfer.Id, transfer.FromBranchId, transfer.ToBranchId, transfer.Status, transfer.CreatedAtUtc, transfer.SentAtUtc, transfer.ReceivedAtUtc, transfer.DiscrepancyNote, lines);
    }

    private async Task<StockCountResponse> ToStockCountResponseAsync(StockCount count, CancellationToken ct)
    {
        var lines = await db.StockCountLines.AsNoTracking().Where(x => x.StockCountId == count.Id)
            .Select(x => new StockCountLineResponse(x.Id, x.IngredientId, x.ExpectedQuantity, x.CountedQuantity, x.CountedQuantity - x.ExpectedQuantity)).ToListAsync(ct);
        return new(count.Id, count.BranchId, count.CountDate, count.Status, count.Note, count.CountedByUserId, count.ApprovedByUserId, lines);
    }

    private async Task<RecipeResponse> ToRecipeResponseAsync(Recipe recipe, CancellationToken ct)
    {
        var lines = await db.RecipeLines.AsNoTracking().Where(x => x.RecipeId == recipe.Id)
            .Select(x => new RecipeLineResponse(x.Id, x.IngredientId, x.QuantityPerProductionUnit)).ToListAsync(ct);
        return new(recipe.Id, recipe.ProductId, recipe.OptionValueId, recipe.Name, recipe.ProductionUnits, recipe.IsActive, lines);
    }

    private void Audit(string action, string entity, Guid entityId, object after) => db.AuditLogs.Add(new AuditLog
    {
        TenantId = db.CurrentTenantId ?? Guid.Empty, UserId = UserId, Action = action, Entity = entity, EntityId = entityId,
        At = DateTime.UtcNow, AfterJson = JsonSerializer.Serialize(after)
    });

    private async Task ChangeStockAsync(Guid branchId, Guid ingredientId, decimal delta, string type, string reference, CancellationToken ct)
        => await ChangeStockAsync(branchId, ingredientId, delta, type, reference, ct, null);

    private async Task ChangeStockAsync(Guid branchId, Guid ingredientId, decimal delta, string type, string reference, CancellationToken ct, string? note)
    {
        var key = $"{db.CurrentTenantId}:{branchId}:{ingredientId}";
        var gate = StockLocks.GetOrAdd(key, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            for (var attempt = 0; ; attempt++)
            {
                var stock = await db.IngredientStocks.SingleOrDefaultAsync(x => x.BranchId == branchId && x.IngredientId == ingredientId, ct);
                var isNew = stock is null; stock ??= new IngredientStock { BranchId = branchId, IngredientId = ingredientId };
                stock.Quantity += delta;
                if (stock.Quantity < 0) throw new InvalidOperationException("INSUFFICIENT_STOCK");
                if (isNew) db.IngredientStocks.Add(stock);
                var movement = new StockMovement { BranchId = branchId, IngredientId = ingredientId, Type = type, Quantity = delta, Reference = reference, Note = note, CreatedByUserId = UserId };
                db.StockMovements.Add(movement);
                Audit($"inventory.stock.{type.ToLowerInvariant()}", "StockMovement", movement.Id, new { branchId, ingredientId, delta, reference, note });
                try
                {
                    await db.SaveChangesAsync(ct);
                    if (stock.Quantity <= await db.Ingredients.Where(x => x.Id == ingredientId).Select(x => x.ReorderLevel).SingleOrDefaultAsync(ct))
                        await NotifyLowStockAsync(branchId, ingredientId, stock.Quantity, ct);
                    return;
                }
                catch (DbUpdateConcurrencyException) when (attempt < 2 && !isNew)
                {
                    db.StockMovements.Remove(movement);
                    foreach (var audit in db.AuditLogs.Local.Where(x => x.EntityId == movement.Id).ToArray()) db.AuditLogs.Remove(audit);
                    await db.Entry(stock).ReloadAsync(ct); stock.Quantity += delta;
                }
            }
        }
        finally { gate.Release(); }
    }

    private async Task NotifyLowStockAsync(Guid branchId, Guid ingredientId, decimal quantity, CancellationToken ct)
    {
        if (notifications is null) return;
        var ingredient = await db.Ingredients.AsNoTracking().Where(x => x.Id == ingredientId).Select(x => new { x.Name, x.ReorderLevel }).SingleOrDefaultAsync(ct);
        var branch = await db.Branches.AsNoTracking().Where(x => x.Id == branchId).Select(x => x.Name).SingleOrDefaultAsync(ct);
        if (ingredient is null || branch is null) return;
        var ownerRole = await db.Roles.Where(x => x.Code == "business-owner").Select(x => x.Id).ToListAsync(ct);
        var managerRole = await db.Roles.Where(x => x.Code == "branch-manager").Select(x => x.Id).ToListAsync(ct);
        var ownerIds = await db.UserRoles.Where(x => ownerRole.Contains(x.RoleId)).Select(x => x.UserId).ToListAsync(ct);
        var managerIds = await (from link in db.UserBranches join role in db.UserRoles on link.UserId equals role.UserId
                                where link.BranchId == branchId && managerRole.Contains(role.RoleId) select link.UserId).ToListAsync(ct);
        var recipients = await db.Users.Where(x => ownerIds.Contains(x.Id) || managerIds.Contains(x.Id))
            .Select(x => new { x.Email, x.FullName }).ToListAsync(ct);
        var dayKey = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyyMMdd");
        foreach (var recipient in recipients.Where(x => !string.IsNullOrWhiteSpace(x.Email)))
            await notifications.QueueAsync("low-stock", recipient.Email, recipient.FullName,
                new Dictionary<string, string?> { ["ingredient"] = ingredient.Name, ["branch"] = branch,
                    ["quantity"] = quantity.ToString("0.###"), ["reorderLevel"] = ingredient.ReorderLevel.ToString("0.###") },
                ct, $"low-stock:{branchId:N}:{ingredientId:N}:{dayKey}:{recipient.Email!.ToLowerInvariant()}");
    }
}
