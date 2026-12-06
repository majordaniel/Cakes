using System.Security.Cryptography;
using System.Text;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Identity;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace CakeShop.Infrastructure.Seeding;

/// <summary>Creates predictable local-only demo users and orders so each built-in role and customer status is reviewable.</summary>
public sealed class DemoIdentityAndOrdersSeeder(AppDbContext db, TenantContext tenantContext,
    IPasswordHasher<User> staffHasher, IPasswordHasher<CustomerAccount> customerHasher, IConfiguration configuration,
    IHostEnvironment environment)
{
    private const string DefaultLocalPassword = "CakeShopLocal!2026";
    private static readonly (string Slug, string Host)[] DemoTenants =
    [
        ("cakes-cream-demo", "xyz.localhost"),
        ("sugar-bloom-demo", "abc.localhost")
    ];

    public async Task SeedAsync(CancellationToken ct)
    {
        DemoSeedGuard.RequireDevelopment(environment);
        var legacyPassword = configuration["DemoData:Password"] ?? DefaultLocalPassword;
        var testPassword = configuration["Seeding:TestPassword"] ?? legacyPassword;
        if (legacyPassword.Length < 8 || testPassword.Length < 8)
            throw new InvalidOperationException("Development seed passwords must be at least 8 characters.");
        var tenants = await db.Tenants.Where(x => DemoTenants.Select(d => d.Slug).Contains(x.Slug)).ToListAsync(ct);
        var account = await db.CustomerAccounts.SingleOrDefaultAsync(x => x.NormalizedEmail == "DEMO.CUSTOMER@EXAMPLE.TEST", ct);
        if (account is null)
        {
            account = new CustomerAccount
            {
                FullName = "Shared Demo Customer", Email = "demo.customer@example.test", NormalizedEmail = "DEMO.CUSTOMER@EXAMPLE.TEST",
                Phone = "+2348000000199", NormalizedPhone = "2348000000199", EmailVerifiedAt = DateTime.UtcNow,
                PhoneVerifiedAt = DateTime.UtcNow, Status = "Active"
            };
            account.PasswordHash = customerHasher.HashPassword(account, legacyPassword);
            db.CustomerAccounts.Add(account);
            await db.SaveChangesAsync(ct);
        }

        foreach (var tenant in tenants)
        {
            var demo = DemoTenants.Single(x => x.Slug == tenant.Slug);
            tenantContext.Set(demo.Host, tenant.Id);
            var membership = await db.Customers.SingleOrDefaultAsync(x => x.CustomerAccountId == account.Id, ct);
            if (membership is null)
            {
                membership = new Customer { CustomerAccountId = account.Id, Name = account.FullName, Email = account.Email,
                    Phone = account.Phone, Status = "Active", JoinedAt = DateTime.UtcNow };
                db.Customers.Add(membership);
                await db.SaveChangesAsync(ct);
            }
            await SeedStaffAsync(tenant.Id, tenant.Slug, legacyPassword, ct);
            await SeedOrdersAsync(tenant.Id, membership, "DEMO", ct);
            await SeedNamedStaffAsync(tenant.Id, tenant.Slug, testPassword, ct);
            var namedCustomers = new List<Customer>();
            foreach (var suffix in new[] { "customer1", "customer2" })
                namedCustomers.Add(await EnsureCustomerAsync(tenant.Id, $"{suffix}@{demo.Host.Split('.')[0]}.test",
                    $"{suffix} {demo.Host.Split('.')[0].ToUpperInvariant()}", testPassword, ct));
            var shared = await EnsureCustomerAsync(tenant.Id, "shared.customer@example.test", "Shared Demo Customer", testPassword, ct);
            await SeedOrdersAsync(tenant.Id, shared, "SHARED", ct);
            await SeedCustomerWalletCreditAsync(tenant.Id, namedCustomers[1], ct);
        }
        await SeedMasterUsersAsync(testPassword, ct);
    }

    private static readonly (string LocalPart, string RoleCode, string Name, int BranchIndex)[] NamedStaff =
    [
        ("owner", "business-owner", "Business Owner", -1), ("finance", "finance-manager", "Finance Manager", -1),
        ("branchmanager1", "branch-manager", "Branch Manager 1", 0), ("branchmanager2", "branch-manager", "Branch Manager 2", 1),
        ("cs", "customer-service", "Customer Service", 0), ("prodmanager", "production-manager", "Production Manager", 0),
        ("baker", "production-staff", "Baker", 0), ("decorator", "production-staff", "Decorator", 0),
        ("collection", "collection-officer", "Collection Officer", 0), ("logistics", "logistics-officer", "Logistics Officer", 0),
        ("rider1", "dispatch-rider", "Rider 1", 0), ("rider2", "dispatch-rider", "Rider 2", 0),
        ("storekeeper", "store-keeper", "Store Keeper", 0), ("marketing", "marketing-content-manager", "Marketing", 0)
    ];

    private async Task SeedNamedStaffAsync(Guid tenantId, string slug, string password, CancellationToken ct)
    {
        var roles = await db.Roles.ToListAsync(ct);
        var branches = await db.Branches.OrderBy(x => x.Code).ToListAsync(ct);
        foreach (var spec in NamedStaff)
        {
            var email = $"{spec.LocalPart}@{(slug == "cakes-cream-demo" ? "xyz" : "abc")}.test";
            var normalized = email.ToUpperInvariant();
            var user = await db.Users.SingleOrDefaultAsync(x => x.NormalizedEmail == normalized, ct);
            if (user is null)
            {
                user = new User { TenantId = tenantId, Email = email, NormalizedEmail = normalized,
                    FullName = spec.Name, UserType = UserType.Staff, IsActive = true };
                user.PasswordHash = staffHasher.HashPassword(user, password);
                db.Users.Add(user);
                await db.SaveChangesAsync(ct);
            }
            else if (user.TenantId != tenantId || user.UserType != UserType.Staff)
                throw new InvalidOperationException($"Seed email {email} is already assigned to another user type or tenant.");
            else user.PasswordHash = staffHasher.HashPassword(user, password);

            var role = roles.SingleOrDefault(x => x.Code == spec.RoleCode)
                ?? throw new InvalidOperationException($"Required role {spec.RoleCode} is missing for tenant {slug}.");
            if (!await db.UserRoles.AnyAsync(x => x.UserId == user.Id && x.RoleId == role.Id, ct))
                db.UserRoles.Add(new UserRole { TenantId = tenantId, UserId = user.Id, RoleId = role.Id });
            var assignedBranches = spec.BranchIndex < 0 ? branches : branches.Skip(spec.BranchIndex).Take(1).ToList();
            if (assignedBranches.Count == 0) assignedBranches = branches.Take(1).ToList();
            foreach (var branch in assignedBranches)
                if (!await db.UserBranches.AnyAsync(x => x.UserId == user.Id && x.BranchId == branch.Id, ct))
                    db.UserBranches.Add(new UserBranch { TenantId = tenantId, UserId = user.Id, BranchId = branch.Id });
        }
        await db.SaveChangesAsync(ct);
    }

    private async Task<Customer> EnsureCustomerAsync(Guid tenantId, string email, string name, string password, CancellationToken ct)
    {
        var normalized = email.ToUpperInvariant();
        var account = await db.CustomerAccounts.SingleOrDefaultAsync(x => x.NormalizedEmail == normalized, ct);
        if (account is null)
        {
            account = new CustomerAccount { FullName = name, Email = email, NormalizedEmail = normalized,
                Phone = $"+234800000{Math.Abs(StringComparer.Ordinal.GetHashCode(normalized) % 9000) + 1000}", Status = "Active",
                EmailVerifiedAt = DateTime.UtcNow };
            account.NormalizedPhone = account.Phone!.Replace("+", string.Empty, StringComparison.Ordinal);
            account.PhoneVerifiedAt = DateTime.UtcNow;
            account.PasswordHash = customerHasher.HashPassword(account, password);
            db.CustomerAccounts.Add(account);
            await db.SaveChangesAsync(ct);
        }
        else account.PasswordHash = customerHasher.HashPassword(account, password);
        var membership = await db.Customers.SingleOrDefaultAsync(x => x.CustomerAccountId == account.Id, ct);
        if (membership is null)
        {
            membership = new Customer { TenantId = tenantId, CustomerAccountId = account.Id, Name = account.FullName,
                Email = account.Email, Phone = account.Phone, Status = "Active", JoinedAt = DateTime.UtcNow };
            db.Customers.Add(membership);
            await db.SaveChangesAsync(ct);
        }
        return membership;
    }

    private async Task SeedCustomerWalletCreditAsync(Guid tenantId, Customer customer, CancellationToken ct)
    {
        if (await db.WalletAccounts.AnyAsync(x => x.CustomerId == customer.Id, ct)) return;
        var wallet = new WalletAccount { TenantId = tenantId, CustomerId = customer.Id, Balance = 6000m, Currency = "NGN" };
        db.WalletAccounts.Add(wallet);
        await db.SaveChangesAsync(ct);
        db.WalletTransactions.Add(new WalletTransaction { TenantId = tenantId, WalletAccountId = wallet.Id,
            CustomerId = customer.Id, Type = "Credit", Reason = "Goodwill", Amount = 6000m, BalanceAfter = 6000m,
            Reference = $"TEST-CREDIT-{tenantId.ToString("N")[..8]}", IdempotencyKey = $"test-customer2-credit-{tenantId:N}",
            RequestHash = Hash($"test-wallet:{tenantId:N}:{customer.Id:N}") });
        await db.SaveChangesAsync(ct);
    }

    private async Task SeedMasterUsersAsync(string password, CancellationToken ct)
    {
        tenantContext.Set("localhost", null, isPlatformContext: true);
        foreach (var (email, name, role) in new[]
                 { ("superadmin@master.test", "Super Admin", "SuperAdmin"), ("support@master.test", "Platform Support", "Support") })
        {
            var normalized = email.ToUpperInvariant();
            var user = await db.Users.SingleOrDefaultAsync(x => x.NormalizedEmail == normalized, ct);
            if (user is null)
            {
                user = new User { TenantId = null, Email = email, NormalizedEmail = normalized, FullName = name,
                    UserType = UserType.Platform, PlatformRole = role, IsActive = true };
                user.PasswordHash = staffHasher.HashPassword(user, password);
                db.Users.Add(user);
            }
            else if (user.TenantId is not null || user.UserType != UserType.Platform)
                throw new InvalidOperationException($"Seed email {email} is already assigned to a tenant user.");
            else { user.PlatformRole = role; user.PasswordHash = staffHasher.HashPassword(user, password); }
        }
        await db.SaveChangesAsync(ct);
    }

    private async Task SeedStaffAsync(Guid tenantId, string tenantSlug, string password, CancellationToken ct)
    {
        var roles = await db.Roles.ToListAsync(ct);
        foreach (var definition in TenantPermissionCatalog.DefaultRoles)
        {
            var role = roles.SingleOrDefault(x => x.Code == definition.Code);
            if (role is null) continue;
            var email = $"demo.{definition.Code}@{tenantSlug}.local";
            var normalized = email.ToUpperInvariant();
            var user = await db.Users.SingleOrDefaultAsync(x => x.NormalizedEmail == normalized, ct);
            if (user is null)
            {
                user = new User
                {
                    TenantId = tenantId, Email = email, NormalizedEmail = normalized,
                    FullName = $"Demo {definition.Name}", UserType = UserType.Staff, IsActive = true
                };
                user.PasswordHash = staffHasher.HashPassword(user, password);
                db.Users.Add(user);
                await db.SaveChangesAsync(ct);
            }
            if (!await db.UserRoles.AnyAsync(x => x.UserId == user.Id && x.RoleId == role.Id, ct))
                db.UserRoles.Add(new UserRole { TenantId = tenantId, UserId = user.Id, RoleId = role.Id });
            if (!await db.UserBranches.AnyAsync(x => x.UserId == user.Id, ct) && await db.Branches.OrderBy(x => x.Code).FirstOrDefaultAsync(ct) is { } branch)
                db.UserBranches.Add(new UserBranch { TenantId = tenantId, UserId = user.Id, BranchId = branch.Id });
        }
        await db.SaveChangesAsync(ct);
    }

    private async Task SeedOrdersAsync(Guid tenantId, Customer customer, string orderPrefix, CancellationToken ct)
    {
        var branches = await db.Branches.OrderBy(x => x.Code).ToListAsync(ct);
        var products = await db.Products.OrderBy(x => x.Sku).ToListAsync(ct);
        if (branches.Count == 0 || products.Count == 0) return;
        var slots = await db.TimeSlots.Where(x => x.IsActive).OrderBy(x => x.StartsAt).ToListAsync(ct);

        var cart = await db.Carts.SingleOrDefaultAsync(x => x.CustomerId == customer.Id, ct);
        if (cart is null)
        {
            cart = new Cart { CustomerId = customer.Id, BranchId = branches[0].Id, FulfilmentType = "pickup" };
            db.Carts.Add(cart);
            await db.SaveChangesAsync(ct);
        }

        // Seed the complete status matrix in each tenant for the shared cross-tenant demo account.
        var statuses = Enum.GetValues<OrderStatus>();
        var existingNumbers = (await db.Orders.Select(x => x.OrderNumber).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var now = DateTime.UtcNow;
        var index = 0;
        for (var statusIndex = 0; statusIndex < statuses.Length; statusIndex++)
        for (var fulfilmentIndex = 0; fulfilmentIndex < 2; fulfilmentIndex++, index++)
        {
            var status = statuses[statusIndex];
            var fulfilmentType = fulfilmentIndex == 0 ? "pickup" : "delivery";
            var branch = fulfilmentType == "delivery"
                ? branches.FirstOrDefault(x => x.AcceptsDelivery)
                : branches[index % branches.Count];
            if (branch is null) continue;
            var product = products[index % products.Count];
            var slot = slots.FirstOrDefault(x => x.BranchId == branch.Id);
            if (slot is null) continue;
            var orderNumber = $"{orderPrefix}-{tenantId.ToString("N")[..6].ToUpperInvariant()}-{(int)status:00}-{fulfilmentType.ToUpperInvariant()}";
            if (existingNumbers.Contains(orderNumber)) continue;
            var subtotal = 18000m + index % 7 * 4250m;
            var deliveryFee = fulfilmentType == "delivery" ? 2500m : 0m;
            var tax = decimal.Round(subtotal * 0.075m, 2, MidpointRounding.AwayFromZero);
            var total = subtotal + deliveryFee + tax;
            var orderDate = now.AddDays(-((index * 3) % 28));
            var requestedDate = status is OrderStatus.Delivered or OrderStatus.Collected or OrderStatus.Completed or OrderStatus.Refunded or OrderStatus.OutForDelivery
                ? DateOnly.FromDateTime(now.AddDays(-1 - index % 8))
                : DateOnly.FromDateTime(now.AddDays(10 + index));
            var deliveryZoneId = fulfilmentType == "delivery"
                ? await db.BranchDeliveryZones.Where(x => x.BranchId == branch.Id).Select(x => (Guid?)x.DeliveryZoneId).FirstOrDefaultAsync(ct)
                : null;
            var order = new Order
            {
                TenantId = tenantId, OrderNumber = orderNumber, IdempotencyKey = $"{orderPrefix.ToLowerInvariant()}-seed-{(int)status}-{fulfilmentType}",
                IdempotencyScopeHash = Hash($"{orderPrefix.ToLowerInvariant()}-customer:{customer.Id}"), CheckoutRequestHash = Hash(orderNumber),
                CustomerId = customer.Id, SourceCartId = cart.Id, BranchId = branch.Id, DeliveryZoneId = deliveryZoneId,
                Channel = new[] { "Web", "WalkIn", "WhatsApp", "Instagram", "Phone" }[index % 5], FulfilmentType = fulfilmentType,
                RequestedDate = requestedDate, TimeSlotId = slot.Id,
                Status = status, Subtotal = subtotal, DeliveryFee = deliveryFee, TaxTotal = tax, GrandTotal = total,
                PaymentExpiresAtUtc = status is OrderStatus.Draft or OrderStatus.PendingPayment ? now.AddDays(1) : null,
                RecipientName = customer.Name, RecipientPhone = customer.Phone,
                DeliveryAddressSnapshot = fulfilmentType == "delivery" ? "12 Demo Avenue, Lagos" : null
            };
            var confirmedAmount = status switch
            {
                OrderStatus.Confirmed => 5000m,
                OrderStatus.InProduction or OrderStatus.QualityCheck or OrderStatus.ReadyForCollection or OrderStatus.OutForDelivery or
                    OrderStatus.Delivered or OrderStatus.Collected or OrderStatus.Completed or OrderStatus.Refunded => total,
                _ => 0m
            };
            order.ApplyPaymentTotals(confirmedAmount, status == OrderStatus.Refunded ? confirmedAmount : 0m);
            db.Orders.Add(order);
            await db.SaveChangesAsync(ct);
            // SaveChanges stamps CreatedAt for inserted entities; update it after insertion so report charts cover several weeks.
            order.CreatedAt = orderDate;
            db.Entry(order).Property(x => x.CreatedAt).IsModified = true;
            var groups = await db.OptionGroups.Where(x => x.ProductId == product.Id).OrderBy(x => x.SortOrder).ToListAsync(ct);
            var values = await db.OptionValues.Where(x => groups.Select(group => group.Id).Contains(x.OptionGroupId))
                .OrderBy(x => x.SortOrder).ToListAsync(ct);
            var item = new OrderItem
            {
                TenantId = tenantId, OrderId = order.Id, ProductId = product.Id, ProductNameSnapshot = product.Name,
                ProductSlugSnapshot = product.Slug, Quantity = 1, UnitPriceSnapshot = subtotal, LineTotalSnapshot = subtotal,
                DepositPercentSnapshot = 20m, MessageOnCake = "Demo order"
            };
            db.OrderItems.Add(item);
            foreach (var group in groups)
            {
                var value = values.FirstOrDefault(x => x.OptionGroupId == group.Id);
                if (value is not null) db.OrderItemOptions.Add(new OrderItemOption
                {
                    TenantId = tenantId, OrderItemId = item.Id, OptionValueId = value.Id,
                    GroupNameSnapshot = group.Name, ValueNameSnapshot = value.Label, KindSnapshot = group.Kind.ToString(),
                    PriceAdjustmentSnapshot = value.PriceDelta ?? 0m
                });
            }
            if (status != OrderStatus.Draft)
                db.OrderStatusHistory.Add(new OrderStatusHistory { TenantId = tenantId, OrderId = order.Id,
                    PreviousStatus = OrderStatus.Draft, NewStatus = status, ActorType = "System", Reason = "Demo seed status",
                    ChangedAtUtc = now.AddMinutes(-1) });
            db.OrderStatusHistory.Add(new OrderStatusHistory { TenantId = tenantId, OrderId = order.Id,
                NewStatus = OrderStatus.Draft, ActorType = "System", Reason = "Demo order placed", ChangedAtUtc = now.AddMinutes(-2) });
            await SeedPaymentAsync(order, customer, index, status, total, orderDate, ct);
            await db.SaveChangesAsync(ct);
        }
        if (branches.Count >= 3 && orderPrefix == "DEMO")
            await SeedBranchReportOrdersAsync(tenantId, customer, cart, branches, products, slots, statuses.Length, now, ct);
    }

    private async Task SeedBranchReportOrdersAsync(Guid tenantId, Customer customer, Cart cart, IReadOnlyList<Branch> branches,
        IReadOnlyList<Product> products, IReadOnlyList<TimeSlot> slots, int firstIndex, DateTime now, CancellationToken ct)
    {
        for (var branchIndex = 0; branchIndex < branches.Count; branchIndex++)
        {
            var branch = branches[branchIndex];
            var orderNumber = $"DEMO-REPORT-{tenantId.ToString("N")[..6].ToUpperInvariant()}-{branch.Code}";
            if (await db.Orders.AnyAsync(x => x.OrderNumber == orderNumber, ct)) continue;
            var product = products[branchIndex % products.Count];
            var slot = slots.FirstOrDefault(x => x.BranchId == branch.Id);
            if (slot is null) continue;
            var orderDate = now.AddDays(-7 - branchIndex * 5);
            var subtotal = 31500m + branchIndex * 9750m;
            var deliveryFee = branch.AcceptsDelivery && branchIndex == 1 ? 2500m : 0m;
            var tax = decimal.Round(subtotal * 0.075m, 2, MidpointRounding.AwayFromZero);
            var total = subtotal + deliveryFee + tax;
            var order = new Order
            {
                TenantId = tenantId, OrderNumber = orderNumber, IdempotencyKey = $"demo-seed-report-{branch.Code}",
                IdempotencyScopeHash = Hash($"demo-customer:{customer.Id}"), CheckoutRequestHash = Hash(orderNumber),
                CustomerId = customer.Id, SourceCartId = cart.Id, BranchId = branch.Id,
                Channel = new[] { "Web", "WhatsApp", "WalkIn" }[branchIndex % 3],
                FulfilmentType = deliveryFee > 0 ? "delivery" : "pickup", RequestedDate = DateOnly.FromDateTime(orderDate.AddDays(-1)),
                TimeSlotId = slot.Id, Status = OrderStatus.Completed, Subtotal = subtotal, DeliveryFee = deliveryFee,
                TaxTotal = tax, GrandTotal = total, RecipientName = customer.Name, RecipientPhone = customer.Phone,
                DeliveryAddressSnapshot = deliveryFee > 0 ? "12 Demo Avenue, Lagos" : null, ClosedAt = orderDate,
                ClosedBy = "Demo seed", PaymentExpiresAtUtc = null
            };
            order.ApplyPaymentTotals(total, 0m);
            db.Orders.Add(order);
            await db.SaveChangesAsync(ct);
            order.CreatedAt = orderDate;
            db.Entry(order).Property(x => x.CreatedAt).IsModified = true;
            db.OrderItems.Add(new OrderItem
            {
                TenantId = tenantId, OrderId = order.Id, ProductId = product.Id, ProductNameSnapshot = product.Name,
                ProductSlugSnapshot = product.Slug, Quantity = 1, UnitPriceSnapshot = subtotal, LineTotalSnapshot = subtotal,
                DepositPercentSnapshot = 20m, MessageOnCake = "Demo branch report order"
            });
            db.OrderStatusHistory.Add(new OrderStatusHistory { TenantId = tenantId, OrderId = order.Id,
                PreviousStatus = OrderStatus.Delivered, NewStatus = OrderStatus.Completed, ActorType = "System",
                Reason = "Demo branch report completion", ChangedAtUtc = orderDate });
            await SeedPaymentAsync(order, customer, firstIndex + branchIndex, OrderStatus.Completed, total, orderDate, ct);
            await db.SaveChangesAsync(ct);
        }
    }

    private async Task SeedPaymentAsync(Order order, Customer customer, int index, OrderStatus status, decimal total, DateTime paidAt, CancellationToken ct)
    {
        var paymentState = status switch
        {
            OrderStatus.PendingPayment => PaymentState.Pending,
            OrderStatus.PaymentReview => PaymentState.PendingReview,
            OrderStatus.Cancelled => PaymentState.Failed,
            _ when status != OrderStatus.Draft => PaymentState.Confirmed,
            _ => (PaymentState?)null
        };
        if (!paymentState.HasValue) return;
        var amount = status switch { OrderStatus.Confirmed => Math.Min(5000m, total), _ => total };
        var method = new[] { PaymentMethod.Gateway, PaymentMethod.BankTransfer, PaymentMethod.Cash, PaymentMethod.Pos }[index % 4];
        db.Payments.Add(new Payment
        {
            TenantId = order.TenantId, OrderId = order.Id, CustomerId = customer.Id,
            Method = method, Provider = method == PaymentMethod.Gateway ? "demo" : "manual-demo", Reference = $"{order.OrderNumber}-PAY",
            IdempotencyKey = $"demo-payment-{order.OrderNumber}", IdempotencyScopeHash = Hash($"demo:{customer.Id}"),
            RequestHash = Hash(order.OrderNumber), Amount = amount, Currency = "NGN", Status = paymentState.Value,
            InitiatedAtUtc = paidAt.AddMinutes(-1), ConfirmedAtUtc = paymentState == PaymentState.Confirmed ? paidAt : null,
            FailureReason = paymentState == PaymentState.Failed ? "Demo failed payment attempt" : null
        });
        await Task.CompletedTask;
    }

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
}
