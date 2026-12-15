using CakeShop.Application.Promotions;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Plans;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.Promotions;

public sealed class PromotionService(AppDbContext db, FeatureFlagService? featureFlags = null)
{
    public async Task<CouponValidationResponse> EvaluateAsync(string? code, Guid? couponId, Guid? customerId,
        Guid branchId, string fulfilmentType, decimal subtotal, decimal deliveryFee,
        IReadOnlyList<CouponCartLine> lines, CancellationToken ct)
    {
        if (db.CurrentTenantId is Guid tenantId && featureFlags is not null && (!string.IsNullOrWhiteSpace(code) || couponId.HasValue))
            await featureFlags.EnsureEnabledAsync(tenantId, "promotions", "Promotions", ct);
        if (string.IsNullOrWhiteSpace(code) && !couponId.HasValue)
            return new(true, null, null, 0m, false);
        var normalized = code?.Trim().ToUpperInvariant();
        var coupon = couponId.HasValue
            ? await db.Coupons.SingleOrDefaultAsync(x => x.Id == couponId.Value, ct)
            : await db.Coupons.SingleOrDefaultAsync(x => x.Code == normalized, ct);
        if (coupon is null) return Invalid("COUPON_NOT_FOUND", "This coupon code is not valid.");
        var now = DateTime.UtcNow;
        if (!coupon.IsActive) return Invalid("COUPON_INACTIVE", "This coupon is no longer active.");
        if (now < coupon.StartsAtUtc || now >= coupon.EndsAtUtc) return Invalid("COUPON_OUTSIDE_VALIDITY", "This coupon is outside its validity period.");
        var redemptionCount = await db.CouponRedemptions.CountAsync(x => x.CouponId == coupon.Id, ct);
        if (coupon.GlobalUsageLimit.HasValue && Math.Max(coupon.GlobalRedemptionCount, redemptionCount) >= coupon.GlobalUsageLimit.Value)
            return Invalid("COUPON_GLOBAL_LIMIT", "This coupon has reached its usage limit.");
        if (customerId.HasValue && coupon.PerCustomerUsageLimit.HasValue &&
            await db.CouponRedemptions.CountAsync(x => x.CouponId == coupon.Id && x.CustomerId == customerId, ct) >= coupon.PerCustomerUsageLimit.Value)
            return Invalid("COUPON_CUSTOMER_LIMIT", "You have reached this coupon's usage limit.");
        if (subtotal < coupon.MinimumOrder) return Invalid("COUPON_MINIMUM_NOT_MET", $"This coupon requires a minimum order of {coupon.MinimumOrder:0.00}.");

        var scopes = await db.CouponScopes.AsNoTracking().Where(x => x.CouponId == coupon.Id).ToListAsync(ct);
        var eligible = lines.ToArray();
        var branchScopes = scopes.Where(x => x.ScopeType == "Branch").ToArray();
        if (branchScopes.Length > 0 && branchScopes.All(x => x.ScopeId != branchId))
            return Invalid("COUPON_BRANCH_SCOPE", "This coupon is not available at the selected branch.");
        var productScopes = scopes.Where(x => x.ScopeType == "Product").Select(x => x.ScopeId).ToArray();
        var categoryScopes = scopes.Where(x => x.ScopeType == "Category").Select(x => x.ScopeId).ToArray();
        var scopedByProductOrCategory = productScopes.Length > 0 || categoryScopes.Length > 0;
        if (scopedByProductOrCategory)
        {
            List<Guid> productsInCategories = categoryScopes.Length == 0 ? [] : await db.ProductCategories.Where(x => categoryScopes.Contains(x.CategoryId))
                .Select(x => x.ProductId).Distinct().ToListAsync(ct);
            eligible = eligible.Where(x => productScopes.Contains(x.ProductId) || productsInCategories.Contains(x.ProductId)).ToArray();
        }
        if ((productScopes.Length > 0 || categoryScopes.Length > 0) && eligible.Length == 0)
            return Invalid("COUPON_PRODUCT_SCOPE", "No items in your cart qualify for this coupon.");
        var eligibleSubtotal = eligible.Sum(x => Math.Max(0m, x.LineTotal));
        var freeDelivery = coupon.Type == "FreeDelivery";
        if (freeDelivery && fulfilmentType != "delivery") return Invalid("COUPON_DELIVERY_ONLY", "This coupon applies to delivery orders only.");
        var discount = coupon.Type switch
        {
            "Percentage" => decimal.Round(eligibleSubtotal * coupon.Value / 100m, 2, MidpointRounding.AwayFromZero),
            "Fixed" => Math.Min(coupon.Value, eligibleSubtotal),
            "FreeDelivery" => Math.Max(0m, deliveryFee),
            _ => 0m
        };
        if (coupon.MaximumDiscount.HasValue) discount = Math.Min(discount, coupon.MaximumDiscount.Value);
        if (freeDelivery) discount = Math.Min(discount, deliveryFee);
        discount = Math.Clamp(discount, 0m, subtotal + (freeDelivery ? deliveryFee : 0m));
        return new(true, coupon.Code, null, discount, freeDelivery, coupon.Name, coupon.BannerText);
    }

    public async Task<CouponPage> ListAsync(int page, int pageSize, string? search, CancellationToken ct)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = db.Coupons.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(x => x.Code.Contains(search) || x.Name.Contains(search));
        var total = await query.LongCountAsync(ct);
        var rows = await query.OrderByDescending(x => x.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new(await ToResponsesAsync(rows, ct), page, pageSize, total);
    }

    public async Task<CouponResponse?> GetAsync(Guid id, CancellationToken ct)
    {
        var coupon = await db.Coupons.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        return coupon is null ? null : (await ToResponsesAsync([coupon], ct)).Single();
    }

    public async Task<CouponResponse> CreateAsync(CouponRequest request, CancellationToken ct)
    {
        if (db.CurrentTenantId is Guid tenantId && featureFlags is not null) await featureFlags.EnsureEnabledAsync(tenantId, "promotions", "Promotions", ct);
        Validate(request);
        await ValidateScopesAsync(request.Scopes, ct);
        var coupon = new Coupon();
        Apply(coupon, request);
        db.Coupons.Add(coupon);
        await ReplaceScopesAsync(coupon, request.Scopes, ct);
        await db.SaveChangesAsync(ct);
        return (await ToResponsesAsync([coupon], ct)).Single();
    }

    public async Task<CouponResponse?> UpdateAsync(Guid id, CouponRequest request, CancellationToken ct)
    {
        if (db.CurrentTenantId is Guid tenantId && featureFlags is not null) await featureFlags.EnsureEnabledAsync(tenantId, "promotions", "Promotions", ct);
        Validate(request);
        await ValidateScopesAsync(request.Scopes, ct);
        var coupon = await db.Coupons.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (coupon is null) return null;
        Apply(coupon, request);
        await ReplaceScopesAsync(coupon, request.Scopes, ct);
        await db.SaveChangesAsync(ct);
        return (await ToResponsesAsync([coupon], ct)).Single();
    }

    public async Task<bool> SetActiveAsync(Guid id, bool active, CancellationToken ct)
    {
        var coupon = await db.Coupons.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (coupon is null) return false;
        coupon.IsActive = active;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<CouponResponse>> AutoApplyBannersAsync(decimal subtotal, Guid branchId,
        string fulfilmentType, CancellationToken ct)
    {
        var rows = await db.Coupons.AsNoTracking().Where(x => x.IsActive && x.IsAutoApply && x.BannerText != null &&
            x.StartsAtUtc <= DateTime.UtcNow && x.EndsAtUtc > DateTime.UtcNow && x.MinimumOrder <= subtotal).ToListAsync(ct);
        var scopes = await db.CouponScopes.AsNoTracking().Where(x => rows.Select(c => c.Id).Contains(x.CouponId)).ToListAsync(ct);
        var allowed = rows.Where(c =>
        {
            var rule = scopes.Where(x => x.CouponId == c.Id).ToArray();
            var branch = rule.Where(x => x.ScopeType == "Branch").ToArray();
            return branch.Length == 0 || branch.Any(x => x.ScopeId == branchId);
        }).Where(c => c.Type != "FreeDelivery" || fulfilmentType == "delivery").ToArray();
        return await ToResponsesAsync(allowed, ct);
    }

    public async Task RecordRedemptionAsync(Coupon coupon, Order order, CancellationToken ct)
    {
        var already = await db.CouponRedemptions.AnyAsync(x => x.CouponId == coupon.Id && x.OrderId == order.Id, ct);
        if (already) return;
        coupon.GlobalRedemptionCount++;
        db.CouponRedemptions.Add(new CouponRedemption { CouponId = coupon.Id, OrderId = order.Id,
            CustomerId = order.CustomerId, CodeSnapshot = coupon.Code, DiscountAmount = order.DiscountTotal });
    }

    private async Task ReplaceScopesAsync(Coupon coupon, IReadOnlyList<CouponScopeInput> scopes, CancellationToken ct)
    {
        var old = await db.CouponScopes.Where(x => x.CouponId == coupon.Id).ToListAsync(ct);
        db.CouponScopes.RemoveRange(old);
        foreach (var scope in scopes.DistinctBy(x => (x.Type, x.Id)))
            db.CouponScopes.Add(new CouponScope { CouponId = coupon.Id, ScopeType = scope.Type, ScopeId = scope.Id });
    }

    private async Task ValidateScopesAsync(IReadOnlyList<CouponScopeInput> scopes, CancellationToken ct)
    {
        foreach (var group in scopes.GroupBy(x => x.Type))
        {
            var ids = group.Select(x => x.Id).Distinct().ToArray();
            var found = group.Key switch
            {
                "Product" => await db.Products.CountAsync(x => ids.Contains(x.Id), ct),
                "Category" => await db.Categories.CountAsync(x => ids.Contains(x.Id), ct),
                "Branch" => await db.Branches.CountAsync(x => ids.Contains(x.Id), ct),
                _ => 0
            };
            if (found != ids.Length) throw new ArgumentException($"One or more {group.Key.ToLowerInvariant()} scope records were not found in this tenant.");
        }
    }

    private async Task<IReadOnlyList<CouponResponse>> ToResponsesAsync(IReadOnlyList<Coupon> coupons, CancellationToken ct)
    {
        if (coupons.Count == 0) return [];
        var ids = coupons.Select(x => x.Id).ToArray();
        var scopes = await db.CouponScopes.AsNoTracking().Where(x => ids.Contains(x.CouponId)).ToListAsync(ct);
        var redemptionRows = await db.CouponRedemptions.AsNoTracking().Where(x => ids.Contains(x.CouponId))
            .GroupBy(x => x.CouponId).Select(g => new { Id = g.Key, Count = g.Count(), Discounts = g.Sum(x => x.DiscountAmount) })
            .ToDictionaryAsync(x => x.Id, ct);
        var output = new List<CouponResponse>();
        foreach (var coupon in coupons)
        {
            var redemptions = redemptionRows.GetValueOrDefault(coupon.Id);
            var couponOrderIds = db.CouponRedemptions.AsNoTracking().Where(x => x.CouponId == coupon.Id).Select(x => x.OrderId);
            var couponOrderSales = await db.Payments.AsNoTracking().Where(x => x.OrderId.HasValue && couponOrderIds.Contains(x.OrderId.Value) && x.Status == PaymentState.Confirmed)
                .GroupBy(x => x.OrderId).Select(g => g.Sum(x => x.Amount)).ToListAsync(ct);
            var nonCouponOrderIds = db.Orders.AsNoTracking().Where(o => o.CreatedAt >= coupon.StartsAtUtc && o.CreatedAt < coupon.EndsAtUtc &&
                o.Status != OrderStatus.Cancelled && !db.CouponRedemptions.Any(r => r.OrderId == o.Id)).Select(o => o.Id);
            var baselineSales = await db.Payments.AsNoTracking().Where(x => x.OrderId.HasValue && nonCouponOrderIds.Contains(x.OrderId.Value) && x.Status == PaymentState.Confirmed)
                .GroupBy(x => x.OrderId).Select(g => g.Sum(x => x.Amount)).ToListAsync(ct);
            var comparison = baselineSales.Count == 0 ? 0m : baselineSales.Average();
            var avgCouponOrder = couponOrderSales.Count == 0 ? 0m : couponOrderSales.Average();
            var uplift = (avgCouponOrder - comparison) * couponOrderSales.Count;
            output.Add(new(coupon.Id, coupon.Code, coupon.Name, coupon.Type, coupon.Value, coupon.MaximumDiscount,
                coupon.MinimumOrder, coupon.StartsAtUtc, coupon.EndsAtUtc, coupon.GlobalUsageLimit, coupon.PerCustomerUsageLimit,
                redemptions?.Count ?? 0, coupon.IsActive, coupon.IsAutoApply, coupon.BannerText,
                scopes.Where(x => x.CouponId == coupon.Id).Select(x => new CouponScopeInput(x.ScopeType, x.ScopeId)).ToArray(),
                couponOrderSales.Sum(), uplift, redemptions?.Discounts ?? 0m));
        }
        return output;
    }

    private static void Validate(CouponRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Code) || request.Code.Length > 64 || string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 160)
            throw new ArgumentException("Coupon code and name are required and must fit their limits.");
        if (request.Type is not ("Percentage" or "Fixed" or "FreeDelivery")) throw new ArgumentException("Coupon type is invalid.");
        if (request.Value < 0m || request.MinimumOrder < 0m || request.MaximumDiscount < 0m || request.EndsAtUtc <= request.StartsAtUtc)
            throw new ArgumentException("Coupon dates and amounts are invalid.");
        if (request.Type == "Percentage" && request.Value > 100m) throw new ArgumentException("Percentage coupons cannot exceed 100%.");
        if (request.GlobalUsageLimit < 0 || request.PerCustomerUsageLimit < 0) throw new ArgumentException("Usage limits cannot be negative.");
        if (request.Scopes.Any(x => x.Id == Guid.Empty || x.Type is not ("Product" or "Category" or "Branch")))
            throw new ArgumentException("Coupon scopes must specify a valid product, category, or branch.");
    }

    private static void Apply(Coupon coupon, CouponRequest request)
    {
        coupon.Code = request.Code.Trim().ToUpperInvariant(); coupon.Name = request.Name.Trim(); coupon.Type = request.Type;
        coupon.Value = request.Value; coupon.MaximumDiscount = request.MaximumDiscount; coupon.MinimumOrder = request.MinimumOrder;
        coupon.StartsAtUtc = DateTime.SpecifyKind(request.StartsAtUtc, DateTimeKind.Utc);
        coupon.EndsAtUtc = DateTime.SpecifyKind(request.EndsAtUtc, DateTimeKind.Utc);
        coupon.GlobalUsageLimit = request.GlobalUsageLimit; coupon.PerCustomerUsageLimit = request.PerCustomerUsageLimit;
        coupon.IsActive = request.IsActive; coupon.IsAutoApply = request.IsAutoApply;
        coupon.BannerText = string.IsNullOrWhiteSpace(request.BannerText) ? null : request.BannerText.Trim();
    }

    private static CouponValidationResponse Invalid(string code, string message) => new(false, code, message, 0m, false);
}
