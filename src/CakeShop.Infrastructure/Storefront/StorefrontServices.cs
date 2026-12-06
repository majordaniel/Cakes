using System.Text.Json;
using CakeShop.Application.Common;
using CakeShop.Application.Storefront;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.Storefront;

public sealed class StorefrontCatalogService(AppDbContext db)
{
    public async Task<IReadOnlyList<StoreCategory>> GetCategoriesAsync(CancellationToken ct)
    {
        var rows = await db.Categories.AsNoTracking().Where(x => x.IsActive)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Name)
            .Select(x => new StoreCategory(x.Id, x.ParentCategoryId, x.Name, x.Slug, x.SortOrder, x.ImageUrl, Array.Empty<StoreCategory>()))
            .ToListAsync(ct);
        var byParent = rows.Where(x => x.ParentCategoryId.HasValue).GroupBy(x => x.ParentCategoryId!.Value)
            .ToDictionary(x => x.Key, x => x.ToArray());
        StoreCategory Build(StoreCategory row, HashSet<Guid> path) => row with
        {
            Children = path.Add(row.Id) && byParent.TryGetValue(row.Id, out var children)
                ? children.Select(child => Build(child, new HashSet<Guid>(path))).ToArray()
                : []
        };
        return rows.Where(x => x.ParentCategoryId is null).Select(x => Build(x, [])).ToArray();
    }

    public async Task<PagedResult<StoreProductCard>> GetProductsAsync(StoreProductQuery request, CancellationToken ct)
    {
        if (request.BranchId.HasValue && !await db.Branches.AsNoTracking()
                .AnyAsync(x => x.Id == request.BranchId.Value && x.IsActive, ct))
            return new([], request.SafePage, request.SafePageSize, 0);
        var query = db.Products.AsNoTracking().Where(x => x.IsActive);
        var categoryIds = ParseIds(request.Categories);
        if (categoryIds.Length > 0)
            query = query.Where(p => db.ProductCategories.Any(m => m.ProductId == p.Id && categoryIds.Contains(m.CategoryId)));
        if (request.MinPrice.HasValue) query = query.Where(p => (request.BranchId.HasValue
            ? db.BranchProducts.Where(bp => bp.ProductId == p.Id && bp.BranchId == request.BranchId).Select(bp => bp.PriceOverride).FirstOrDefault() ?? p.BasePrice
            : p.BasePrice) >= request.MinPrice.Value);
        if (request.MaxPrice.HasValue) query = query.Where(p => (request.BranchId.HasValue
            ? db.BranchProducts.Where(bp => bp.ProductId == p.Id && bp.BranchId == request.BranchId).Select(bp => bp.PriceOverride).FirstOrDefault() ?? p.BasePrice
            : p.BasePrice) <= request.MaxPrice.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(p => p.Name.Contains(term) || p.Slug.Contains(term) ||
                (p.ShortDescription != null && p.ShortDescription.Contains(term)));
        }
        if (request.BrandId.HasValue) query = query.Where(p => p.BrandId == request.BrandId.Value);
        if (request.BranchId.HasValue)
            query = query.Where(p => db.BranchProducts.Any(bp => bp.ProductId == p.Id && bp.BranchId == request.BranchId && bp.IsAvailable));

        query = (request.Sort?.ToLowerInvariant()) switch
        {
            "price" or "price-asc" => query.OrderBy(p => request.BranchId.HasValue
                ? db.BranchProducts.Where(bp => bp.ProductId == p.Id && bp.BranchId == request.BranchId).Select(bp => bp.PriceOverride).FirstOrDefault() ?? p.BasePrice
                : p.BasePrice).ThenBy(p => p.Id),
            "price-desc" => query.OrderByDescending(p => request.BranchId.HasValue
                ? db.BranchProducts.Where(bp => bp.ProductId == p.Id && bp.BranchId == request.BranchId).Select(bp => bp.PriceOverride).FirstOrDefault() ?? p.BasePrice
                : p.BasePrice).ThenBy(p => p.Id),
            "name-desc" => query.OrderByDescending(p => p.Name).ThenBy(p => p.Id),
            "newest" => query.OrderByDescending(p => p.CreatedAt).ThenBy(p => p.Id),
            _ => query.OrderBy(p => p.Name).ThenBy(p => p.Id)
        };
        var total = await query.LongCountAsync(ct);
        var products = await query.Skip((request.SafePage - 1) * request.SafePageSize).Take(request.SafePageSize)
            .Select(p => new { p.Id, p.Name, p.Slug, p.ShortDescription, p.BasePrice, p.IsFeatured })
            .ToListAsync(ct);
        if (products.Count == 0) return new([], request.SafePage, request.SafePageSize, total);
        var ids = products.Select(p => p.Id).ToArray();
        var mappings = await db.ProductCategories.AsNoTracking().Where(x => ids.Contains(x.ProductId)).ToListAsync(ct);
        var images = await db.ProductImages.AsNoTracking().Where(x => ids.Contains(x.ProductId))
            .OrderByDescending(x => x.IsPrimary).ThenBy(x => x.SortOrder).ToListAsync(ct);
        var map = mappings.GroupBy(x => x.ProductId).ToDictionary(g => g.Key, g => (IReadOnlyList<Guid>)g.Select(x => x.CategoryId).ToArray());
        var primary = images.GroupBy(x => x.ProductId).ToDictionary(g => g.Key, g => g.First().ThumbUrl);
        var overrides = request.BranchId.HasValue
            ? await db.BranchProducts.AsNoTracking().Where(x => ids.Contains(x.ProductId) && x.BranchId == request.BranchId)
                .ToDictionaryAsync(x => x.ProductId, x => x.PriceOverride, ct)
            : new Dictionary<Guid, decimal?>();
        var result = products.Select(p => new StoreProductCard(p.Id, p.Name, p.Slug, p.ShortDescription,
            request.BranchId.HasValue && overrides.TryGetValue(p.Id, out var price) ? price ?? p.BasePrice : p.BasePrice,
            primary.GetValueOrDefault(p.Id), map.GetValueOrDefault(p.Id, []), p.IsFeatured)).ToArray();
        return new(result, request.SafePage, request.SafePageSize, total);
    }

    public async Task<StoreProductDetail?> GetProductAsync(string slug, CancellationToken ct)
    {
        var p = await db.Products.AsNoTracking().SingleOrDefaultAsync(x => x.Slug == slug && x.IsActive, ct);
        if (p is null) return null;
        var images = await db.ProductImages.AsNoTracking().Where(x => x.ProductId == p.Id)
            .OrderByDescending(x => x.IsPrimary).ThenBy(x => x.SortOrder)
            .Select(x => new StoreProductImage(x.ThumbUrl, x.MediumUrl, x.LargeUrl, x.AltText, x.IsPrimary)).ToListAsync(ct);
        var groups = await db.OptionGroups.AsNoTracking().Where(x => x.ProductId == p.Id && x.IsActive)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Name).ToListAsync(ct);
        var groupIds = groups.Select(x => x.Id).ToArray();
        var values = await db.OptionValues.AsNoTracking().Where(x => groupIds.Contains(x.OptionGroupId) && x.IsActive)
            .OrderBy(x => x.SortOrder).ToListAsync(ct);
        var valueImageIds = values.Where(v => v.ProductImageId.HasValue).Select(v => v.ProductImageId!.Value).ToArray();
        var valueImages = valueImageIds.Length == 0 ? new Dictionary<Guid, string>() :
            await db.ProductImages.AsNoTracking().Where(x => valueImageIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.ThumbUrl, ct);
        var productAddOns = await db.ProductAddOns.AsNoTracking()
            .Where(x => x.ProductId == p.Id && x.IsAvailable)
            .ToListAsync(ct);
        var addOnIds = productAddOns.Select(x => x.AddOnId).Distinct().ToArray();
        var availableAddOns = addOnIds.Length == 0
            ? []
            : await db.AddOns.AsNoTracking().Where(x => addOnIds.Contains(x.Id) && x.IsActive).ToListAsync(ct);
        var addOnsById = availableAddOns.ToDictionary(x => x.Id);
        var addOns = productAddOns
            .Where(link => addOnsById.ContainsKey(link.AddOnId))
            .Select(link =>
            {
                var addOn = addOnsById[link.AddOnId];
                return new StoreAddOn(addOn.Id, addOn.Name, addOn.Description, link.PriceOverride ?? addOn.Price);
            })
            .OrderBy(x => x.Name)
            .ToArray();
        var approvedReviews = db.CustomerReviews.AsNoTracking().Where(review => review.ProductId == p.Id && review.Status == "Approved");
        var reviewCount = await approvedReviews.CountAsync(ct);
        var averageRating = reviewCount == 0 ? 0m : (decimal)Math.Round(await approvedReviews.AverageAsync(review => (double)review.Rating, ct), 2);
        var publicReviews = await (from review in approvedReviews
                                  join customer in db.Customers.AsNoTracking() on review.CustomerId equals customer.Id
                                  orderby review.CreatedAt descending
                                  select new StoreProductReview(review.Rating, review.Title, review.Comment, customer.Name, review.CreatedAt))
            .Take(100).ToListAsync(ct);
        var reviewSummary = new StoreProductReviewSummary(averageRating, reviewCount, publicReviews);
        return new(p.Id, p.Name, p.Slug, p.ShortDescription, p.Description, p.BasePrice, p.LeadTimeHours,
            p.AllowCustomMessage, p.MaxMessageLength, p.AllowReferenceImage, p.AllergenInfo, p.SeoTitle, p.SeoDescription,
            images, groups.Select(g => new StoreOptionGroup(g.Id, g.Name, g.Kind.ToString(), g.SelectionType.ToString(),
                g.DisplayStyle.ToString(), g.IsRequired, values.Where(v => v.OptionGroupId == g.Id).Select(v =>
                    new StoreOptionValue(v.Id, v.Label, v.ColourHex, v.SwatchImageUrl, v.PriceDelta, v.AbsolutePrice,
                        v.ProductionUnitsDelta, v.ProductImageId.HasValue ? valueImages.GetValueOrDefault(v.ProductImageId.Value) : null)).ToArray())).ToArray(),
            addOns, reviewSummary);
    }

    public async Task<Result<StorePriceQuote>> QuoteAsync(string slug, StorePriceQuoteRequest request, CancellationToken ct)
    {
        var product = await db.Products.AsNoTracking().SingleOrDefaultAsync(x => x.Slug == slug && x.IsActive, ct);
        if (product is null) return Result<StorePriceQuote>.Failure("PRODUCT_NOT_FOUND", "Active product not found.");
        var branchPrice = product.BasePrice;
        if (request.BranchId is Guid branchId)
        {
            var bp = await db.BranchProducts.AsNoTracking().SingleOrDefaultAsync(x => x.ProductId == product.Id && x.BranchId == branchId && x.IsAvailable, ct);
            if (bp is null) return Result<StorePriceQuote>.Failure("PRODUCT_UNAVAILABLE_AT_BRANCH", "Product is unavailable at this branch.");
            branchPrice = bp.PriceOverride ?? branchPrice;
        }
        var groups = await db.OptionGroups.AsNoTracking().Where(x => x.ProductId == product.Id && x.IsActive).ToListAsync(ct);
        var values = await db.OptionValues.AsNoTracking().Where(x => x.IsActive && groups.Select(g => g.Id).Contains(x.OptionGroupId) && request.OptionValueIds.Contains(x.Id)).ToListAsync(ct);
        if (values.Count != request.OptionValueIds.Distinct().Count() || request.OptionValueIds.Distinct().Count() != request.OptionValueIds.Count)
            return Result<StorePriceQuote>.Failure("OPTION_VALUE_INVALID", "One or more selected options are unavailable.");
        foreach (var group in groups)
        {
            var count = values.Count(v => v.OptionGroupId == group.Id);
            if (group.IsRequired && count == 0) return Result<StorePriceQuote>.Failure("OPTION_REQUIRED", $"Choose a value for {group.Name}.");
            if (group.SelectionType == Domain.Enums.OptionSelectionType.SingleSelect && count > 1)
                return Result<StorePriceQuote>.Failure("OPTION_SINGLE_SELECT", $"Choose only one value for {group.Name}.");
        }
        if (values.Any(v => !groups.Any(g => g.Id == v.OptionGroupId)))
            return Result<StorePriceQuote>.Failure("OPTION_VALUE_INVALID", "Selected option does not belong to this product.");
        if (request.BranchId is Guid branch && values.Count > 0)
        {
            var restricted = await db.OptionValueBranches.AsNoTracking().Where(x => values.Select(v => v.Id).Contains(x.OptionValueId)).ToListAsync(ct);
            if (values.Any(v => restricted.Any(r => r.OptionValueId == v.Id) && restricted.Where(r => r.OptionValueId == v.Id).All(r => r.BranchId != branch)))
                return Result<StorePriceQuote>.Failure("OPTION_UNAVAILABLE_AT_BRANCH", "A selected option is unavailable at this branch.");
        }
        var absolute = values.Where(x => x.AbsolutePrice.HasValue).ToArray();
        if (absolute.Length > 1) return Result<StorePriceQuote>.Failure("MULTIPLE_ABSOLUTE_PRICES", "Only one absolute-price option may be selected.");
        if (absolute.Length == 1) branchPrice = absolute[0].AbsolutePrice!.Value;
        var addonIds = request.AddOnIds.Distinct().ToArray();
        if (addonIds.Length != request.AddOnIds.Count) return Result<StorePriceQuote>.Failure("ADDON_UNAVAILABLE", "Duplicate add-ons are not allowed.");
        var addOns = await db.ProductAddOns.AsNoTracking().Where(x => x.ProductId == product.Id && addonIds.Contains(x.AddOnId) && x.IsAvailable)
            .Join(db.AddOns.AsNoTracking().Where(x => x.IsActive), link => link.AddOnId, addOn => addOn.Id,
                (link, addOn) => link.PriceOverride ?? addOn.Price).ToListAsync(ct);
        if (addOns.Count != addonIds.Length) return Result<StorePriceQuote>.Failure("ADDON_UNAVAILABLE", "One or more add-ons are unavailable.");
        var production = product.ProductionUnits + values.Sum(x => x.ProductionUnitsDelta);
        var optionTotal = values.Sum(x => x.PriceDelta ?? 0m);
        var addOnTotal = addOns.Sum();
        if (production < 1 || branchPrice + optionTotal + addOnTotal < 0)
            return Result<StorePriceQuote>.Failure("INVALID_PRICE", "The selected configuration produces an invalid price or production amount.");
        return Result<StorePriceQuote>.Success(new(product.Id, request.BranchId, branchPrice, optionTotal, addOnTotal,
            branchPrice + optionTotal + addOnTotal, production));
    }

    private static Guid[] ParseIds(string? values) => string.IsNullOrWhiteSpace(values) ? [] : values.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(value => Guid.TryParse(value, out var id) ? (Guid?)id : null).Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToArray();
}

public sealed class StorefrontBranchService(AppDbContext db)
{
    public async Task<IReadOnlyList<StoreBranchOption>> GetOptionsAsync(StoreBranchOptionsQuery request, CancellationToken ct)
    {
        if (!TryFulfilment(request.FulfilmentType, out var pickup)) return [];
        var products = ParseIds(request.ProductIds);
        if (!pickup && !request.ZoneId.HasValue && string.IsNullOrWhiteSpace(request.Address)) return [];
        var branches = await db.Branches.AsNoTracking().Where(x => x.IsActive && (pickup ? x.AcceptsPickup : x.AcceptsDelivery))
            .OrderBy(x => x.Name).ToListAsync(ct);
        if (!pickup && request.ZoneId.HasValue)
        {
            var zoneExists = await db.DeliveryZones.AnyAsync(x => x.Id == request.ZoneId.Value && x.IsActive, ct);
            if (!zoneExists) return [];
            var mappedBranchIds = await db.BranchDeliveryZones.AsNoTracking().Where(x => x.DeliveryZoneId == request.ZoneId.Value)
                .Select(x => x.BranchId).ToListAsync(ct);
            branches = branches.Where(b => mappedBranchIds.Contains(b.Id)).ToList();
        }
        if (!pickup && !request.ZoneId.HasValue && !string.IsNullOrWhiteSpace(request.Address))
        {
            var zone = await MatchZoneAsync(null, request.Address, ct);
            if (zone is null) return [];
            var mappedBranchIds = await db.BranchDeliveryZones.AsNoTracking().Where(x => x.DeliveryZoneId == zone.Id)
                .Select(x => x.BranchId).ToListAsync(ct);
            branches = branches.Where(b => mappedBranchIds.Contains(b.Id)).ToList();
        }
        if (products.Length > 0)
        {
            var available = await db.BranchProducts.AsNoTracking().Where(x => x.IsAvailable && products.Contains(x.ProductId)).ToListAsync(ct);
            branches = branches.Where(b => products.All(id => available.Any(x => x.BranchId == b.Id && x.ProductId == id))).ToList();
            var activeCount = await db.Products.CountAsync(p => p.IsActive && products.Contains(p.Id), ct);
            if (activeCount != products.Length) return [];
        }
        return await ToOptionsAsync(branches, products, ct);
    }

    public async Task<DeliveryZone?> MatchZoneAsync(Guid? zoneId, string? address, CancellationToken ct)
    {
        var zones = await db.DeliveryZones.AsNoTracking().Where(x => x.IsActive).ToListAsync(ct);
        if (zoneId.HasValue) return zones.SingleOrDefault(x => x.Id == zoneId.Value);
        if (string.IsNullOrWhiteSpace(address)) return null;
        var candidates = zones.SelectMany(zone => ParseAreas(zone.AreasJson).Select(area => (zone, area)))
            .Where(x => address.Contains(x.area, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => x.area.Length).ToArray();
        return candidates.FirstOrDefault().zone;
    }

    public async Task<IReadOnlyList<StoreBranchOption>> ForZoneAsync(Guid zoneId, IReadOnlyList<Guid> productIds, CancellationToken ct)
    {
        var query = new StoreBranchOptionsQuery("delivery", string.Join(',', productIds), zoneId, null, null, null);
        return await GetOptionsAsync(query, ct);
    }

    private async Task<IReadOnlyList<StoreBranchOption>> ToOptionsAsync(IReadOnlyList<Branch> branches, Guid[] products, CancellationToken ct)
    {
        if (branches.Count == 0) return [];
        var ids = branches.Select(x => x.Id).ToArray();
        var hours = await db.BranchOpeningHours.AsNoTracking().Where(x => ids.Contains(x.BranchId))
            .OrderBy(x => x.DayOfWeek).ToListAsync(ct);
        var holidays = await db.BranchHolidays.AsNoTracking().Where(x => ids.Contains(x.BranchId)).ToListAsync(ct);
        var capacities = await db.BranchCapacities.AsNoTracking().Where(x => ids.Contains(x.BranchId)).ToListAsync(ct);
        var productRows = new List<(int LeadHours, int Units)>();
        if (products.Length > 0)
            productRows = await db.Products.AsNoTracking().Where(x => products.Contains(x.Id))
                .Select(x => new ValueTuple<int, int>(x.LeadTimeHours, x.ProductionUnits)).ToListAsync(ct);
        var leadHours = productRows.Count == 0 ? 0 : productRows.Max(x => x.LeadHours);
        var requiredUnits = productRows.Sum(x => x.Units);
        var options = new List<StoreBranchOption>();
        foreach (var branch in branches)
        {
            var branchHours = hours.Where(x => x.BranchId == branch.Id).Select(x => new StoreOpeningHour(x.DayOfWeek, x.OpensAt, x.ClosesAt, x.IsClosed)).ToArray();
            var candidate = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(leadHours));
            DateOnly? nextAvailable = null;
            for (var offset = 0; offset < 60; offset++, candidate = candidate.AddDays(1))
            {
                if (holidays.Any(h => h.BranchId == branch.Id && h.StartsOn <= candidate && h.EndsOn >= candidate)) continue;
                var day = branchHours.Where(h => h.DayOfWeek == candidate.DayOfWeek).ToArray();
                if (day.Length > 0 && day.All(h => h.IsClosed || h.OpensAt is null || h.ClosesAt is null)) continue;
                var capacity = capacities.FirstOrDefault(c => c.BranchId == branch.Id && c.CapacityDate == candidate)?.CapacityUnits ??
                    capacities.FirstOrDefault(c => c.BranchId == branch.Id && c.DefaultDayOfWeek == candidate.DayOfWeek)?.CapacityUnits;
                if (capacity.HasValue && capacity.Value < requiredUnits) continue;
                nextAvailable = candidate;
                break;
            }
            if (nextAvailable.HasValue)
                options.Add(new StoreBranchOption(branch.Id, branch.Name, branch.Address, branch.Phone, BuildMapUrl(branch), branchHours, nextAvailable.Value));
        }
        return options;
    }

    private static string? BuildMapUrl(Branch branch)
    {
        var query = branch.Latitude.HasValue && branch.Longitude.HasValue
            ? $"{branch.Latitude.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)},{branch.Longitude.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)}"
            : branch.Address;
        return string.IsNullOrWhiteSpace(query) ? null : $"https://www.google.com/maps/search/?api=1&query={Uri.EscapeDataString(query)}";
    }

    private static bool TryFulfilment(string value, out bool pickup)
    {
        pickup = string.Equals(value, "pickup", StringComparison.OrdinalIgnoreCase);
        return pickup || string.Equals(value, "delivery", StringComparison.OrdinalIgnoreCase);
    }
    private static Guid[] ParseIds(string? values) => string.IsNullOrWhiteSpace(values) ? [] : values.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(value => Guid.TryParse(value, out var id) ? (Guid?)id : null).Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToArray();
    private static string[] ParseAreas(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<string[]>(json) ?? []; } catch (JsonException) { return []; }
    }
}

public sealed class StorefrontDeliveryService(StorefrontBranchService branches)
{
    public async Task<Result<StoreDeliveryQuote>> QuoteAsync(StoreDeliveryQuoteRequest request, CancellationToken ct)
    {
        var zone = await branches.MatchZoneAsync(request.ZoneId, string.Join(' ', request.Locality, request.Address), ct);
        if (zone is null) return Result<StoreDeliveryQuote>.Failure("DELIVERY_ZONE_NOT_FOUND", "No delivery zone serves this address.");
        var minimumMet = !zone.MinOrder.HasValue || request.Subtotal >= zone.MinOrder.Value;
        var fee = zone.FreeAbove.HasValue && request.Subtotal >= zone.FreeAbove.Value ? 0m : zone.Fee;
        var eligible = await branches.ForZoneAsync(zone.Id, request.ProductIds.Distinct().ToArray(), ct);
        return Result<StoreDeliveryQuote>.Success(new(zone.Id, zone.Name, fee, zone.MinOrder, minimumMet, eligible));
    }
}
