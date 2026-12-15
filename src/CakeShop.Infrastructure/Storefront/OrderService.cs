using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CakeShop.Application.Storefront;
using CakeShop.Application.Promotions;
using CakeShop.Application.Abstractions;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Data;
using CakeShop.Infrastructure.Promotions;
using CakeShop.Infrastructure.Plans;

namespace CakeShop.Infrastructure.Storefront;

public sealed class OrderService(AppDbContext db, CartService carts, StorefrontCatalogService catalog,
    StorefrontBranchService branches, AvailabilityService availability, IConfiguration configuration, INotificationQueue? notifications = null,
    BranchScope? branchScope = null, PromotionService? promotions = null, FeatureFlagService? featureFlags = null)
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Locks = new();
    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> CouponLocks = new();
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public Task<OrderServiceResult<OrderCreationResponse>> CheckoutAsync(Guid? customerId, string? visitorToken,
        string idempotencyKey, CheckoutRequest request, CancellationToken ct) =>
        CheckoutCoreAsync(customerId, customerId, visitorToken, false, "Web", idempotencyKey, request, ct);

    public Task<OrderServiceResult<OrderCreationResponse>> CheckoutAssistedAsync(Guid customerId, string visitorToken,
        string channel, string idempotencyKey, CheckoutRequest request, CancellationToken ct) =>
        CheckoutCoreAsync(customerId, null, visitorToken, true, channel, idempotencyKey, request, ct);

    private async Task<OrderServiceResult<OrderCreationResponse>> CheckoutCoreAsync(Guid? customerId, Guid? cartCustomerId,
        string? visitorToken, bool assisted, string channel, string idempotencyKey, CheckoutRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > 128)
            return OrderServiceResult<OrderCreationResponse>.Failure("IDEMPOTENCY_KEY_REQUIRED", "A valid Idempotency-Key header is required.");
        if (request.TimeSlotId == Guid.Empty || request.RequestedDate < DateOnly.FromDateTime(DateTime.UtcNow) ||
            request.RecipientName?.Length > 200 || request.RecipientPhone?.Length > 40 || request.GiftMessage?.Length > 500 || request.Notes?.Length > 2000)
            return OrderServiceResult<OrderCreationResponse>.Failure("INVALID_CHECKOUT", "Checkout details are invalid.");
        if (!assisted && !customerId.HasValue && !await GuestCheckoutEnabledAsync(ct))
            return OrderServiceResult<OrderCreationResponse>.Failure("LOGIN_REQUIRED", "Sign in before placing an order.");
        if (!customerId.HasValue && string.IsNullOrWhiteSpace(visitorToken))
            return OrderServiceResult<OrderCreationResponse>.Failure("CART_NOT_FOUND", "A cart session is required.");

        var tenantId = db.CurrentTenantId;
        if (!tenantId.HasValue) return OrderServiceResult<OrderCreationResponse>.Failure("TENANT_REQUIRED", "A store tenant is required.");
        var scope = customerId.HasValue ? $"customer:{customerId}" : $"visitor:{CartTokenHash.Compute(visitorToken!)}";
        var scopeHash = Hash(scope);
        var requestHash = Hash(JsonSerializer.Serialize(request, JsonOptions));
        var lockKey = $"{tenantId}:{scopeHash}:{idempotencyKey}";
        var gate = Locks.GetOrAdd(lockKey, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        SemaphoreSlim? couponGate = null;
        try
        {
            var existing = await db.Orders.SingleOrDefaultAsync(x => x.IdempotencyScopeHash == scopeHash && x.IdempotencyKey == idempotencyKey, ct);
            if (existing is not null)
                return existing.CheckoutRequestHash == requestHash
                    ? OrderServiceResult<OrderCreationResponse>.Success(await ToResponseAsync(existing, ct))
                    : OrderServiceResult<OrderCreationResponse>.Failure("IDEMPOTENCY_CONFLICT", "This Idempotency-Key was already used with different checkout details.");

            await using var transaction = db.Database.IsRelational()
                ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
            var cartResult = await carts.GetAsync(cartCustomerId, visitorToken, ct);
            if (!cartResult.IsSuccess) return OrderServiceResult<OrderCreationResponse>.Failure(cartResult.ErrorCode!, cartResult.ErrorMessage!);
            var cartResponse = cartResult.Value!;
            if (cartResponse.Notices.Any(x => x.Code == "COUPON_REMOVED"))
                return OrderServiceResult<OrderCreationResponse>.Failure("COUPON_INVALID", cartResponse.Notices.First(x => x.Code == "COUPON_REMOVED").Message);
            if (cartResponse.Items.Count == 0) return OrderServiceResult<OrderCreationResponse>.Failure("CART_EMPTY", "Add at least one item before checkout.");
            var cart = await db.Carts.SingleOrDefaultAsync(x => x.Id == cartResponse.Id, ct);
            if (cart is null) return OrderServiceResult<OrderCreationResponse>.Failure("CART_NOT_FOUND", "The cart no longer exists.");
            if (cart.CouponId is Guid couponId)
            {
                couponGate = CouponLocks.GetOrAdd(couponId, _ => new SemaphoreSlim(1, 1));
                await couponGate.WaitAsync(ct);
            }
            if (cartResponse.Items.Any(x => !x.IsAvailable)) return OrderServiceResult<OrderCreationResponse>.Failure("CART_ITEM_UNAVAILABLE", "One or more cart items are no longer available.");
            var lines = await db.CartItems.Where(x => x.CartId == cart.Id).OrderBy(x => x.CreatedAt).ToListAsync(ct);
            var productIds = lines.Select(x => x.ProductId).Distinct().ToArray();
            var branchOptions = await branches.GetOptionsAsync(new StoreBranchOptionsQuery(cart.FulfilmentType,
                string.Join(',', productIds), cart.DeliveryZoneId, null, null, cart.DeliveryAddress), ct);
            if (!branchOptions.Any(x => x.Id == cart.BranchId))
                return OrderServiceResult<OrderCreationResponse>.Failure("BRANCH_UNAVAILABLE", "The selected branch cannot fulfil this order.");
            var slot = await db.TimeSlots.SingleOrDefaultAsync(x => x.Id == request.TimeSlotId && x.BranchId == cart.BranchId && x.IsActive, ct);
            if (slot is null) return OrderServiceResult<OrderCreationResponse>.Failure("TIME_SLOT_UNAVAILABLE", "The selected time slot is unavailable.");

            var quotes = new Dictionary<Guid, CakeShop.Application.Common.Result<StorePriceQuote>>();
            foreach (var line in lines)
            {
                var quote = await catalog.QuoteAsync(line.ProductSlugSnapshot, new(cart.BranchId,
                    DeserializeIds(line.OptionValueIdsJson), DeserializeIds(line.AddOnIdsJson)), ct);
                if (!quote.IsSuccess) return OrderServiceResult<OrderCreationResponse>.Failure(quote.ErrorCode!, quote.ErrorMessage!);
                quotes[line.Id] = quote;
            }
            var subtotal = lines.Sum(x => quotes[x.Id].Value!.Total * x.Quantity);
            var deliveryFee = 0m;
            DeliveryZone? zone = null;
            if (cart.FulfilmentType == "delivery")
            {
                zone = await branches.MatchZoneAsync(cart.DeliveryZoneId, cart.DeliveryAddress, ct);
                if (zone is null || !await db.BranchDeliveryZones.AnyAsync(x => x.BranchId == cart.BranchId && x.DeliveryZoneId == zone.Id, ct))
                    return OrderServiceResult<OrderCreationResponse>.Failure("DELIVERY_ZONE_UNAVAILABLE", "The delivery address is outside this branch's service area.");
                if (zone.MinOrder.HasValue && subtotal < zone.MinOrder.Value)
                    return OrderServiceResult<OrderCreationResponse>.Failure("DELIVERY_MINIMUM_NOT_MET", "The cart does not meet the delivery minimum.");
                deliveryFee = zone.FreeAbove.HasValue && subtotal >= zone.FreeAbove.Value ? 0m : zone.Fee;
            }
            var couponResult = new CouponValidationResponse(true, null, null, 0m, false);
            Coupon? appliedCoupon = null;
            if (!string.IsNullOrWhiteSpace(cart.CouponCode))
            {
                if (promotions is null) return OrderServiceResult<OrderCreationResponse>.Failure("PROMOTIONS_UNAVAILABLE", "Coupon validation is unavailable.");
                var couponLines = lines.Select(line => new CouponCartLine(line.ProductId, quotes[line.Id].Value!.Total * line.Quantity)).ToArray();
                couponResult = await promotions.EvaluateAsync(cart.CouponCode, cart.CouponId, customerId, cart.BranchId,
                    cart.FulfilmentType, subtotal, deliveryFee, couponLines, ct);
                if (!couponResult.IsValid) return OrderServiceResult<OrderCreationResponse>.Failure("COUPON_INVALID", couponResult.Message ?? "The coupon is no longer valid.");
                appliedCoupon = await db.Coupons.SingleOrDefaultAsync(x => x.Id == cart.CouponId, ct);
                if (appliedCoupon is null) return OrderServiceResult<OrderCreationResponse>.Failure("COUPON_NOT_FOUND", "The applied coupon no longer exists.");
            }
            var discountTotal = couponResult.DiscountAmount;
            if (couponResult.FreeDelivery) deliveryFee = 0m;
            var discountedSubtotal = Math.Max(0m, subtotal - (couponResult.FreeDelivery ? 0m : discountTotal));
            var (tax, grandTotal) = await CalculateTaxAsync(discountedSubtotal, deliveryFee, ct);
            var tenantDeposit = await db.TenantSettings.Where(x => x.Key == "DefaultDepositPercent").Select(x => x.Value).FirstOrDefaultAsync(ct);
            var defaultDepositPercent = decimal.TryParse(tenantDeposit, System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture, out var configuredDeposit) && configuredDeposit is >= 0 and <= 100
                ? configuredDeposit : (decimal?)null;
            var productsForDeposit = await db.Products.AsNoTracking().Where(x => productIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.MinimumDepositPercent, ct);
            var minimumDeposit = lines.Sum(line => line.LineTotal * (productsForDeposit[line.ProductId] ?? defaultDepositPercent ?? 100m) / 100m);
            minimumDeposit = decimal.Round(minimumDeposit + (subtotal == 0m ? 0m : (grandTotal - subtotal) * (minimumDeposit / subtotal)), 2);
            var expiresAt = DateTime.UtcNow.AddMinutes(Math.Clamp(configuration.GetValue<int?>("Availability:ReservationMinutes") ?? 15, 1, 120));
            var tenant = await db.Tenants.AsNoTracking().SingleAsync(x => x.Id == tenantId, ct);
            var year = TenantYear(tenant);
            var order = new Order
            {
                IdempotencyKey = idempotencyKey, IdempotencyScopeHash = scopeHash, CheckoutRequestHash = requestHash,
                CustomerId = customerId, SourceCartId = cart.Id, BranchId = cart.BranchId, FulfilmentType = cart.FulfilmentType,
                DeliveryZoneId = zone?.Id, RequestedDate = request.RequestedDate, TimeSlotId = slot.Id,
                Status = OrderStatus.Draft, Channel = channel, Subtotal = subtotal, DiscountTotal = discountTotal,
                CouponId = appliedCoupon?.Id, CouponCodeSnapshot = appliedCoupon?.Code,
                DeliveryFee = deliveryFee, TaxTotal = tax, GrandTotal = grandTotal, MinimumDepositAmount = minimumDeposit,
                RecipientName = request.RecipientName?.Trim(), RecipientPhone = request.RecipientPhone?.Trim(),
                DeliveryAddressSnapshot = cart.FulfilmentType == "delivery" ? cart.DeliveryAddress : null,
                GiftMessage = request.GiftMessage?.Trim(), Notes = request.Notes?.Trim(), PaymentExpiresAtUtc = expiresAt
            };
            order.ApplyConfirmedPaymentTotal(0m);
            order.OrderNumber = await NextOrderNumberAsync(year, ct);
            db.Orders.Add(order);
            db.Invoices.Add(new Invoice { OrderId = order.Id, InvoiceNumber = "INV-" + order.OrderNumber,
                OrderNumberSnapshot = order.OrderNumber, Subtotal = order.Subtotal, DiscountTotal = order.DiscountTotal,
                CouponCodeSnapshot = order.CouponCodeSnapshot, DeliveryFee = order.DeliveryFee,
                TaxTotal = order.TaxTotal, GrandTotal = order.GrandTotal, Currency = tenant.Currency.ToUpperInvariant(),
                IssuedAtUtc = DateTime.UtcNow });
            AddHistory(order, null, OrderStatus.Draft, "Checkout created", customerId);
            foreach (var line in lines)
            {
                var quote = quotes[line.Id].Value!;
                var product = await db.Products.AsNoTracking().SingleAsync(x => x.Id == line.ProductId, ct);
                var item = new OrderItem { OrderId = order.Id, ProductId = line.ProductId, ProductNameSnapshot = product.Name,
                    ProductSlugSnapshot = product.Slug, Quantity = line.Quantity, UnitPriceSnapshot = quote.Total,
                    LineTotalSnapshot = quote.Total * line.Quantity,
                    DepositPercentSnapshot = productsForDeposit[line.ProductId] ?? defaultDepositPercent ?? 100m,
                    MessageOnCake = line.MessageOnCake };
                db.OrderItems.Add(item);
                var optionIds = DeserializeIds(line.OptionValueIdsJson);
                var optionRows = await db.OptionValues.AsNoTracking().Where(x => optionIds.Contains(x.Id))
                    .Join(db.OptionGroups.AsNoTracking(), v => v.OptionGroupId, g => g.Id, (v, g) => new { v, g }).ToListAsync(ct);
                foreach (var selected in optionRows)
                    db.OrderItemOptions.Add(new OrderItemOption { OrderItemId = item.Id, OptionValueId = selected.v.Id,
                        GroupNameSnapshot = selected.g.Name, ValueNameSnapshot = selected.v.Label, KindSnapshot = selected.g.Kind.ToString(),
                        PriceAdjustmentSnapshot = selected.v.AbsolutePrice ?? selected.v.PriceDelta ?? 0m,
                        ProductionUnitsDeltaSnapshot = selected.v.ProductionUnitsDelta });
                var addonIds = DeserializeIds(line.AddOnIdsJson);
                var addonRows = await db.ProductAddOns.Where(x => x.ProductId == line.ProductId && addonIds.Contains(x.AddOnId))
                    .Join(db.AddOns, link => link.AddOnId, addon => addon.Id,
                        (link, addon) => new { addon.Id, addon.Name, Price = link.PriceOverride ?? addon.Price }).ToListAsync(ct);
                foreach (var addon in addonRows)
                    db.OrderItemAddOns.Add(new OrderItemAddOn { OrderItemId = item.Id, AddOnId = addon.Id, NameSnapshot = addon.Name, UnitPriceSnapshot = addon.Price });
                if (!string.IsNullOrWhiteSpace(line.ReferenceImageUrl))
                    db.OrderAttachments.Add(new OrderAttachment { OrderId = order.Id, OrderItemId = item.Id, Url = line.ReferenceImageUrl, Kind = "ReferenceImage" });
            }
            if (!string.IsNullOrWhiteSpace(order.Notes)) db.OrderNotes.Add(new OrderNote { OrderId = order.Id, Body = order.Notes, IsCustomerVisible = true, CreatedByCustomerId = customerId });
            AddAudit(order, "order.created", null);
            Transition(order, OrderStatus.PendingPayment, "Awaiting payment", customerId);
            AddAudit(order, "order.status.changed", "Awaiting payment");
            if (appliedCoupon is not null) await promotions!.RecordRedemptionAsync(appliedCoupon, order, ct);
            await db.SaveChangesAsync(ct);

            if (customerId is Guid placedCustomerId)
            {
                var recipient = await db.Customers.Where(x => x.Id == placedCustomerId)
                    .Select(x => new { x.Name, x.Email }).SingleOrDefaultAsync(ct);
                if (notifications is not null)
                    await notifications.QueueAsync("order-placed", recipient?.Email, recipient?.Name,
                        new Dictionary<string, string?> { ["name"] = recipient?.Name, ["orderNumber"] = order.OrderNumber,
                            ["amount"] = order.GrandTotal.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
                            ["orderUrl"] = await NotificationLinkBuilder.OrderUrlAsync(db, order.Id, configuration, ct) }, ct,
                        $"order-placed:{order.Id:N}");
            }

            var allOptionIds = lines.SelectMany(x => DeserializeIds(x.OptionValueIdsJson)).Distinct().ToArray();
            var requiredUnits = lines.Sum(line => quotes[line.Id].Value!.ProductionUnits * line.Quantity);
            var reserve = await availability.ReserveForOrderAsync(new(cart.BranchId, request.RequestedDate, request.TimeSlotId,
                string.Join(',', productIds), string.Join(',', allOptionIds), 1), order.Id, requiredUnits, ct);
            if (reserve is null) return OrderServiceResult<OrderCreationResponse>.Failure("CAPACITY_UNAVAILABLE", "The selected date or time slot has no remaining capacity.");
            await carts.ClearAsync(cartCustomerId, visitorToken, ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
            return OrderServiceResult<OrderCreationResponse>.Success(await ToResponseAsync(order, ct));
        }
        finally { couponGate?.Release(); gate.Release(); }
    }

    public static bool CanTransition(OrderStatus current, OrderStatus next) => current switch
    {
        OrderStatus.Draft => next is OrderStatus.PendingPayment or OrderStatus.Cancelled,
        OrderStatus.PendingPayment => next is OrderStatus.PaymentReview or OrderStatus.Confirmed or OrderStatus.Cancelled,
        OrderStatus.PaymentReview => next is OrderStatus.PendingPayment or OrderStatus.Confirmed or OrderStatus.Cancelled,
        OrderStatus.Confirmed => next is OrderStatus.InProduction or OrderStatus.Cancelled,
        OrderStatus.InProduction => next is OrderStatus.QualityCheck or OrderStatus.Cancelled,
        OrderStatus.QualityCheck => next is OrderStatus.InProduction or OrderStatus.ReadyForCollection or OrderStatus.Cancelled,
        OrderStatus.ReadyForCollection => next is OrderStatus.Collected or OrderStatus.OutForDelivery,
        OrderStatus.OutForDelivery => next is OrderStatus.Delivered,
        OrderStatus.Delivered or OrderStatus.Collected => next is OrderStatus.Completed,
        OrderStatus.Cancelled or OrderStatus.Completed => next is OrderStatus.Refunded,
        _ => false
    };

    public static string? RequiredPermission(OrderStatus current, OrderStatus next) => (current, next) switch
    {
        (OrderStatus.Draft, OrderStatus.PendingPayment) => "orders.create",
        (OrderStatus.Draft or OrderStatus.PendingPayment or OrderStatus.PaymentReview or OrderStatus.Confirmed or OrderStatus.InProduction or OrderStatus.QualityCheck, OrderStatus.Cancelled) => "orders.manage",
        (OrderStatus.PendingPayment, OrderStatus.PaymentReview) => "payments.confirm",
        (OrderStatus.PendingPayment, OrderStatus.Confirmed) => "payments.confirm",
        (OrderStatus.PaymentReview, OrderStatus.Confirmed or OrderStatus.PendingPayment) => "payments.confirm",
        (OrderStatus.Confirmed, OrderStatus.InProduction) => "production.manage",
        (OrderStatus.InProduction, OrderStatus.QualityCheck) => "production.manage",
        (OrderStatus.QualityCheck, OrderStatus.InProduction) => "production.manage",
        (OrderStatus.QualityCheck, OrderStatus.ReadyForCollection) => "collection.manage",
        (OrderStatus.ReadyForCollection, OrderStatus.Collected) => "collection.sign-out",
        (OrderStatus.ReadyForCollection, OrderStatus.OutForDelivery) => "delivery.manage",
        (OrderStatus.OutForDelivery, OrderStatus.Delivered) => "delivery.update-own",
        (OrderStatus.Delivered or OrderStatus.Collected, OrderStatus.Completed) => "orders.manage",
        (OrderStatus.Cancelled or OrderStatus.Completed, OrderStatus.Refunded) => "refunds.approve",
        _ => null
    };

    public static IReadOnlyList<string> ComputeCustomerAvailableActions(OrderStatus status, bool beforeCutoff,
        bool hasBalance, bool hasUnsubmittedBankTransfer, bool hasPendingCancellation, bool hasPendingChange,
        bool hasInvoice, bool hasItems, bool hasOpenIssue)
    {
        var actions = new List<string>();
        if (!hasPendingCancellation && status is OrderStatus.PendingPayment or OrderStatus.PaymentReview or OrderStatus.Confirmed)
        {
            if (beforeCutoff) actions.Add("cancel");
            else actions.Add("requestCancellation");
        }
        else if (!hasPendingCancellation && status is OrderStatus.InProduction or OrderStatus.QualityCheck)
            actions.Add("requestCancellation");

        if (!hasPendingChange && status is OrderStatus.PendingPayment or OrderStatus.PaymentReview or OrderStatus.Confirmed or OrderStatus.InProduction or OrderStatus.QualityCheck)
            actions.Add("requestChange");
        var payable = status is OrderStatus.PendingPayment or OrderStatus.PaymentReview or OrderStatus.Confirmed or
            OrderStatus.InProduction or OrderStatus.QualityCheck or OrderStatus.ReadyForCollection or OrderStatus.OutForDelivery;
        if (hasBalance && payable) actions.Add("pay");
        if (hasUnsubmittedBankTransfer && payable) actions.Add("uploadProof");
        if (status is OrderStatus.Delivered or OrderStatus.Collected)
        {
            actions.Add("confirmReceipt");
            if (!hasOpenIssue) actions.Add("reportIssue");
        }
        if (status == OrderStatus.Completed) actions.Add("review");
        if (hasItems && status is not (OrderStatus.Draft or OrderStatus.PendingPayment or OrderStatus.PaymentReview)) actions.Add("reorder");
        if (hasInvoice) actions.Add("downloadInvoice");
        return actions;
    }

    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<string>>> GetCustomerAvailableActionsAsync(
        IReadOnlyCollection<Order> orders, CancellationToken ct)
    {
        if (orders.Count == 0) return new Dictionary<Guid, IReadOnlyList<string>>();
        var ids = orders.Select(x => x.Id).ToArray();
        var slots = await db.TimeSlots.AsNoTracking().Where(x => orders.Select(o => o.TimeSlotId).Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, ct);
        var tenant = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(x => x.Id == orders.First().TenantId, ct);
        var settings = await db.TenantSettings.AsNoTracking().Where(x => x.Key == "CancellationCutoffHours")
            .Select(x => x.Value).FirstOrDefaultAsync(ct);
        var cutoffHours = int.TryParse(settings, out var parsedCutoff) ? Math.Clamp(parsedCutoff, 0, 720) : 24;
        TimeZoneInfo? timezone = null;
        try { if (tenant is not null) timezone = TimeZoneInfo.FindSystemTimeZoneById(tenant.TimeZone); }
        catch (TimeZoneNotFoundException) { timezone = TimeZoneInfo.Utc; }
        catch (InvalidTimeZoneException) { timezone = TimeZoneInfo.Utc; }
        var nowLocal = timezone is null ? DateTime.UtcNow : TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, timezone);
        var pendingCancellations = (await db.OrderCancellationRequests.AsNoTracking().Where(x => ids.Contains(x.OrderId) && x.Status == "Pending")
            .Select(x => x.OrderId).Distinct().ToListAsync(ct)).ToHashSet();
        var pendingChanges = (await db.OrderChangeRequests.AsNoTracking().Where(x => ids.Contains(x.OrderId) && x.Status == "Pending")
            .Select(x => x.OrderId).Distinct().ToListAsync(ct)).ToHashSet();
        var unsubmittedTransfers = (await db.Payments.AsNoTracking().Where(x => x.OrderId.HasValue && ids.Contains(x.OrderId.Value) &&
            x.Method == PaymentMethod.BankTransfer && x.Status == PaymentState.Pending && x.ProofUrl == null)
            .Select(x => x.OrderId!.Value).Distinct().ToListAsync(ct)).ToHashSet();
        var invoices = (await db.Invoices.AsNoTracking().Where(x => ids.Contains(x.OrderId)).Select(x => x.OrderId).ToListAsync(ct)).ToHashSet();
        var itemCounts = await db.OrderItems.AsNoTracking().Where(x => ids.Contains(x.OrderId)).GroupBy(x => x.OrderId)
            .Select(x => new { OrderId = x.Key, Count = x.Count() }).ToDictionaryAsync(x => x.OrderId, x => x.Count, ct);
        return orders.ToDictionary(order => order.Id, order =>
        {
            var beforeCutoff = false;
            if (timezone is not null && slots.TryGetValue(order.TimeSlotId, out var slot))
            {
                var requested = DateTime.SpecifyKind(order.RequestedDate.ToDateTime(slot.StartsAt), DateTimeKind.Unspecified);
                beforeCutoff = IsBeforeCancellationCutoff(nowLocal, requested, cutoffHours);
            }
            return ComputeCustomerAvailableActions(order.Status, beforeCutoff, order.BalanceDue > 0m,
                unsubmittedTransfers.Contains(order.Id), pendingCancellations.Contains(order.Id), pendingChanges.Contains(order.Id),
                invoices.Contains(order.Id), itemCounts.ContainsKey(order.Id), order.HasOpenIssue);
        });
    }

    public async Task<CustomerCancellationQuoteResponse> GetCancellationQuoteAsync(Order order, CancellationToken ct)
    {
        var values = await db.TenantSettings.AsNoTracking().Where(x => x.Key == "CancellationRefundPolicy" || x.Key == "CancellationFeePercentage")
            .ToDictionaryAsync(x => x.Key, x => x.Value, StringComparer.OrdinalIgnoreCase, ct);
        var policy = values.GetValueOrDefault("CancellationRefundPolicy", "Full");
        var percentage = values.TryGetValue("CancellationFeePercentage", out var rawPercentage) &&
            decimal.TryParse(rawPercentage, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var parsedPercentage)
            ? Math.Clamp(parsedPercentage, 0m, 100m) : 0m;
        return BuildCancellationQuote(order, policy, percentage);
    }

    public static CustomerCancellationQuoteResponse BuildCancellationQuote(Order order, string policy, decimal feePercentage)
    {
        var paid = Math.Max(0m, order.AmountPaid);
        var normalizedPolicy = NormalizeRefundPolicy(policy);
        var fee = normalizedPolicy switch
        {
            "FeePercentage" => decimal.Round(paid * Math.Clamp(feePercentage, 0m, 100m) / 100m, 2, MidpointRounding.AwayFromZero),
            "DepositNonRefundable" => Math.Min(paid, Math.Max(0m, order.MinimumDepositAmount)),
            _ => 0m
        };
        var refund = Math.Max(0m, paid - fee);
        var destination = normalizedPolicy == "StoreCreditOnly" ? "StoreCredit" : "OriginalPaymentMethod";
        return new(order.Id, order.OrderNumber, paid, refund, fee, destination, normalizedPolicy);
    }

    public static string NormalizeRefundPolicy(string? policy) => policy?.Trim().ToLowerInvariant() switch
    {
        "feepercentage" or "fee-percentage" => "FeePercentage",
        "depositnonrefundable" or "deposit-non-refundable" => "DepositNonRefundable",
        "storecreditonly" or "store-credit-only" => "StoreCreditOnly",
        _ => "Full"
    };

    public static bool IsBeforeCancellationCutoff(DateTime nowLocal, DateTime requestedLocal, int cutoffHours) =>
        nowLocal < requestedLocal.AddHours(-Math.Clamp(cutoffHours, 0, 720));

    public void RecordCustomerAction(Order order, Guid customerId, string action, string reason)
    {
        AddHistory(order, order.Status, order.Status, $"{action}: {reason}", customerId);
        AddAudit(order, $"order.customer.{action}", reason);
    }

    public void RecordStaffAction(Order order, Guid staffUserId, string action, string reason)
    {
        AddHistory(order, order.Status, order.Status, $"{action}: {reason}", null, staffUserId);
        AddAudit(order, $"order.staff.{action}", reason, staffUserId);
    }

    public async Task<OrderTransitionResult> CancelByCustomerAsync(Guid orderId, Guid customerId, string reason, CancellationToken ct)
    {
        var order = await db.Orders.SingleOrDefaultAsync(x => x.Id == orderId && x.CustomerId == customerId, ct);
        if (order is null) return OrderTransitionResult.NotFound;
        var actions = await GetCustomerAvailableActionsAsync([order], ct);
        if (!actions[order.Id].Contains("cancel")) return OrderTransitionResult.InvalidTransition;
        var history = Transition(order, OrderStatus.Cancelled, reason, customerId);
        order.CancelledAt = DateTime.UtcNow;
        order.CancelReason = reason;
        order.CancelledBy = "Customer";
        var holds = await db.CapacityReservations.Where(x => x.OrderId == order.Id &&
            (x.Status == CapacityReservationStatus.Active || x.Status == CapacityReservationStatus.Confirmed)).ToListAsync(ct);
        foreach (var hold in holds) hold.Status = CapacityReservationStatus.Released;
        AddAudit(order, "order.cancelled.by-customer", reason);
        await db.SaveChangesAsync(ct);
        await NotifyOrderStatusAsync(order, reason, history.Id, null, ct);
        return OrderTransitionResult.Success;
    }

    public async Task<OrderTransitionResult> TransitionAsStaffAsync(Guid orderId, OrderStatus next, string reason,
        Guid staffUserId, CancellationToken ct, IReadOnlyDictionary<string, string?>? notificationValues = null)
    {
        if (string.IsNullOrWhiteSpace(reason)) return OrderTransitionResult.InvalidTransition;
        var order = await db.Orders.SingleOrDefaultAsync(x => x.Id == orderId, ct);
        if (order is null) return OrderTransitionResult.NotFound;
        if (!CanTransition(order.Status, next)) return OrderTransitionResult.InvalidTransition;
        var permission = RequiredPermission(order.Status, next);
        var hasPermission = permission is not null && branchScope is not null &&
            (order.Status == OrderStatus.QualityCheck && next == OrderStatus.InProduction
                ? branchScope.HasAnyPermission("production.manage", "collection.manage")
                : next == OrderStatus.OutForDelivery
                    ? branchScope.HasAnyPermission("delivery.manage", "delivery.update-own")
                : permission == "delivery.update-own"
                    ? branchScope.HasAnyPermission("delivery.update-own", "delivery.manage")
                    : branchScope.HasPermission(permission));
        if (!hasPermission || branchScope is null)
            return OrderTransitionResult.Forbidden;
        var assignedDelivery = (next is OrderStatus.OutForDelivery or OrderStatus.Delivered) &&
            await db.Deliveries.AnyAsync(x => x.OrderId == order.Id && x.RiderUserId == staffUserId &&
                (next == OrderStatus.OutForDelivery
                    ? x.Status == DeliveryStatus.Assigned || x.Status == DeliveryStatus.Rescheduled
                    : x.Status == DeliveryStatus.OutForDelivery), ct);
        if (!await branchScope.CanAccessAsync(order.BranchId, ct) && !assignedDelivery) return OrderTransitionResult.Forbidden;
        if ((next is OrderStatus.OutForDelivery or OrderStatus.Delivered) && !assignedDelivery) return OrderTransitionResult.Forbidden;
        if (next == OrderStatus.OutForDelivery && order.FulfilmentType != "delivery")
            return OrderTransitionResult.InvalidFulfilment;
        if (next == OrderStatus.Collected && order.FulfilmentType != "pickup")
            return OrderTransitionResult.InvalidFulfilment;
        if (next == OrderStatus.ReadyForCollection)
        {
            var signedOutLocally = db.CollectionRecords.Local.Any(x => x.OrderId == order.Id && x.Outcome == CollectionCheckOutcome.Passed &&
                x.SignedOutAtUtc.HasValue && x.SignedOutByUserId == staffUserId);
            var signedOutPersisted = await db.CollectionRecords.AnyAsync(x => x.OrderId == order.Id &&
                x.Outcome == CollectionCheckOutcome.Passed && x.SignedOutAtUtc.HasValue && x.SignedOutByUserId == staffUserId, ct);
            if (!signedOutLocally && !signedOutPersisted) return OrderTransitionResult.InvalidTransition;
        }
        if (next == OrderStatus.Collected)
        {
            if (order.BalanceDue > 0m) return OrderTransitionResult.InvalidTransition;
            var releasedLocally = db.CollectionRecords.Local.Any(x => x.OrderId == order.Id && x.PickupReleasedAtUtc.HasValue &&
                x.PickupReleasedByUserId == staffUserId);
            var releasedPersisted = await db.CollectionRecords.AnyAsync(x => x.OrderId == order.Id &&
                x.PickupReleasedAtUtc.HasValue && x.PickupReleasedByUserId == staffUserId, ct);
            if (!releasedLocally && !releasedPersisted) return OrderTransitionResult.InvalidTransition;
        }
        if (next == OrderStatus.Refunded && !await db.RefundRecords.AnyAsync(x => x.OrderId == order.Id && x.Amount > 0m && x.Status == RefundRecordStatus.Paid, ct))
            return OrderTransitionResult.RefundNotApproved;

        var history = Transition(order, next, reason, null, staffUserId);
        if (next == OrderStatus.Confirmed) await EnsureProductionTicketsAsync(order, ct);
        if (next == OrderStatus.Cancelled)
        {
            order.CancelledAt = DateTime.UtcNow;
            order.CancelReason = reason;
            order.CancelledBy = "Staff";
            var holds = await db.CapacityReservations.Where(x => x.OrderId == order.Id &&
                (x.Status == CapacityReservationStatus.Active || x.Status == CapacityReservationStatus.Confirmed)).ToListAsync(ct);
            foreach (var hold in holds) hold.Status = CapacityReservationStatus.Released;
        }
        AddAudit(order, "order.status.changed", reason, staffUserId);
        await db.SaveChangesAsync(ct);
        await NotifyOrderStatusAsync(order, reason, history.Id, notificationValues, ct);
        return OrderTransitionResult.Success;
    }

    private async Task NotifyOrderStatusAsync(Order order, string reason, Guid historyId,
        IReadOnlyDictionary<string, string?>? extraValues, CancellationToken ct)
    {
        if (notifications is null || !order.CustomerId.HasValue) return;
        var eventKey = order.Status switch
        {
            OrderStatus.Confirmed => "order-confirmed",
            OrderStatus.InProduction => "production-started",
            OrderStatus.ReadyForCollection => "order-ready",
            OrderStatus.OutForDelivery => "delivery-out-for-delivery",
            OrderStatus.Delivered => "delivery-delivered",
            OrderStatus.Collected => "order-collected",
            OrderStatus.Completed => "review-request",
            OrderStatus.Cancelled => "order-cancelled",
            _ => null
        };
        if (eventKey is null) return;
        var recipient = await db.Customers.Where(x => x.Id == order.CustomerId.Value)
            .Select(x => new { x.Name, x.Email }).SingleOrDefaultAsync(ct);
        if (recipient is null || string.IsNullOrWhiteSpace(recipient.Email)) return;
        var values = new Dictionary<string, string?>
        {
            ["name"] = recipient.Name, ["orderNumber"] = order.OrderNumber,
            ["amount"] = order.GrandTotal.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
            ["status"] = order.Status.ToString(), ["note"] = reason,
            ["message"] = reason, ["pickupCode"] = string.Empty, ["eta"] = string.Empty, ["deliveryOtp"] = string.Empty,
            ["orderUrl"] = await NotificationLinkBuilder.OrderUrlAsync(db, order.Id, configuration, ct)
        };
        if (extraValues is not null)
            foreach (var pair in extraValues) values[pair.Key] = pair.Value;
        await notifications.QueueAsync(eventKey, recipient.Email, recipient.Name,
            values, ct, $"order-status:{historyId:N}");
    }

    public async Task<bool> TransitionAsync(Guid orderId, OrderStatus next, string reason, Guid? customerId, CancellationToken ct)
    {
        var order = await db.Orders.SingleOrDefaultAsync(x => x.Id == orderId, ct);
        if (order is null || !CanTransition(order.Status, next)) return false;
        // This entry point is reserved for authenticated customer proof uploads and trusted payment webhooks.
        // Staff transitions must use TransitionAsStaffAsync, which checks role permissions and branch scope.
        if (customerId.HasValue ? next != OrderStatus.PaymentReview : next != OrderStatus.Confirmed) return false;
        if (next == OrderStatus.Cancelled && !await IsBeforeCancellationCutoffAsync(order, ct)) return false;
        var history = Transition(order, next, reason, customerId);
        if (next == OrderStatus.Confirmed) await EnsureProductionTicketsAsync(order, ct);
        if (next == OrderStatus.Cancelled)
        {
            order.CancelledAt = DateTime.UtcNow; order.CancelReason = reason; order.CancelledBy = customerId.HasValue ? "Customer" : "System";
            var holds = await db.CapacityReservations.Where(x => x.OrderId == order.Id &&
                (x.Status == CapacityReservationStatus.Active || x.Status == CapacityReservationStatus.Confirmed)).ToListAsync(ct);
            foreach (var hold in holds) hold.Status = CapacityReservationStatus.Released;
        }
        AddAudit(order, "order.status.changed", reason);
        await db.SaveChangesAsync(ct);
        await NotifyOrderStatusAsync(order, reason, history.Id, null, ct);
        return true;
    }

    internal async Task<bool> TransitionFromProductionAsync(Guid orderId, OrderStatus next, string reason, Guid staffUserId, CancellationToken ct)
    {
        if (next is not (OrderStatus.InProduction or OrderStatus.QualityCheck) ||
            branchScope is null || !branchScope.HasAnyPermission("production.manage", "production.update-own")) return false;
        var order = await db.Orders.SingleOrDefaultAsync(x => x.Id == orderId, ct);
        if (order is null || !CanTransition(order.Status, next)) return false;
        var history = Transition(order, next, reason, null, staffUserId);
        AddAudit(order, "order.status.changed", reason, staffUserId);
        await db.SaveChangesAsync(ct);
        await NotifyOrderStatusAsync(order, reason, history.Id, null, ct);
        return true;
    }

    private async Task EnsureProductionTicketsAsync(Order order, CancellationToken ct)
    {
        var items = await db.OrderItems.Where(x => x.OrderId == order.Id).ToListAsync(ct);
        var existingItemIds = await db.ProductionTickets.Where(x => x.OrderId == order.Id).Select(x => x.OrderItemId).ToListAsync(ct);
        var missing = items.Where(x => !existingItemIds.Contains(x.Id)).ToList();
        if (missing.Count == 0) return;

        var slot = await db.TimeSlots.SingleOrDefaultAsync(x => x.Id == order.TimeSlotId, ct);
        var products = await db.Products.Where(x => missing.Select(item => item.ProductId).Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, ct);
        var options = await db.OrderItemOptions.Where(x => missing.Select(item => item.Id).Contains(x.OrderItemId)).ToListAsync(ct);
        var attachments = await db.OrderAttachments.Where(x => x.OrderId == order.Id && x.Kind == "ReferenceImage").ToListAsync(ct);

        foreach (var item in missing)
        {
            var itemOptions = options.Where(x => x.OrderItemId == item.Id).ToList();
            var images = attachments.Where(x => x.OrderItemId is null || x.OrderItemId == item.Id).Select(x => x.Url).Distinct().ToArray();
            var ticket = new ProductionTicket
            {
                OrderId = order.Id, OrderItemId = item.Id, ProductId = item.ProductId, BranchId = order.BranchId,
                OrderNumberSnapshot = order.OrderNumber, ProductNameSnapshot = item.ProductNameSnapshot, Quantity = item.Quantity,
                DueDate = order.RequestedDate, DueTime = slot?.StartsAt ?? TimeOnly.MinValue,
                OptionsJson = JsonSerializer.Serialize(itemOptions.Select(x => new
                {
                    group = x.GroupNameSnapshot, value = x.ValueNameSnapshot, kind = x.KindSnapshot,
                    priceAdjustment = x.PriceAdjustmentSnapshot
                }), JsonOptions),
                MessageOnCake = item.MessageOnCake, DesignNotes = item.DesignNotes,
                Allergens = products.TryGetValue(item.ProductId, out var product) ? product.AllergenInfo : null,
                ReferenceImagesJson = JsonSerializer.Serialize(images, JsonOptions)
            };
            db.ProductionTickets.Add(ticket);
            db.ProductionStatusHistory.Add(new ProductionStatusHistory
            {
                ProductionTicketId = ticket.Id, PreviousStatus = null, NewStatus = ProductionStatus.Queued,
                Reason = "Ticket generated when order was confirmed"
            });
            db.AuditLogs.Add(new AuditLog { TenantId = order.TenantId, Action = "production.ticket.generated",
                Entity = "ProductionTicket", EntityId = ticket.Id, At = DateTime.UtcNow,
                AfterJson = JsonSerializer.Serialize(new { order.OrderNumber, item.ProductNameSnapshot, item.Quantity }, JsonOptions) });
        }
    }

    public async Task<int> ExpireUnpaidAsync(Guid tenantId, CancellationToken ct)
    {
        var expired = await db.Orders.Where(x => x.TenantId == tenantId && x.Status == OrderStatus.PendingPayment &&
            x.PaymentExpiresAtUtc.HasValue && x.PaymentExpiresAtUtc <= DateTime.UtcNow).ToListAsync(ct);
        foreach (var order in expired)
        {
            Transition(order, OrderStatus.Cancelled, "Unpaid order expired", null);
            order.CancelledAt = DateTime.UtcNow; order.CancelReason = "Unpaid order expired"; order.CancelledBy = "System";
            AddAudit(order, "order.expired", null);
            var holds = await db.CapacityReservations.Where(x => x.OrderId == order.Id && x.Status == CapacityReservationStatus.Active).ToListAsync(ct);
            foreach (var hold in holds) hold.Status = CapacityReservationStatus.Released;
        }
        await db.SaveChangesAsync(ct);
        return expired.Count;
    }

    public async Task<int> AutoCloseAsync(Guid tenantId, CancellationToken ct)
    {
        var configured = await db.TenantSettings.Where(x => x.Key == "AutoCloseAfterHours")
            .Select(x => x.Value).FirstOrDefaultAsync(ct);
        var hours = int.TryParse(configured, out var parsed) ? Math.Clamp(parsed, 1, 720) : 48;
        var now = DateTime.UtcNow;
        var candidates = await db.Orders.Where(x => x.TenantId == tenantId && x.ClosedAt == null && !x.HasOpenIssue &&
                (x.Status == OrderStatus.Delivered || x.Status == OrderStatus.Collected))
            .ToListAsync(ct);
        var closed = 0;
        foreach (var order in candidates)
        {
            if (!order.AutoCloseAt.HasValue)
            {
                var completedAt = await db.OrderStatusHistory.Where(x => x.OrderId == order.Id && x.NewStatus == order.Status)
                    .OrderByDescending(x => x.ChangedAtUtc).Select(x => (DateTime?)x.ChangedAtUtc).FirstOrDefaultAsync(ct);
                order.AutoCloseAt = (completedAt ?? order.CreatedAt).AddHours(hours);
                if (order.AutoCloseAt > now)
                {
                    await db.SaveChangesAsync(ct);
                    continue;
                }
            }
            if (order.AutoCloseAt > now) continue;
            if (!CanTransition(order.Status, OrderStatus.Completed)) continue;
            var history = Transition(order, OrderStatus.Completed, "Automatically closed after the customer confirmation window", null);
            order.ClosedAt = now;
            order.ClosedBy = "System";
            order.AutoCloseAt ??= now;
            AddAudit(order, "order.auto-closed", "No open customer issue was present.");
            await db.SaveChangesAsync(ct);
            await NotifyOrderStatusAsync(order, "Automatically closed", history.Id, null, ct);
            closed++;
        }
        return closed;
    }

    private async Task<bool> GuestCheckoutEnabledAsync(CancellationToken ct) =>
        db.CurrentTenantId is Guid tenantId && featureFlags is not null
            ? await featureFlags.IsEnabledAsync(tenantId, "guest-checkout", ct)
            : bool.TryParse(await db.TenantSettings.Where(x => x.Key == "AllowGuestCheckout").Select(x => x.Value).FirstOrDefaultAsync(ct), out var enabled) && enabled;

    private async Task<bool> IsBeforeCancellationCutoffAsync(Order order, CancellationToken ct)
    {
        var slot = await db.TimeSlots.SingleOrDefaultAsync(x => x.Id == order.TimeSlotId, ct);
        var tenant = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(x => x.Id == order.TenantId, ct);
        if (slot is null || tenant is null) return false;
        var configured = await db.TenantSettings.Where(x => x.Key == "CancellationCutoffHours").Select(x => x.Value).FirstOrDefaultAsync(ct);
        var hours = int.TryParse(configured, out var parsed) ? Math.Clamp(parsed, 0, 720) : 24;
        var timezone = TimeZoneInfo.FindSystemTimeZoneById(tenant.TimeZone);
        var nowLocal = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, timezone);
        var requestedLocal = DateTime.SpecifyKind(order.RequestedDate.ToDateTime(slot.StartsAt), DateTimeKind.Unspecified);
        return IsBeforeCancellationCutoff(nowLocal, requestedLocal, hours);
    }

    private async Task<(decimal Tax, decimal Grand)> CalculateTaxAsync(decimal subtotal, decimal deliveryFee, CancellationToken ct)
    {
        var settings = await db.TenantSettings.Where(x => x.Key == "VatEnabled" || x.Key == "VatRate" || x.Key == "PricesIncludeVat")
            .ToDictionaryAsync(x => x.Key, x => x.Value, StringComparer.OrdinalIgnoreCase, ct);
        if (!settings.TryGetValue("VatEnabled", out var rawEnabled) || !bool.TryParse(rawEnabled, out var enabled) || !enabled)
            return (0m, subtotal + deliveryFee);
        var rate = settings.TryGetValue("VatRate", out var rawRate) && decimal.TryParse(rawRate, System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture, out var parsedRate) ? parsedRate : 7.5m;
        var include = settings.TryGetValue("PricesIncludeVat", out var rawInclude) && bool.TryParse(rawInclude, out var inclusive) && inclusive;
        var tax = rate <= 0 ? 0 : include ? decimal.Round(subtotal * rate / (100m + rate), 2) : decimal.Round(subtotal * rate / 100m, 2);
        return (tax, subtotal + deliveryFee + (include ? 0m : tax));
    }

    private async Task<string> NextOrderNumberAsync(int year, CancellationToken ct)
    {
        var tenantId = db.CurrentTenantId!.Value;
        var gate = Locks.GetOrAdd($"sequence:{tenantId}:{year}", _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            var sequence = await db.Sequences.SingleOrDefaultAsync(x => x.Name == "Order" && x.PeriodYear == year, ct);
            if (sequence is null) { sequence = new Sequence { Name = "Order", PeriodYear = year, NextValue = 2 }; db.Sequences.Add(sequence); }
            else { sequence.NextValue++; }
            var number = sequence.NextValue - 1;
            var prefix = await db.TenantSettings.Where(x => x.Key == "OrderNumberPrefix").Select(x => x.Value).FirstOrDefaultAsync(ct);
            if (string.IsNullOrWhiteSpace(prefix)) prefix = "CC";
            await db.SaveChangesAsync(ct);
            return $"{prefix}-{year}-{number:D6}";
        }
        finally { gate.Release(); }
    }

    private static int TenantYear(Tenant tenant)
    {
        var timezone = TimeZoneInfo.FindSystemTimeZoneById(tenant.TimeZone);
        return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, timezone).Year;
    }

    private async Task<OrderCreationResponse> ToResponseAsync(Order order, CancellationToken ct)
    {
        var items = await db.OrderItems.AsNoTracking().Where(x => x.OrderId == order.Id).ToListAsync(ct);
        var ids = items.Select(x => x.Id).ToArray();
        var options = await db.OrderItemOptions.AsNoTracking().Where(x => ids.Contains(x.OrderItemId)).ToListAsync(ct);
        var addons = await db.OrderItemAddOns.AsNoTracking().Where(x => ids.Contains(x.OrderItemId)).ToListAsync(ct);
        return new(order.Id, order.OrderNumber, order.Status.ToString(), order.PaymentStatus.ToString(), order.BranchId,
            order.FulfilmentType, order.DeliveryZoneId, order.RequestedDate, order.TimeSlotId, order.Subtotal, order.DiscountTotal,
            order.DeliveryFee, order.TaxTotal, order.GrandTotal, order.AmountPaid, order.BalanceDue, order.PaymentExpiresAtUtc,
            items.Select(item => new OrderItemSnapshotResponse(item.Id, item.ProductId, item.ProductNameSnapshot, item.Quantity,
                item.UnitPriceSnapshot, item.LineTotalSnapshot, item.MessageOnCake,
                options.Where(x => x.OrderItemId == item.Id).Select(x => new OrderOptionSnapshotResponse(x.GroupNameSnapshot, x.ValueNameSnapshot, x.KindSnapshot, x.PriceAdjustmentSnapshot)).ToArray(),
                addons.Where(x => x.OrderItemId == item.Id).Select(x => new OrderAddOnSnapshotResponse(x.NameSnapshot, x.UnitPriceSnapshot)).ToArray())).ToArray(),
            order.MinimumDepositAmount);
    }

    private OrderStatusHistory Transition(Order order, OrderStatus next, string reason, Guid? customerId, Guid? staffUserId = null)
    {
        if (!CanTransition(order.Status, next)) throw new InvalidOperationException($"Invalid order transition {order.Status} -> {next}.");
        var history = AddHistory(order, order.Status, next, reason, customerId, staffUserId);
        order.Status = next;
        return history;
    }
    private OrderStatusHistory AddHistory(Order order, OrderStatus? previous, OrderStatus next, string reason, Guid? customerId, Guid? staffUserId = null)
    {
        var history = new OrderStatusHistory { OrderId = order.Id, PreviousStatus = previous, NewStatus = next,
            ActorType = staffUserId.HasValue ? "Staff" : customerId.HasValue ? "Customer" : "System",
            ChangedByUserId = staffUserId, ChangedByCustomerId = customerId, Reason = reason };
        db.OrderStatusHistory.Add(history);
        return history;
    }
    private void AddAudit(Order order, string action, string? reason, Guid? staffUserId = null) => db.AuditLogs.Add(new AuditLog
    {
        TenantId = db.CurrentTenantId, UserId = staffUserId, Action = action, Entity = "Order", EntityId = order.Id,
        AfterJson = JsonSerializer.Serialize(new { order.OrderNumber, status = order.Status.ToString(), reason }, JsonOptions), At = DateTime.UtcNow
    });
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static Guid[] DeserializeIds(string json) { try { return JsonSerializer.Deserialize<Guid[]>(json, JsonOptions) ?? []; } catch (JsonException) { return []; } }
}

public enum OrderTransitionResult { Success, NotFound, InvalidTransition, Forbidden, InvalidFulfilment, RefundNotApproved }

public sealed class OrderExpiryJob(IServiceScopeFactory scopeFactory)
{
    public async Task<int> ExpireAllTenantsAsync(CancellationToken ct)
    {
        await using var firstScope = scopeFactory.CreateAsyncScope();
        var firstDb = firstScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var tenantIds = await firstDb.Tenants.AsNoTracking().Select(x => x.Id).ToListAsync(ct);
        var count = 0;
        foreach (var tenantId in tenantIds)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<CakeShop.Infrastructure.Tenancy.TenantContext>().Set(null, tenantId);
            count += await scope.ServiceProvider.GetRequiredService<OrderService>().ExpireUnpaidAsync(tenantId, ct);
        }
        return count;
    }
}
