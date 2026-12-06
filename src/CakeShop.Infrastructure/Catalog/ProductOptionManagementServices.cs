using CakeShop.Application.Catalog;
using CakeShop.Application.Common;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.Catalog;

public sealed class AddOnService(AppDbContext db)
{
    public async Task<PagedResult<AddOnResponse>> ListAsync(int page, int pageSize, string? search, CancellationToken ct)
    {
        page = Math.Max(page, 1); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = db.AddOns.AsNoTracking().Where(x => search == null || x.Name.Contains(search));
        var total = await query.LongCountAsync(ct);
        var items = await query.OrderBy(x => x.Name).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new AddOnResponse(x.Id, x.Name, x.Description, x.Price, x.IsActive)).ToListAsync(ct);
        return new(items, page, pageSize, total);
    }

    public async Task<Result<AddOnResponse>> SaveAsync(Guid? id, AddOnRequest request, CancellationToken ct)
    {
        var name = request.Name.Trim();
        if (await db.AddOns.AnyAsync(x => x.Name == name && (!id.HasValue || x.Id != id.Value), ct)) return Result<AddOnResponse>.Failure("ADDON_EXISTS", "An add-on with this name already exists.");
        var item = id.HasValue ? await db.AddOns.SingleOrDefaultAsync(x => x.Id == id, ct) : new AddOn();
        if (item is null) return Result<AddOnResponse>.Failure("NOT_FOUND", "Add-on not found.");
        item.Name = name; item.Description = request.Description?.Trim(); item.Price = request.Price; item.IsActive = request.IsActive;
        if (!id.HasValue) db.AddOns.Add(item);
        Audit(id.HasValue ? "addon.updated" : "addon.created", item.Id);
        await db.SaveChangesAsync(ct);
        return Result<AddOnResponse>.Success(new(item.Id, item.Name, item.Description, item.Price, item.IsActive));
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct)
    {
        var item = await db.AddOns.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (item is null) return false;
        var mappings = await db.ProductAddOns.Where(x => x.AddOnId == id).ToListAsync(ct);
        db.ProductAddOns.RemoveRange(mappings); db.AddOns.Remove(item); Audit("addon.deleted", id);
        await db.SaveChangesAsync(ct); return true;
    }

    public async Task<IReadOnlyList<ProductAddOnResponse>?> ListForProductAsync(Guid productId, CancellationToken ct)
    {
        if (!await db.Products.AnyAsync(x => x.Id == productId, ct)) return null;
        return await db.ProductAddOns.AsNoTracking().Where(x => x.ProductId == productId)
            .Join(db.AddOns, link => link.AddOnId, addon => addon.Id, (link, addon) => new ProductAddOnResponse(
                link.Id, link.ProductId, addon.Id, addon.Name, addon.Price, link.PriceOverride, link.IsAvailable, link.SortOrder))
            .OrderBy(x => x.SortOrder).ThenBy(x => x.AddOnName).ToListAsync(ct);
    }

    public async Task<Result<ProductAddOnResponse>> SaveProductMappingAsync(Guid productId, ProductAddOnRequest request, CancellationToken ct)
    {
        if (!await db.Products.AnyAsync(x => x.Id == productId, ct) || !await db.AddOns.AnyAsync(x => x.Id == request.AddOnId, ct))
            return Result<ProductAddOnResponse>.Failure("NOT_FOUND", "Product or add-on not found.");
        var item = await db.ProductAddOns.SingleOrDefaultAsync(x => x.ProductId == productId && x.AddOnId == request.AddOnId, ct);
        if (item is null) { item = new ProductAddOn { ProductId = productId, AddOnId = request.AddOnId }; db.ProductAddOns.Add(item); }
        item.PriceOverride = request.PriceOverride; item.IsAvailable = request.IsAvailable; item.SortOrder = request.SortOrder;
        Audit("product.addon.updated", item.Id); await db.SaveChangesAsync(ct);
        var addon = await db.AddOns.SingleAsync(x => x.Id == request.AddOnId, ct);
        return Result<ProductAddOnResponse>.Success(new(item.Id, productId, addon.Id, addon.Name, addon.Price, item.PriceOverride, item.IsAvailable, item.SortOrder));
    }

    public async Task<bool> RemoveProductMappingAsync(Guid productId, Guid addonId, CancellationToken ct)
    {
        var item = await db.ProductAddOns.SingleOrDefaultAsync(x => x.ProductId == productId && x.AddOnId == addonId, ct);
        if (item is null) return false;
        db.ProductAddOns.Remove(item); Audit("product.addon.removed", item.Id); await db.SaveChangesAsync(ct); return true;
    }

    private void Audit(string action, Guid id) => db.AuditLogs.Add(new AuditLog { TenantId = db.CurrentTenantId, Action = action, Entity = "AddOn", EntityId = id, At = DateTime.UtcNow });
}

public sealed class BranchProductService(AppDbContext db, BranchScope branchScope)
{
    public async Task<PagedResult<BranchProductResponse>?> ListAsync(Guid branchId, int page, int pageSize, CancellationToken ct)
    {
        if (!await branchScope.CanAccessAsync(branchId, ct)) return null;
        page = Math.Max(page, 1); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = db.BranchProducts.AsNoTracking().Where(x => x.BranchId == branchId);
        var total = await query.LongCountAsync(ct);
        var rows = await query.Join(db.Products, row => row.ProductId, product => product.Id, (row, product) => new { row, product })
            .OrderBy(x => x.product.Name).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new(rows.Select(x => new BranchProductResponse(x.row.Id, branchId, x.product.Id, x.product.Name,
            x.product.Slug, x.product.BasePrice, x.row.PriceOverride, x.row.IsAvailable)).ToArray(), page, pageSize, total);
    }

    public async Task<Result<BranchProductResponse>> UpsertAsync(Guid branchId, Guid productId, BranchProductRequest request, CancellationToken ct)
    {
        if (!await branchScope.CanAccessAsync(branchId, ct)) return Result<BranchProductResponse>.Failure("FORBIDDEN", "You cannot manage this branch.");
        var product = await db.Products.SingleOrDefaultAsync(x => x.Id == productId, ct);
        if (product is null) return Result<BranchProductResponse>.Failure("NOT_FOUND", "Product not found.");
        var row = await db.BranchProducts.SingleOrDefaultAsync(x => x.BranchId == branchId && x.ProductId == productId, ct);
        if (row is null) { row = new BranchProduct { BranchId = branchId, ProductId = productId }; db.BranchProducts.Add(row); }
        row.IsAvailable = request.IsAvailable; row.PriceOverride = request.PriceOverride;
        Audit("branch.product.updated", row.Id); await db.SaveChangesAsync(ct);
        return Result<BranchProductResponse>.Success(new(row.Id, branchId, product.Id, product.Name, product.Slug, product.BasePrice, row.PriceOverride, row.IsAvailable));
    }

    public async Task<bool> DeleteAsync(Guid branchId, Guid productId, CancellationToken ct)
    {
        if (!await branchScope.CanAccessAsync(branchId, ct)) return false;
        var row = await db.BranchProducts.SingleOrDefaultAsync(x => x.BranchId == branchId && x.ProductId == productId, ct);
        if (row is null) return false;
        db.BranchProducts.Remove(row); Audit("branch.product.removed", row.Id); await db.SaveChangesAsync(ct); return true;
    }
    private void Audit(string action, Guid id) => db.AuditLogs.Add(new AuditLog { TenantId = db.CurrentTenantId, Action = action, Entity = "BranchProduct", EntityId = id, At = DateTime.UtcNow });
}

public sealed class PricingService(AppDbContext db, BranchScope branchScope)
{
    public async Task<Result<PricingQuote>> CalculateAsync(Guid productId, PricingPreviewRequest request, CancellationToken ct)
    {
        if (!await branchScope.CanAccessAsync(request.BranchId, ct)) return Result<PricingQuote>.Failure("BRANCH_NOT_FOUND", "Branch not found.");
        var product = await db.Products.AsNoTracking().SingleOrDefaultAsync(x => x.Id == productId && x.IsActive, ct);
        if (product is null) return Result<PricingQuote>.Failure("PRODUCT_NOT_FOUND", "Active product not found.");
        var branchProduct = await db.BranchProducts.AsNoTracking().SingleOrDefaultAsync(x => x.ProductId == productId && x.BranchId == request.BranchId, ct);
        if (branchProduct is null || !branchProduct.IsAvailable) return Result<PricingQuote>.Failure("PRODUCT_UNAVAILABLE_AT_BRANCH", "Product is unavailable at this branch.");
        var groups = await db.OptionGroups.AsNoTracking().Where(x => x.ProductId == productId && x.IsActive).ToListAsync(ct);
        var values = await db.OptionValues.AsNoTracking().Where(x => x.IsActive && groups.Select(g => g.Id).Contains(x.OptionGroupId) && request.OptionValueIds.Contains(x.Id)).ToListAsync(ct);
        if (values.Count != request.OptionValueIds.Count) return Result<PricingQuote>.Failure("OPTION_VALUE_INVALID", "One or more selected options are unavailable.");
        foreach (var group in groups)
        {
            var selected = values.Count(x => x.OptionGroupId == group.Id);
            if (group.IsRequired && selected == 0) return Result<PricingQuote>.Failure("OPTION_REQUIRED", $"Choose a value for {group.Name}.");
            if (group.SelectionType == Domain.Enums.OptionSelectionType.SingleSelect && selected > 1)
                return Result<PricingQuote>.Failure("OPTION_SINGLE_SELECT", $"Choose only one value for {group.Name}.");
        }
        var branchRestrictions = await db.OptionValueBranches.AsNoTracking().Where(x => values.Select(v => v.Id).Contains(x.OptionValueId)).ToListAsync(ct);
        foreach (var value in values)
        {
            var restrictions = branchRestrictions.Where(x => x.OptionValueId == value.Id).ToArray();
            if (restrictions.Length > 0 && restrictions.All(x => x.BranchId != request.BranchId))
                return Result<PricingQuote>.Failure("OPTION_UNAVAILABLE_AT_BRANCH", $"{value.Label} is unavailable at this branch.");
        }
        decimal basePrice = branchProduct.PriceOverride ?? product.BasePrice;
        var absolute = values.Where(x => x.AbsolutePrice.HasValue).ToArray();
        if (absolute.Length > 1) return Result<PricingQuote>.Failure("MULTIPLE_ABSOLUTE_PRICES", "Only one absolute-price option may be selected.");
        if (absolute.Length == 1) basePrice = absolute[0].AbsolutePrice!.Value;
        var optionTotal = values.Sum(x => x.PriceDelta ?? 0m);
        var optionLines = values.Select(x => new PricingComponent(x.Id, x.Label, x.PriceDelta ?? 0m)).ToArray();
        var links = await db.ProductAddOns.AsNoTracking().Where(x => x.ProductId == productId && request.AddOnIds.Contains(x.AddOnId) && x.IsAvailable)
            .Join(db.AddOns.AsNoTracking().Where(x => x.IsActive), link => link.AddOnId, addon => addon.Id, (link, addon) => new { link, addon }).ToListAsync(ct);
        if (links.Count != request.AddOnIds.Count) return Result<PricingQuote>.Failure("ADDON_UNAVAILABLE", "One or more selected add-ons are unavailable.");
        var addOnLines = links.Select(x => new PricingComponent(x.addon.Id, x.addon.Name, x.link.PriceOverride ?? x.addon.Price)).ToArray();
        var addOnTotal = addOnLines.Sum(x => x.Amount);
        var productionUnits = product.ProductionUnits + values.Sum(x => x.ProductionUnitsDelta);
        if (productionUnits <= 0) return Result<PricingQuote>.Failure("INVALID_PRODUCTION_UNITS", "Selected options result in invalid production units.");
        var total = basePrice + optionTotal + addOnTotal;
        if (total < 0) return Result<PricingQuote>.Failure("INVALID_PRICE", "Selected options result in a negative price.");
        return Result<PricingQuote>.Success(new(productId, request.BranchId, basePrice, optionTotal, addOnTotal, total, productionUnits, optionLines, addOnLines));
    }
}
