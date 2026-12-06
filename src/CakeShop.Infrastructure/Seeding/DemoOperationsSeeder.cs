using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Finance;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;

namespace CakeShop.Infrastructure.Seeding;

/// <summary>Fills the operational scenario records referenced by the Phase 4b local demo walkthrough.</summary>
public sealed class DemoOperationsSeeder(AppDbContext db, TenantContext tenant, LedgerService ledger, IHostEnvironment environment)
{
    private static readonly (string Slug, string Host)[] DemoTenants =
    [
        ("cakes-cream-demo", "xyz.localhost"),
        ("sugar-bloom-demo", "abc.localhost")
    ];

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        DemoSeedGuard.RequireDevelopment(environment);
        var originalHost = tenant.Host;
        var originalId = tenant.TenantId;
        var isPlatform = tenant.IsPlatformContext;
        var isHub = tenant.IsCustomerHubContext;
        try
        {
            tenant.Set(null, null, isPlatformContext: true);
            var tenants = await db.Tenants.Where(x => DemoTenants.Select(d => d.Slug).Contains(x.Slug)).ToListAsync(cancellationToken);
            foreach (var item in tenants)
            {
                var host = DemoTenants.Single(x => x.Slug == item.Slug).Host;
                tenant.Set(host, item.Id);
                await SeedTenantAsync(item.Id, cancellationToken);
            }
        }
        finally { tenant.Set(originalHost, originalId, isPlatform, isHub); }
    }

    private async Task SeedTenantAsync(Guid tenantId, CancellationToken ct)
    {
        var customer = await db.Customers.OrderBy(x => x.JoinedAt).FirstOrDefaultAsync(ct);
        if (customer is null) return;
        var orders = await db.Orders.OrderBy(x => x.OrderNumber).ToListAsync(ct);
        var productionOrder = orders.FirstOrDefault(x => x.Status == OrderStatus.InProduction);
        var qualityOrder = orders.FirstOrDefault(x => x.Status == OrderStatus.QualityCheck);
        var readyPickup = orders.FirstOrDefault(x => x.Status == OrderStatus.ReadyForCollection && x.FulfilmentType == "pickup");
        var deliveryOrder = orders.FirstOrDefault(x => x.Status == OrderStatus.OutForDelivery && x.FulfilmentType == "delivery");
        var deliveredOrder = orders.FirstOrDefault(x => x.Status == OrderStatus.Delivered && x.FulfilmentType == "delivery");
        var completedOrder = orders.FirstOrDefault(x => x.Status == OrderStatus.Completed);
        var collectionOfficer = await UserForRoleAsync("collection-officer", ct);
        var rider = await UserForRoleAsync("dispatch-rider", ct);
        var baker = await UserForRoleAsync("production-staff", ct);
        var now = DateTime.UtcNow;

        if (productionOrder is not null)
        {
            if (!await db.OrderCancellationRequests.AnyAsync(x => x.OrderId == productionOrder.Id, ct))
                db.OrderCancellationRequests.Add(new OrderCancellationRequest
                {
                    TenantId = tenantId, OrderId = productionOrder.Id, CustomerId = productionOrder.CustomerId ?? customer.Id,
                    RequestKind = "Request", Reason = "Demo: plans changed after production began.",
                    QuotedRefundAmount = Math.Round(productionOrder.AmountPaid * 0.75m, 2),
                    QuotedFeeAmount = Math.Round(productionOrder.AmountPaid * 0.25m, 2),
                    PolicySnapshot = "FeePercentage", Status = "Pending", IdempotencyKey = $"demo-cancel-{productionOrder.Id:N}",
                    RequestHash = Hash($"cancel:{productionOrder.Id:N}")
                });
            var item = await db.OrderItems.FirstOrDefaultAsync(x => x.OrderId == productionOrder.Id, ct);
            if (item is not null && !await db.ProductionTickets.AnyAsync(x => x.OrderItemId == item.Id, ct))
            {
                var options = await db.OrderItemOptions.Where(x => x.OrderItemId == item.Id)
                    .Select(x => new { x.GroupNameSnapshot, x.ValueNameSnapshot, x.KindSnapshot }).ToListAsync(ct);
                var ticket = new ProductionTicket
                {
                    TenantId = tenantId, OrderId = productionOrder.Id, OrderItemId = item.Id, ProductId = item.ProductId,
                    BranchId = productionOrder.BranchId, AssignedBakerUserId = baker?.Id,
                    OrderNumberSnapshot = productionOrder.OrderNumber, ProductNameSnapshot = item.ProductNameSnapshot,
                    Quantity = item.Quantity, DueDate = productionOrder.RequestedDate, DueTime = new TimeOnly(12, 0),
                    Status = ProductionStatus.Baking, Priority = ProductionPriority.High, IsUrgent = true,
                    OptionsJson = JsonSerializer.Serialize(options), MessageOnCake = item.MessageOnCake,
                    DesignNotes = "Demo design: smooth buttercream with piped border.", Allergens = "Contains dairy; may contain nuts.",
                    ReferenceImagesJson = "[]"
                };
                db.ProductionTickets.Add(ticket);
                await db.SaveChangesAsync(ct);
                db.ProductionStatusHistory.AddRange(
                    new ProductionStatusHistory { TenantId = tenantId, ProductionTicketId = ticket.Id, NewStatus = ProductionStatus.Queued, ChangedByUserId = baker?.Id, Reason = "Demo ticket created", ChangedAtUtc = now.AddHours(-5) },
                    new ProductionStatusHistory { TenantId = tenantId, ProductionTicketId = ticket.Id, PreviousStatus = ProductionStatus.Queued, NewStatus = ProductionStatus.Baking, ChangedByUserId = baker?.Id, Reason = "Baking started", ChangedAtUtc = now.AddHours(-2) });
            }
        }

        if (qualityOrder is not null && collectionOfficer is not null && !await db.CollectionRecords.AnyAsync(x => x.OrderId == qualityOrder.Id, ct))
            db.CollectionRecords.Add(new CollectionRecord
            {
                TenantId = tenantId, OrderId = qualityOrder.Id, BranchId = qualityOrder.BranchId,
                CheckedByUserId = collectionOfficer.Id, Outcome = CollectionCheckOutcome.Failed,
                ChecklistJson = JsonSerializer.Serialize(new[] { new { item = "Balance paid", passed = false }, new { item = "Cake decoration", passed = true } }),
                Reason = "Demo quality check: balance is still outstanding."
            });

        if (readyPickup is not null && collectionOfficer is not null && !await db.CollectionRecords.AnyAsync(x => x.OrderId == readyPickup.Id, ct))
            db.CollectionRecords.Add(new CollectionRecord
            {
                TenantId = tenantId, OrderId = readyPickup.Id, BranchId = readyPickup.BranchId,
                CheckedByUserId = collectionOfficer.Id, Outcome = CollectionCheckOutcome.Passed,
                ChecklistJson = JsonSerializer.Serialize(new[] { "Size checked", "Colour checked", "Message checked", "Balance paid" }),
                SignedOutByUserId = collectionOfficer.Id, SignedOutAtUtc = now.AddMinutes(-30),
                PickupCodeHash = Hash($"pickup:{readyPickup.OrderNumber}")
            });

        if (deliveryOrder is not null && rider is not null && !await db.Deliveries.AnyAsync(x => x.OrderId == deliveryOrder.Id, ct))
        {
            var delivery = new Delivery
            {
                TenantId = tenantId, OrderId = deliveryOrder.Id, BranchId = deliveryOrder.BranchId,
                ZoneId = deliveryOrder.DeliveryZoneId, RiderUserId = rider.Id, Status = DeliveryStatus.OutForDelivery,
                ScheduledAtUtc = now.AddMinutes(-40), EtaAtUtc = now.AddMinutes(25), DeliveryOtpHash = Hash($"delivery:{deliveryOrder.OrderNumber}")
            };
            db.Deliveries.Add(delivery);
            await db.SaveChangesAsync(ct);
            db.DeliveryStatusHistory.AddRange(
                new DeliveryStatusHistory { TenantId = tenantId, DeliveryId = delivery.Id, NewStatus = DeliveryStatus.Assigned, ChangedByUserId = rider.Id, Reason = "Demo delivery assigned", ChangedAtUtc = now.AddHours(-1) },
                new DeliveryStatusHistory { TenantId = tenantId, DeliveryId = delivery.Id, PreviousStatus = DeliveryStatus.Assigned, NewStatus = DeliveryStatus.OutForDelivery, ChangedByUserId = rider.Id, Reason = "Rider departed", ChangedAtUtc = now.AddMinutes(-40) });
        }

        if (deliveredOrder is not null && !await db.OrderIssueReports.AnyAsync(x => x.OrderId == deliveredOrder.Id, ct))
        {
            deliveredOrder.HasOpenIssue = true;
            db.OrderIssueReports.Add(new OrderIssueReport
            {
                TenantId = tenantId, OrderId = deliveredOrder.Id, CustomerId = deliveredOrder.CustomerId ?? customer.Id,
                Type = "Damaged", Description = "Demo issue: a small section of the cake was damaged in transit.",
                PhotosJson = "[]", Status = "Open"
            });
        }

        if (completedOrder is not null && !await db.CustomerReviews.AnyAsync(x => x.OrderId == completedOrder.Id, ct))
        {
            var reviewedProductId = await db.OrderItems.Where(x => x.OrderId == completedOrder.Id)
                .Select(x => (Guid?)x.ProductId).FirstOrDefaultAsync(ct);
            db.CustomerReviews.Add(new CustomerReview
            {
                TenantId = tenantId, CustomerId = completedOrder.CustomerId ?? customer.Id, OrderId = completedOrder.Id,
                ProductId = reviewedProductId,
                Rating = 5, Title = "A lovely celebration cake", Comment = "Fresh, beautiful and delivered with care.", Status = "Approved",
                ModeratedAtUtc = now.AddDays(-1)
            });
        }

        var storeCreditSetting = await db.TenantSettings.SingleOrDefaultAsync(x => x.Key == "StoreCreditEnabled", ct);
        if (storeCreditSetting is null)
            db.TenantSettings.Add(new TenantSetting { TenantId = tenantId, Key = "StoreCreditEnabled", Value = "true" });
        else storeCreditSetting.Value = "true";

        var wallet = await db.WalletAccounts.SingleOrDefaultAsync(x => x.CustomerId == customer.Id, ct);
        if (wallet is null)
        {
            wallet = new WalletAccount { TenantId = tenantId, CustomerId = customer.Id, Balance = 6000m, Currency = "NGN" };
            db.WalletAccounts.Add(wallet);
            await db.SaveChangesAsync(ct);
            var credit = new WalletTransaction
            {
                TenantId = tenantId, WalletAccountId = wallet.Id, CustomerId = customer.Id, Type = "Credit",
                Reason = "Goodwill", Amount = 6000m, BalanceAfter = 6000m, Reference = $"DEMO-CREDIT-{tenantId.ToString("N")[..8]}",
                IdempotencyKey = $"demo-credit-{tenantId:N}", RequestHash = Hash($"wallet:{tenantId:N}:{customer.Id:N}")
            };
            db.WalletTransactions.Add(credit);
            await db.SaveChangesAsync(ct);
            await ledger.PostWalletIssueAsync(credit, ct);
        }

        foreach (var eventKey in new[] { "order-confirmed", "production-started", "order-ready", "order-delivered" })
        {
            if (await db.CustomerInAppNotifications.AnyAsync(x => x.CustomerId == customer.Id && x.EventKey == eventKey, ct)) continue;
            db.CustomerInAppNotifications.Add(new CustomerInAppNotification
            {
                TenantId = tenantId, CustomerId = customer.Id, EventKey = eventKey,
                Title = eventKey.Replace('-', ' '), Body = "A demo order update is ready to view.",
                LinkUrl = completedOrder is null ? "/account/orders" : $"/account/orders/{completedOrder.Id}",
                DeduplicationKey = $"demo-notification:{tenantId:N}:{eventKey}"
            });
        }
        await db.SaveChangesAsync(ct);
    }

    private async Task<User?> UserForRoleAsync(string roleCode, CancellationToken ct) =>
        await (from userRole in db.UserRoles
               join role in db.Roles on userRole.RoleId equals role.Id
               join user in db.Users on userRole.UserId equals user.Id
               where role.Code == roleCode
               select user).FirstOrDefaultAsync(ct);

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
}
