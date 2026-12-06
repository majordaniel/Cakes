using System.Text.Json;
using CakeShop.Application.Storefront;
using CakeShop.Application.Promotions;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Promotions;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.Storefront;

public sealed class CartService(AppDbContext db, StorefrontCatalogService catalog, StorefrontBranchService branches,
    PromotionService? promotions = null)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<CartOperationResult<CartResponse>> GetAsync(Guid? customerId, string? visitorToken, CancellationToken ct)
    {
        var cart = await FindCartAsync(customerId, visitorToken, ct);
        if (cart is null) return CartOperationResult<CartResponse>.Failure("CART_NOT_FOUND", "No cart exists for this session.");
        var notices = await RevalidateItemsAsync(cart, true, ct);
        await db.SaveChangesAsync(ct);
        return CartOperationResult<CartResponse>.Success(await ToResponseAsync(cart, notices, ct));
    }

    public async Task<CartOperationResult<CartResponse>> AddItemAsync(Guid? customerId, string? visitorToken,
        CartItemRequest request, CancellationToken ct)
    {
        if (!ValidateIdentity(customerId, visitorToken, out var identityError)) return CartOperationResult<CartResponse>.Failure("CART_IDENTITY_REQUIRED", identityError!);
        if (customerId.HasValue && !await db.Customers.AnyAsync(x => x.Id == customerId.Value, ct))
            return CartOperationResult<CartResponse>.Failure("CUSTOMER_NOT_FOUND", "Customer membership was not found for this store.");
        if (request.ProductId == Guid.Empty || request.BranchId == Guid.Empty || request.Quantity is < 1 or > 99 ||
            request.OptionValueIds is null || request.AddOnIds is null || request.OptionValueIds.Distinct().Count() != request.OptionValueIds.Count ||
            request.AddOnIds.Distinct().Count() != request.AddOnIds.Count)
            return CartOperationResult<CartResponse>.Failure("INVALID_CART_ITEM", "Product, branch, quantity, and distinct option/add-on selections are required.");

        var fulfilment = NormalizeFulfilment(request.FulfilmentType);
        if (fulfilment is null) return CartOperationResult<CartResponse>.Failure("INVALID_FULFILMENT_TYPE", "Fulfilment type must be pickup or delivery.");
        var cart = await FindCartAsync(customerId, visitorToken, ct);
        List<CartItem> existingItems = cart is null ? [] : await db.CartItems.Where(x => x.CartId == cart.Id).ToListAsync(ct);
        if (cart is not null && !ContextMatches(cart, request.BranchId, fulfilment, request.DeliveryZoneId, request.DeliveryAddress))
            return CartOperationResult<CartResponse>.Failure("CART_CONTEXT_CONFLICT", "Update the cart branch or fulfilment before adding an item with a different context.");
        var context = new CartContextRequest(request.BranchId, fulfilment, request.DeliveryZoneId, request.DeliveryAddress);
        var candidateProductIds = existingItems.Select(x => x.ProductId).Append(request.ProductId).Distinct().ToArray();
        var contextError = await ValidateContextAsync(context, candidateProductIds, ct);
        if (contextError is not null) return CartOperationResult<CartResponse>.Failure(contextError.Value.Code, contextError.Value.Message);

        var product = await db.Products.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.ProductId && x.IsActive, ct);
        if (product is null) return CartOperationResult<CartResponse>.Failure("PRODUCT_NOT_FOUND", "Active product not found.");
        if (!ValidCakeMessage(product, request.MessageOnCake) || !ValidReferenceImage(product, request.ReferenceImageUrl))
            return CartOperationResult<CartResponse>.Failure("INVALID_PRODUCT_CUSTOMIZATION", "The cake message or reference image is not allowed for this product.");
        var quote = await catalog.QuoteAsync(product.Slug,
            new StorePriceQuoteRequest(request.BranchId, request.OptionValueIds, request.AddOnIds), ct);
        if (!quote.IsSuccess) return CartOperationResult<CartResponse>.Failure(quote.ErrorCode!, quote.ErrorMessage!);

        if (cart is null)
        {
            cart = new Cart
            {
                CustomerId = customerId,
                VisitorTokenHash = customerId.HasValue ? null : CartTokenHash.Compute(visitorToken!),
                BranchId = request.BranchId,
                FulfilmentType = fulfilment,
                DeliveryZoneId = request.DeliveryZoneId,
                DeliveryAddress = fulfilment == "delivery" ? NormalizeAddress(request.DeliveryAddress) : null,
                ExpiresAtUtc = customerId.HasValue ? null : DateTime.UtcNow.AddDays(30)
            };
            db.Carts.Add(cart);
        }

        var matching = existingItems.FirstOrDefault(item => item.ProductId == product.Id &&
            SameIds(ReadIds(item.OptionValueIdsJson), request.OptionValueIds) && SameIds(ReadIds(item.AddOnIdsJson), request.AddOnIds) &&
            item.MessageOnCake == request.MessageOnCake && item.ReferenceImageUrl == request.ReferenceImageUrl);
        if (matching is not null)
        {
            if (matching.Quantity + request.Quantity > 99) return CartOperationResult<CartResponse>.Failure("CART_QUANTITY_LIMIT", "A cart item cannot exceed 99 units.");
            matching.Quantity += request.Quantity;
            matching.UnitPrice = quote.Value!.Total;
            matching.LineTotal = matching.UnitPrice * matching.Quantity;
            matching.IsAvailable = true;
            matching.ProductNameSnapshot = product.Name;
            matching.ProductSlugSnapshot = product.Slug;
        }
        else
        {
            db.CartItems.Add(new CartItem
            {
                CartId = cart.Id, ProductId = product.Id, ProductNameSnapshot = product.Name, ProductSlugSnapshot = product.Slug,
                OptionValueIdsJson = SerializeIds(request.OptionValueIds), AddOnIdsJson = SerializeIds(request.AddOnIds),
                MessageOnCake = NormalizeMessage(request.MessageOnCake), ReferenceImageUrl = request.ReferenceImageUrl,
                Quantity = request.Quantity, UnitPrice = quote.Value!.Total, LineTotal = quote.Value.Total * request.Quantity, IsAvailable = true
            });
        }
        await db.SaveChangesAsync(ct);
        var notices = await RevalidateItemsAsync(cart, true, ct);
        await db.SaveChangesAsync(ct);
        return CartOperationResult<CartResponse>.Success(await ToResponseAsync(cart, notices, ct));
    }

    public async Task<CartOperationResult<CartResponse>> UpdateContextAsync(Guid? customerId, string? visitorToken,
        CartContextRequest request, CancellationToken ct)
    {
        var cart = await FindCartAsync(customerId, visitorToken, ct);
        if (cart is null) return CartOperationResult<CartResponse>.Failure("CART_NOT_FOUND", "No cart exists for this session.");
        var fulfilment = NormalizeFulfilment(request.FulfilmentType);
        if (fulfilment is null) return CartOperationResult<CartResponse>.Failure("INVALID_FULFILMENT_TYPE", "Fulfilment type must be pickup or delivery.");
        var items = await db.CartItems.Where(x => x.CartId == cart.Id).ToListAsync(ct);
        var error = await ValidateContextAsync(request with { FulfilmentType = fulfilment }, items.Select(x => x.ProductId).Distinct().ToArray(), ct);
        if (error is not null) return CartOperationResult<CartResponse>.Failure(error.Value.Code, error.Value.Message);

        var notices = new List<CartNotice>();
        if (cart.BranchId != request.BranchId)
            notices.Add(new("BRANCH_CHANGED", "The selected branch changed; item prices and availability were rechecked."));
        if (!string.Equals(cart.FulfilmentType, fulfilment, StringComparison.Ordinal))
            notices.Add(new("FULFILMENT_CHANGED", "The fulfilment type changed; delivery details and item availability were rechecked."));
        cart.BranchId = request.BranchId;
        cart.FulfilmentType = fulfilment;
        cart.DeliveryZoneId = request.DeliveryZoneId;
        cart.DeliveryAddress = fulfilment == "delivery" ? NormalizeAddress(request.DeliveryAddress) : null;
        notices.AddRange(await RevalidateItemsAsync(cart, true, ct));
        await db.SaveChangesAsync(ct);
        return CartOperationResult<CartResponse>.Success(await ToResponseAsync(cart, notices, ct));
    }

    public async Task<CartOperationResult<CartResponse>> UpdateItemAsync(Guid? customerId, string? visitorToken, Guid itemId,
        CartItemUpdateRequest request, CancellationToken ct)
    {
        var cart = await FindCartAsync(customerId, visitorToken, ct);
        if (cart is null) return CartOperationResult<CartResponse>.Failure("CART_NOT_FOUND", "No cart exists for this session.");
        var item = await db.CartItems.SingleOrDefaultAsync(x => x.Id == itemId && x.CartId == cart.Id, ct);
        if (item is null) return CartOperationResult<CartResponse>.Failure("CART_ITEM_NOT_FOUND", "Cart item not found.");
        if (request.Quantity is < 1 or > 99 || request.OptionValueIds is null || request.AddOnIds is null ||
            request.OptionValueIds.Distinct().Count() != request.OptionValueIds.Count || request.AddOnIds.Distinct().Count() != request.AddOnIds.Count)
            return CartOperationResult<CartResponse>.Failure("INVALID_CART_ITEM", "Quantity must be from 1 to 99 and option/add-on selections must be distinct.");
        var product = await db.Products.AsNoTracking().SingleOrDefaultAsync(x => x.Id == item.ProductId && x.IsActive, ct);
        if (product is null) return CartOperationResult<CartResponse>.Failure("PRODUCT_NOT_FOUND", "Active product not found.");
        if (!ValidCakeMessage(product, request.MessageOnCake) || !ValidReferenceImage(product, request.ReferenceImageUrl))
            return CartOperationResult<CartResponse>.Failure("INVALID_PRODUCT_CUSTOMIZATION", "The cake message or reference image is not allowed for this product.");
        var quote = await catalog.QuoteAsync(product.Slug,
            new StorePriceQuoteRequest(cart.BranchId, request.OptionValueIds, request.AddOnIds), ct);
        if (!quote.IsSuccess) return CartOperationResult<CartResponse>.Failure(quote.ErrorCode!, quote.ErrorMessage!);
        var notices = new List<CartNotice>();
        if (item.UnitPrice != quote.Value!.Total)
            notices.Add(new("PRICE_CHANGED", "The item price was revalidated.", item.Id, item.UnitPrice, quote.Value.Total));
        item.OptionValueIdsJson = SerializeIds(request.OptionValueIds);
        item.AddOnIdsJson = SerializeIds(request.AddOnIds);
        item.MessageOnCake = NormalizeMessage(request.MessageOnCake);
        item.ReferenceImageUrl = request.ReferenceImageUrl;
        item.Quantity = request.Quantity;
        item.UnitPrice = quote.Value.Total;
        item.LineTotal = item.UnitPrice * item.Quantity;
        item.ProductNameSnapshot = product.Name;
        item.ProductSlugSnapshot = product.Slug;
        item.IsAvailable = true;
        await RevalidateCouponAsync(cart, ct, notices);
        await db.SaveChangesAsync(ct);
        return CartOperationResult<CartResponse>.Success(await ToResponseAsync(cart, notices, ct));
    }

    public async Task<CartOperationResult<CartResponse>> RemoveItemAsync(Guid? customerId, string? visitorToken, Guid itemId, CancellationToken ct)
    {
        var cart = await FindCartAsync(customerId, visitorToken, ct);
        if (cart is null) return CartOperationResult<CartResponse>.Failure("CART_NOT_FOUND", "No cart exists for this session.");
        var item = await db.CartItems.SingleOrDefaultAsync(x => x.Id == itemId && x.CartId == cart.Id, ct);
        if (item is null) return CartOperationResult<CartResponse>.Failure("CART_ITEM_NOT_FOUND", "Cart item not found.");
        db.CartItems.Remove(item);
        var notices = new List<CartNotice>();
        await RevalidateCouponAsync(cart, ct, notices);
        await db.SaveChangesAsync(ct);
        return CartOperationResult<CartResponse>.Success(await ToResponseAsync(cart, notices, ct));
    }

    public async Task<CartOperationResult<CartResponse>> ClearAsync(Guid? customerId, string? visitorToken, CancellationToken ct)
    {
        var cart = await FindCartAsync(customerId, visitorToken, ct);
        if (cart is null) return CartOperationResult<CartResponse>.Failure("CART_NOT_FOUND", "No cart exists for this session.");
        var items = await db.CartItems.Where(x => x.CartId == cart.Id).ToListAsync(ct);
        db.CartItems.RemoveRange(items);
        cart.CouponId = null; cart.CouponCode = null; cart.CouponBannerText = null; cart.DiscountTotal = 0m; cart.FreeDelivery = false;
        await db.SaveChangesAsync(ct);
        return CartOperationResult<CartResponse>.Success(await ToResponseAsync(cart, [], ct));
    }

    public async Task<CartOperationResult<CartResponse>> ApplyCouponAsync(Guid? customerId, string? visitorToken, string code, CancellationToken ct)
    {
        var cart = await FindCartAsync(customerId, visitorToken, ct);
        if (cart is null) return CartOperationResult<CartResponse>.Failure("CART_NOT_FOUND", "No cart exists for this session.");
        if (promotions is null) return CartOperationResult<CartResponse>.Failure("PROMOTIONS_UNAVAILABLE", "Coupons are temporarily unavailable.");
        var notices = await RevalidateItemsAsync(cart, true, ct);
        var result = await EvaluateCouponAsync(cart, code, ct);
        if (!result.IsValid) return CartOperationResult<CartResponse>.Failure(result.Code ?? "COUPON_INVALID", result.Message ?? "Coupon is invalid.");
        var coupon = await db.Coupons.SingleAsync(x => x.Code == result.Code, ct);
        cart.CouponId = coupon.Id; cart.CouponCode = coupon.Code; cart.CouponBannerText = coupon.BannerText; cart.DiscountTotal = result.DiscountAmount; cart.FreeDelivery = result.FreeDelivery;
        cart.CouponAutoApplySuppressed = false;
        notices.Add(new("COUPON_APPLIED", $"Coupon {coupon.Code} was applied."));
        await db.SaveChangesAsync(ct);
        return CartOperationResult<CartResponse>.Success(await ToResponseAsync(cart, notices, ct));
    }

    public async Task<CartOperationResult<CartResponse>> RemoveCouponAsync(Guid? customerId, string? visitorToken, CancellationToken ct)
    {
        var cart = await FindCartAsync(customerId, visitorToken, ct);
        if (cart is null) return CartOperationResult<CartResponse>.Failure("CART_NOT_FOUND", "No cart exists for this session.");
        cart.CouponId = null; cart.CouponCode = null; cart.CouponBannerText = null; cart.DiscountTotal = 0m; cart.FreeDelivery = false; cart.CouponAutoApplySuppressed = true;
        await db.SaveChangesAsync(ct);
        return CartOperationResult<CartResponse>.Success(await ToResponseAsync(cart, [new("COUPON_REMOVED", "Coupon removed from your cart.")], ct));
    }

    public async Task<CartOperationResult<CartResponse>> MergeAsync(Guid customerId, string? visitorToken, string? keepCart, CancellationToken ct)
    {
        if (!await db.Customers.AnyAsync(x => x.Id == customerId, ct))
            return CartOperationResult<CartResponse>.Failure("CUSTOMER_NOT_FOUND", "Customer membership was not found for this store.");
        if (string.IsNullOrWhiteSpace(visitorToken)) return CartOperationResult<CartResponse>.Failure("VISITOR_CART_NOT_FOUND", "Visitor cart token is missing.");
        var hash = CartTokenHash.Compute(visitorToken);
        var visitor = await db.Carts.SingleOrDefaultAsync(x => x.VisitorTokenHash == hash && x.CustomerId == null, ct);
        var customer = await db.Carts.SingleOrDefaultAsync(x => x.CustomerId == customerId, ct);
        if (visitor is null)
        {
            if (customer is null) return CartOperationResult<CartResponse>.Failure("CART_NOT_FOUND", "No visitor or customer cart exists.");
            return CartOperationResult<CartResponse>.Success(await ToResponseAsync(customer, [], ct));
        }
        if (visitor.ExpiresAtUtc <= DateTime.UtcNow)
            return CartOperationResult<CartResponse>.Failure("VISITOR_CART_EXPIRED", "The visitor cart has expired.");
        if (customer is null)
        {
            visitor.CustomerId = customerId;
            visitor.VisitorTokenHash = null;
            visitor.ExpiresAtUtc = null;
            var notices = await RevalidateItemsAsync(visitor, true, ct);
            await db.SaveChangesAsync(ct);
            return CartOperationResult<CartResponse>.Success(await ToResponseAsync(visitor, notices, ct));
        }

        var deliveryContextConflicts = visitor.FulfilmentType == "delivery" && customer.FulfilmentType == "delivery" &&
            (visitor.DeliveryZoneId != customer.DeliveryZoneId || !string.Equals(visitor.DeliveryAddress, customer.DeliveryAddress, StringComparison.OrdinalIgnoreCase));
        if (visitor.BranchId != customer.BranchId || visitor.FulfilmentType != customer.FulfilmentType || deliveryContextConflicts)
        {
            if (keepCart is null)
                return new(null, Conflict: new("CART_MERGE_CONFLICT", "Visitor and customer carts use different branches, fulfilment types, or delivery details.",
                    ["visitor", "customer"], await ToResponseAsync(visitor, [], ct), await ToResponseAsync(customer, [], ct)));
            if (!string.Equals(keepCart, "visitor", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(keepCart, "customer", StringComparison.OrdinalIgnoreCase))
                return CartOperationResult<CartResponse>.Failure("INVALID_CART_CHOICE", "keepCart must be visitor or customer.");
            if (string.Equals(keepCart, "customer", StringComparison.OrdinalIgnoreCase))
            {
                await SoftDeleteCartAsync(visitor, ct);
                return CartOperationResult<CartResponse>.Success(await ToResponseAsync(customer, [new("VISITOR_CART_DISCARDED", "The customer cart was kept; the visitor cart was discarded.")], ct));
            }
            await SoftDeleteCartAsync(customer, ct);
            visitor.CustomerId = customerId;
            visitor.VisitorTokenHash = null;
            visitor.ExpiresAtUtc = null;
            var branchNotices = await RevalidateItemsAsync(visitor, true, ct);
            await db.SaveChangesAsync(ct);
            branchNotices.Insert(0, new("VISITOR_CART_KEPT", "The visitor cart was kept; the previous customer cart was discarded."));
            return CartOperationResult<CartResponse>.Success(await ToResponseAsync(visitor, branchNotices, ct));
        }

        var visitorItems = await db.CartItems.Where(x => x.CartId == visitor.Id).ToListAsync(ct);
        var customerItems = await db.CartItems.Where(x => x.CartId == customer.Id).ToListAsync(ct);
        var mergeNotices = new List<CartNotice>();
        if (string.IsNullOrWhiteSpace(customer.CouponCode) && !string.IsNullOrWhiteSpace(visitor.CouponCode))
        {
            customer.CouponId = visitor.CouponId; customer.CouponCode = visitor.CouponCode; customer.CouponBannerText = visitor.CouponBannerText;
            customer.DiscountTotal = visitor.DiscountTotal; customer.FreeDelivery = visitor.FreeDelivery; customer.CouponAutoApplySuppressed = false;
        }
        else if (!string.IsNullOrWhiteSpace(visitor.CouponCode) && !string.Equals(visitor.CouponCode, customer.CouponCode, StringComparison.OrdinalIgnoreCase))
            mergeNotices.Add(new("VISITOR_COUPON_NOT_KEPT", "The signed-in cart coupon was kept; the visitor coupon was not transferred."));
        foreach (var guestItem in visitorItems)
        {
            var matching = customerItems.FirstOrDefault(x => SameConfiguration(x, guestItem));
            if (matching is not null)
            {
                var mergedQuantity = matching.Quantity + guestItem.Quantity;
                if (mergedQuantity > 99)
                    mergeNotices.Add(new("QUANTITY_CAPPED", "A merged item quantity was capped at 99.", matching.Id));
                matching.Quantity = Math.Min(99, mergedQuantity);
            }
            else
            {
                db.CartItems.Add(new CartItem
                {
                    CartId = customer.Id, ProductId = guestItem.ProductId,
                    ProductNameSnapshot = guestItem.ProductNameSnapshot, ProductSlugSnapshot = guestItem.ProductSlugSnapshot,
                    OptionValueIdsJson = guestItem.OptionValueIdsJson, AddOnIdsJson = guestItem.AddOnIdsJson,
                    MessageOnCake = guestItem.MessageOnCake, ReferenceImageUrl = guestItem.ReferenceImageUrl,
                    Quantity = guestItem.Quantity, UnitPrice = guestItem.UnitPrice, LineTotal = guestItem.LineTotal,
                    IsAvailable = guestItem.IsAvailable
                });
            }
        }
        await SoftDeleteCartAsync(visitor, ct);
        mergeNotices.AddRange(await RevalidateItemsAsync(customer, true, ct));
        await db.SaveChangesAsync(ct);
        return CartOperationResult<CartResponse>.Success(await ToResponseAsync(customer, mergeNotices, ct));
    }

    private async Task<Cart?> FindCartAsync(Guid? customerId, string? visitorToken, CancellationToken ct)
    {
        if (customerId.HasValue)
        {
            if (!await db.Customers.AnyAsync(x => x.Id == customerId.Value, ct)) return null;
            return await db.Carts.SingleOrDefaultAsync(x => x.CustomerId == customerId, ct);
        }
        if (string.IsNullOrWhiteSpace(visitorToken)) return null;
        var hash = CartTokenHash.Compute(visitorToken);
        return await db.Carts.SingleOrDefaultAsync(x => x.CustomerId == null && x.VisitorTokenHash == hash &&
            (x.ExpiresAtUtc == null || x.ExpiresAtUtc > DateTime.UtcNow), ct);
    }

    private async Task<(string Code, string Message)?> ValidateContextAsync(CartContextRequest request, IReadOnlyCollection<Guid> productIds, CancellationToken ct)
    {
        if (request.BranchId == Guid.Empty) return ("BRANCH_REQUIRED", "Choose a branch for this cart.");
        var fulfilment = NormalizeFulfilment(request.FulfilmentType);
        if (fulfilment is null) return ("INVALID_FULFILMENT_TYPE", "Fulfilment type must be pickup or delivery.");
        if (fulfilment == "delivery" && (!request.DeliveryZoneId.HasValue || string.IsNullOrWhiteSpace(request.DeliveryAddress)))
            return ("DELIVERY_DETAILS_REQUIRED", "Delivery requires an address and delivery zone.");
        if (fulfilment == "pickup" && request.DeliveryZoneId.HasValue)
            return ("INVALID_DELIVERY_DETAILS", "Pickup carts cannot include a delivery zone.");
        if (fulfilment == "pickup" && !string.IsNullOrWhiteSpace(request.DeliveryAddress))
            return ("INVALID_DELIVERY_DETAILS", "Pickup carts cannot include a delivery address.");
        var branchIds = await branches.GetOptionsAsync(new StoreBranchOptionsQuery(fulfilment,
            string.Join(',', productIds), request.DeliveryZoneId, Address: request.DeliveryAddress), ct);
        if (!branchIds.Any(x => x.Id == request.BranchId))
            return ("BRANCH_UNAVAILABLE", "The branch does not support this fulfilment, delivery zone, or every product in the cart.");
        return null;
    }

    private async Task<List<CartNotice>> RevalidateItemsAsync(Cart cart, bool notifyPriceChanges, CancellationToken ct)
    {
        var notices = new List<CartNotice>();
        var items = await db.CartItems.Where(x => x.CartId == cart.Id).ToListAsync(ct);
        foreach (var item in items)
        {
            var product = await db.Products.AsNoTracking().SingleOrDefaultAsync(x => x.Id == item.ProductId && x.IsActive, ct);
            if (product is null)
            {
                item.IsAvailable = false;
                notices.Add(new("ITEM_UNAVAILABLE", $"{item.ProductNameSnapshot} is no longer available.", item.Id));
                continue;
            }
            var quote = await catalog.QuoteAsync(product.Slug,
                new StorePriceQuoteRequest(cart.BranchId, ReadIds(item.OptionValueIdsJson), ReadIds(item.AddOnIdsJson)), ct);
            if (!quote.IsSuccess)
            {
                item.IsAvailable = false;
                notices.Add(new("ITEM_UNAVAILABLE", quote.ErrorMessage ?? "This item is no longer available at the selected branch.", item.Id));
                continue;
            }
            if (notifyPriceChanges && item.UnitPrice != quote.Value!.Total)
                notices.Add(new("PRICE_CHANGED", $"The price for {product.Name} changed and was updated.", item.Id, item.UnitPrice, quote.Value.Total));
            item.ProductNameSnapshot = product.Name;
            item.ProductSlugSnapshot = product.Slug;
            item.UnitPrice = quote.Value!.Total;
            item.LineTotal = item.UnitPrice * item.Quantity;
            item.IsAvailable = true;
        }
        await RevalidateCouponAsync(cart, ct, notices);
        return notices;
    }

    private async Task RevalidateCouponAsync(Cart cart, CancellationToken ct, List<CartNotice>? notices = null)
    {
        if (promotions is null) return;
        if (string.IsNullOrWhiteSpace(cart.CouponCode))
        {
            if (cart.CouponAutoApplySuppressed) return;
            var lines = await db.CartItems.AsNoTracking().Where(x => x.CartId == cart.Id && x.IsAvailable)
                .Select(x => new CouponCartLine(x.ProductId, x.LineTotal)).ToListAsync(ct);
            if (lines.Count == 0) return;
            var subtotal = lines.Sum(x => x.LineTotal);
            var deliveryFee = cart.FulfilmentType == "delivery" && cart.DeliveryZoneId.HasValue
                ? await db.DeliveryZones.Where(x => x.Id == cart.DeliveryZoneId.Value).Select(x => x.Fee).FirstOrDefaultAsync(ct) : 0m;
            var candidates = await db.Coupons.AsNoTracking().Where(x => x.IsActive && x.IsAutoApply && x.StartsAtUtc <= DateTime.UtcNow && x.EndsAtUtc > DateTime.UtcNow)
                .OrderBy(x => x.Code).ToListAsync(ct);
            Coupon? best = null; CouponValidationResponse? bestResult = null;
            foreach (var candidate in candidates)
            {
                var evaluated = await promotions.EvaluateAsync(candidate.Code, candidate.Id, cart.CustomerId, cart.BranchId,
                    cart.FulfilmentType, subtotal, deliveryFee, lines, ct);
                if (evaluated.IsValid && (bestResult is null || evaluated.DiscountAmount > bestResult.DiscountAmount))
                { best = candidate; bestResult = evaluated; }
            }
            if (best is not null && bestResult is not null)
            {
                cart.CouponId = best.Id; cart.CouponCode = best.Code; cart.CouponBannerText = best.BannerText; cart.DiscountTotal = bestResult.DiscountAmount; cart.FreeDelivery = bestResult.FreeDelivery;
                notices?.Add(new("AUTO_COUPON_APPLIED", $"Offer {best.Code} was automatically applied."));
            }
            return;
        }
        var result = await EvaluateCouponAsync(cart, cart.CouponCode, ct);
        if (!result.IsValid)
        {
            cart.CouponId = null; cart.CouponCode = null; cart.CouponBannerText = null; cart.DiscountTotal = 0m; cart.FreeDelivery = false;
            notices?.Add(new("COUPON_REMOVED", result.Message ?? "The coupon no longer applies."));
            return;
        }
        cart.CouponCode = result.Code; cart.CouponBannerText = result.BannerText; cart.DiscountTotal = result.DiscountAmount; cart.FreeDelivery = result.FreeDelivery;
    }

    private async Task<CouponValidationResponse> EvaluateCouponAsync(Cart cart, string? code, CancellationToken ct)
    {
        if (promotions is null) return new(false, "PROMOTIONS_UNAVAILABLE", "Coupons are unavailable.", 0m, false);
        var lines = await db.CartItems.AsNoTracking().Where(x => x.CartId == cart.Id && x.IsAvailable)
            .Select(x => new CouponCartLine(x.ProductId, x.LineTotal)).ToListAsync(ct);
        var subtotal = lines.Sum(x => x.LineTotal);
        var deliveryFee = cart.FulfilmentType == "delivery" && cart.DeliveryZoneId.HasValue
            ? await db.DeliveryZones.Where(x => x.Id == cart.DeliveryZoneId.Value).Select(x => x.Fee).FirstOrDefaultAsync(ct) : 0m;
        return await promotions.EvaluateAsync(code, null, cart.CustomerId, cart.BranchId, cart.FulfilmentType, subtotal, deliveryFee, lines, ct);
    }

    private async Task<CartResponse> ToResponseAsync(Cart cart, IReadOnlyList<CartNotice> notices, CancellationToken ct)
    {
        var items = await db.CartItems.AsNoTracking().Where(x => x.CartId == cart.Id).OrderBy(x => x.CreatedAt).ToListAsync(ct);
        var responses = items.Select(x => new CartItemResponse(x.Id, x.ProductId, x.ProductNameSnapshot, x.ProductSlugSnapshot,
            ReadIds(x.OptionValueIdsJson), ReadIds(x.AddOnIdsJson), x.MessageOnCake, x.ReferenceImageUrl, x.Quantity,
            x.UnitPrice, x.LineTotal, x.IsAvailable)).ToArray();
        return new(cart.Id, cart.BranchId, cart.FulfilmentType, cart.DeliveryZoneId, cart.DeliveryAddress,
            responses, responses.Where(x => x.IsAvailable).Sum(x => x.LineTotal), notices,
            cart.CouponCode, cart.DiscountTotal, cart.FreeDelivery, cart.CouponBannerText);
    }

    private async Task SoftDeleteCartAsync(Cart cart, CancellationToken ct)
    {
        var items = await db.CartItems.Where(x => x.CartId == cart.Id).ToListAsync(ct);
        db.CartItems.RemoveRange(items);
        db.Carts.Remove(cart);
        await db.SaveChangesAsync(ct);
    }

    private static bool SameConfiguration(CartItem first, CartItem second) => first.ProductId == second.ProductId &&
        SameIds(ReadIds(first.OptionValueIdsJson), ReadIds(second.OptionValueIdsJson)) &&
        SameIds(ReadIds(first.AddOnIdsJson), ReadIds(second.AddOnIdsJson)) && first.MessageOnCake == second.MessageOnCake &&
        first.ReferenceImageUrl == second.ReferenceImageUrl;
    private static bool SameIds(IEnumerable<Guid> first, IEnumerable<Guid> second) => first.Order().SequenceEqual(second.Order());
    private static string SerializeIds(IEnumerable<Guid> ids) => JsonSerializer.Serialize(ids.Distinct().Order().ToArray(), JsonOptions);
    private static Guid[] ReadIds(string json) => JsonSerializer.Deserialize<Guid[]>(json, JsonOptions) ?? [];
    private static string? NormalizeFulfilment(string? value) => value?.Trim().ToLowerInvariant() switch { "pickup" => "pickup", "delivery" => "delivery", _ => null };
    private static string? NormalizeAddress(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static string? NormalizeMessage(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static bool ValidCakeMessage(Product product, string? message) =>
        string.IsNullOrWhiteSpace(message) || (product.AllowCustomMessage && message.Trim().Length <= Math.Min(product.MaxMessageLength, 500));
    private static bool ValidReferenceImage(Product product, string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return true;
        if (!product.AllowReferenceImage || value.Length > 2048) return false;
        return Uri.TryCreate(value, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) ||
            value.StartsWith("/uploads/", StringComparison.Ordinal);
    }
    private static bool ContextMatches(Cart cart, Guid branchId, string fulfilment, Guid? zoneId, string? address) =>
        cart.BranchId == branchId && cart.FulfilmentType == fulfilment && cart.DeliveryZoneId == zoneId &&
        string.Equals(cart.DeliveryAddress, NormalizeAddress(address), StringComparison.OrdinalIgnoreCase);
    private static bool ValidateIdentity(Guid? customerId, string? visitorToken, out string? error)
    {
        error = null;
        if (customerId.HasValue) return true;
        if (!string.IsNullOrWhiteSpace(visitorToken) && visitorToken.Length is >= 32 and <= 256) return true;
        error = "A valid customer session or visitor cart token is required.";
        return false;
    }
}
