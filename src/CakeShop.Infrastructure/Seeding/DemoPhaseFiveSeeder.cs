using System.Text.Json;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;

namespace CakeShop.Infrastructure.Seeding;

/// <summary>Seeds the repeatable inventory, promotion, CMS and customer-care records used by Phase 5 demos.</summary>
public sealed class DemoPhaseFiveSeeder(AppDbContext db, TenantContext tenant, IHostEnvironment environment)
{
    private static readonly (string Slug, string Host, string Prefix)[] DemoTenants =
    [
        ("cakes-cream-demo", "xyz.localhost", "XYZ"),
        ("sugar-bloom-demo", "abc.localhost", "ABC")
    ];

    public async Task SeedAsync(CancellationToken ct)
    {
        DemoSeedGuard.RequireDevelopment(environment);
        var original = (tenant.Host, tenant.TenantId, tenant.IsPlatformContext, tenant.IsCustomerHubContext);
        try
        {
            tenant.Set(null, null, isPlatformContext: true);
            var tenants = await db.Tenants.Where(x => DemoTenants.Select(d => d.Slug).Contains(x.Slug)).ToListAsync(ct);
            foreach (var item in tenants)
            {
                var demo = DemoTenants.Single(x => x.Slug == item.Slug);
                tenant.Set(demo.Host, item.Id);
                await SeedTenantAsync(item.Id, demo.Prefix, ct);
            }
        }
        finally { tenant.Set(original.Host, original.TenantId, original.IsPlatformContext, original.IsCustomerHubContext); }
    }

    private async Task SeedTenantAsync(Guid tenantId, string prefix, CancellationToken ct)
    {
        var branches = await db.Branches.OrderBy(x => x.Code).ToListAsync(ct);
        var products = await db.Products.OrderBy(x => x.Sku).Take(4).ToListAsync(ct);
        var customer = await db.Customers.OrderBy(x => x.JoinedAt).FirstOrDefaultAsync(ct);
        var completedOrder = await db.Orders.Where(x => x.Status == OrderStatus.Completed).OrderBy(x => x.OrderNumber).FirstOrDefaultAsync(ct);
        var staff = await db.Users.OrderBy(x => x.Email).FirstOrDefaultAsync(ct);
        if (branches.Count == 0 || products.Count == 0 || customer is null) return;

        var ingredients = await SeedInventoryAsync(tenantId, prefix, branches, products, staff, ct);
        await SeedPromotionsAsync(tenantId, prefix, products, ct);
        await SeedCmsAsync(tenantId, prefix, products, ct);
        await SeedCustomerCareAsync(tenantId, prefix, customer, completedOrder, products[0], staff, ct);
        await db.SaveChangesAsync(ct);
    }

    private async Task<List<Ingredient>> SeedInventoryAsync(Guid tenantId, string prefix, IReadOnlyList<Branch> branches,
        IReadOnlyList<Product> products, User? staff, CancellationToken ct)
    {
        var ingredientSpecs = new[]
        {
            (Name: $"{prefix} Cake Flour", Unit: "kg", Reorder: 10m, Cost: 850m),
            (Name: $"{prefix} Cocoa Powder", Unit: "kg", Reorder: 5m, Cost: 2400m),
            (Name: $"{prefix} Butter", Unit: "kg", Reorder: 8m, Cost: 5200m),
            (Name: $"{prefix} Caster Sugar", Unit: "kg", Reorder: 12m, Cost: 1300m)
        };
        var ingredients = new List<Ingredient>();
        foreach (var spec in ingredientSpecs)
        {
            var ingredient = await db.Ingredients.SingleOrDefaultAsync(x => x.Name == spec.Name, ct);
            if (ingredient is null)
            {
                ingredient = new Ingredient { TenantId = tenantId, Name = spec.Name, Unit = spec.Unit, ReorderLevel = spec.Reorder, CostPerUnit = spec.Cost, Currency = "NGN", IsActive = true };
                db.Ingredients.Add(ingredient);
                await db.SaveChangesAsync(ct);
            }
            ingredients.Add(ingredient);
        }

        var suppliers = new List<Supplier>();
        foreach (var name in new[] { $"{prefix} Baking Supply Co.", $"{prefix} Fresh Ingredients Ltd." })
        {
            var supplier = await db.Suppliers.SingleOrDefaultAsync(x => x.Name == name, ct);
            if (supplier is null)
            {
                supplier = new Supplier { TenantId = tenantId, Name = name, ContactName = "Demo procurement desk", Email = $"orders@{prefix.ToLowerInvariant()}.test", Phone = "+2348000000111", Address = "Lagos", IsActive = true };
                db.Suppliers.Add(supplier);
                await db.SaveChangesAsync(ct);
            }
            suppliers.Add(supplier);
        }

        foreach (var (branch, branchIndex) in branches.Select((x, i) => (x, i)))
            foreach (var (ingredient, ingredientIndex) in ingredients.Select((x, i) => (x, i)))
            {
                var stock = await db.IngredientStocks.SingleOrDefaultAsync(x => x.BranchId == branch.Id && x.IngredientId == ingredient.Id, ct);
                if (stock is null)
                {
                    stock = new IngredientStock { TenantId = tenantId, BranchId = branch.Id, IngredientId = ingredient.Id, Quantity = ingredientIndex == 1 && branchIndex == 0 ? 2m : 20m + ingredientIndex * 3m };
                    db.IngredientStocks.Add(stock);
                }
            }
        await db.SaveChangesAsync(ct);

        var recipe = await db.Recipes.SingleOrDefaultAsync(x => x.Name == $"{prefix} Signature Cake Recipe", ct);
        if (recipe is null)
        {
            recipe = new Recipe { TenantId = tenantId, ProductId = products[0].Id, Name = $"{prefix} Signature Cake Recipe", ProductionUnits = 1m, IsActive = true };
            db.Recipes.Add(recipe);
            await db.SaveChangesAsync(ct);
            db.RecipeLines.AddRange(
                new RecipeLine { TenantId = tenantId, RecipeId = recipe.Id, IngredientId = ingredients[0].Id, QuantityPerProductionUnit = 0.5m },
                new RecipeLine { TenantId = tenantId, RecipeId = recipe.Id, IngredientId = ingredients[2].Id, QuantityPerProductionUnit = 0.25m },
                new RecipeLine { TenantId = tenantId, RecipeId = recipe.Id, IngredientId = ingredients[3].Id, QuantityPerProductionUnit = 0.3m });
        }

        var purchaseSupplier = suppliers[0];
        var purchaseOrder = await db.PurchaseOrders.SingleOrDefaultAsync(x => x.Number == $"PO-{prefix}-DEMO-001", ct);
        if (purchaseOrder is null)
        {
            purchaseOrder = new PurchaseOrder { TenantId = tenantId, BranchId = branches[0].Id, SupplierId = purchaseSupplier.Id, Number = $"PO-{prefix}-DEMO-001", Status = "PartiallyReceived", OrderedDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-3)), ExpectedDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)), Note = "Phase 5 demo purchase order" };
            db.PurchaseOrders.Add(purchaseOrder);
            await db.SaveChangesAsync(ct);
            db.PurchaseOrderLines.AddRange(
                new PurchaseOrderLine { TenantId = tenantId, PurchaseOrderId = purchaseOrder.Id, IngredientId = ingredients[0].Id, QuantityOrdered = 40m, QuantityReceived = 20m, UnitCost = ingredients[0].CostPerUnit },
                new PurchaseOrderLine { TenantId = tenantId, PurchaseOrderId = purchaseOrder.Id, IngredientId = ingredients[1].Id, QuantityOrdered = 12m, QuantityReceived = 12m, UnitCost = ingredients[1].CostPerUnit });
        }

        var transfer = await db.StockTransfers.FirstOrDefaultAsync(x => x.DiscrepancyNote == $"Phase 5 demo transfer {prefix}", ct);
        if (transfer is null && branches.Count > 1)
        {
            transfer = new StockTransfer { TenantId = tenantId, FromBranchId = branches[0].Id, ToBranchId = branches[1].Id, Status = "Discrepancy", CreatedAtUtc = DateTime.UtcNow.AddDays(-1), SentAtUtc = DateTime.UtcNow.AddHours(-20), ReceivedAtUtc = DateTime.UtcNow.AddHours(-18), SentByUserId = staff?.Id, ReceivedByUserId = staff?.Id, DiscrepancyNote = $"Phase 5 demo transfer {prefix}" };
            db.StockTransfers.Add(transfer);
            await db.SaveChangesAsync(ct);
            db.StockTransferLines.Add(new StockTransferLine { TenantId = tenantId, StockTransferId = transfer.Id, IngredientId = ingredients[0].Id, QuantitySent = 10m, QuantityReceived = 9m });
        }

        var count = await db.StockCounts.SingleOrDefaultAsync(x => x.Note == $"Phase 5 demo count {prefix}", ct);
        if (count is null)
        {
            count = new StockCount { TenantId = tenantId, BranchId = branches[0].Id, CountDate = DateOnly.FromDateTime(DateTime.UtcNow), Status = "PendingApproval", CountedByUserId = staff?.Id, Note = $"Phase 5 demo count {prefix}" };
            db.StockCounts.Add(count);
            await db.SaveChangesAsync(ct);
            db.StockCountLines.Add(new StockCountLine { TenantId = tenantId, StockCountId = count.Id, IngredientId = ingredients[0].Id, ExpectedQuantity = 20m, CountedQuantity = 19m });
        }

        var wastage = await db.WastageRecords.AnyAsync(x => x.Reason == $"Phase 5 demo wastage {prefix}", ct);
        if (!wastage) db.WastageRecords.Add(new WastageRecord { TenantId = tenantId, BranchId = branches[0].Id, IngredientId = ingredients[1].Id, Quantity = 0.5m, Reason = $"Phase 5 demo wastage {prefix}", WastedOn = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)), RecordedByUserId = staff?.Id });
        return ingredients;
    }

    private async Task SeedPromotionsAsync(Guid tenantId, string prefix, IReadOnlyList<Product> products, CancellationToken ct)
    {
        var coupon = await db.Coupons.SingleOrDefaultAsync(x => x.Code == $"{prefix}WELCOME", ct);
        if (coupon is null)
        {
            coupon = new Coupon { TenantId = tenantId, Code = $"{prefix}WELCOME", Name = "Welcome celebration", Type = "Percentage", Value = 10m, MinimumOrder = 10000m, StartsAtUtc = DateTime.UtcNow.AddDays(-30), EndsAtUtc = DateTime.UtcNow.AddDays(90), PerCustomerUsageLimit = 1, IsActive = true, BannerText = "Save 10% on your first celebration order." };
            db.Coupons.Add(coupon);
            await db.SaveChangesAsync(ct);
        }
        if (products.Count > 0 && !await db.CouponScopes.AnyAsync(x => x.CouponId == coupon.Id, ct))
            db.CouponScopes.Add(new CouponScope { TenantId = tenantId, CouponId = coupon.Id, ScopeType = "Product", ScopeId = products[0].Id });
        if (!await db.Coupons.AnyAsync(x => x.Code == $"{prefix}FREESHIP", ct))
            db.Coupons.Add(new Coupon { TenantId = tenantId, Code = $"{prefix}FREESHIP", Name = "Free delivery weekend", Type = "FixedAmount", Value = 2500m, MinimumOrder = 25000m, StartsAtUtc = DateTime.UtcNow.AddDays(-5), EndsAtUtc = DateTime.UtcNow.AddDays(30), GlobalUsageLimit = 100, IsActive = true, IsAutoApply = true, BannerText = "Free delivery on qualifying orders." });
    }

    private async Task SeedCmsAsync(Guid tenantId, string prefix, IReadOnlyList<Product> products, CancellationToken ct)
    {
        if (!await db.CmsBanners.AnyAsync(x => x.Title == $"{prefix} celebration season", ct)) db.CmsBanners.Add(new CmsBanner { TenantId = tenantId, Title = $"{prefix} celebration season", Subtitle = "Make every milestone delicious", ImageUrl = "/uploads/demo/celebration.svg", LinkUrl = "/products", Position = "HomeTop", SortOrder = 1, IsPublished = true, PublishAtUtc = DateTime.UtcNow.AddDays(-1) });
        if (!await db.CmsPages.AnyAsync(x => x.Slug == "our-story", ct)) db.CmsPages.Add(new CmsPage { TenantId = tenantId, Title = "Our story", Slug = "our-story", Summary = "Small-batch baking with a big heart.", BodyHtml = "<p>We bake joyful cakes and pastries for Lagos celebrations.</p>", IsPublished = true, PublishAtUtc = DateTime.UtcNow.AddDays(-2), SeoTitle = $"{prefix} bakery story", SeoDescription = "Meet the bakers behind every celebration.", });
        if (!await db.CmsFaqs.AnyAsync(x => x.Question == "How far ahead should I order?", ct)) db.CmsFaqs.Add(new CmsFaq { TenantId = tenantId, Question = "How far ahead should I order?", AnswerHtml = "<p>Most cakes need 24 hours; bespoke designs may need 48 hours.</p>", SortOrder = 1, IsPublished = true });
        if (!await db.CmsBlogPosts.AnyAsync(x => x.Slug == "designing-a-celebration-table", ct)) db.CmsBlogPosts.Add(new CmsBlogPost { TenantId = tenantId, Title = "Designing a celebration table", Slug = "designing-a-celebration-table", Summary = "A simple guide to pairing cakes, cupcakes and pastries.", BodyHtml = "<p>Start with one centrepiece, then build texture and colour around it.</p>", CoverImageUrl = "/uploads/demo/celebration.svg", AuthorName = "The demo bakery team", IsPublished = true, PublishAtUtc = DateTime.UtcNow.AddDays(-3), SeoTitle = "Celebration table ideas", SeoDescription = "Plan a beautiful cake and pastry table." });
        foreach (var product in products.Take(2))
            if (!await db.CmsFeaturedItems.AnyAsync(x => x.Kind == "Product" && x.TargetId == product.Id, ct)) db.CmsFeaturedItems.Add(new CmsFeaturedItem { TenantId = tenantId, Kind = "Product", TargetId = product.Id, Label = "Staff favourite", SortOrder = product == products[0] ? 1 : 2, IsActive = true });
        var settings = await db.CmsSiteSettings.SingleOrDefaultAsync(ct);
        if (settings is null) db.CmsSiteSettings.Add(new CmsSiteSettings { TenantId = tenantId, ContactEmail = $"hello@{prefix.ToLowerInvariant()}.test", ContactPhone = "+2348000000100", ContactAddress = "Lagos, Nigeria", SocialLinksJson = JsonSerializer.Serialize(new[] { new { label = "Instagram", url = "https://instagram.com/demo" } }) });
    }

    private async Task SeedCustomerCareAsync(Guid tenantId, string prefix, Customer customer, Order? completedOrder, Product product, User? staff, CancellationToken ct)
    {
        var birthday = await db.Customers.Where(x => x.Id == customer.Id).Select(x => x.Birthday).SingleAsync(ct);
        if (birthday is null) customer.Birthday = new DateOnly(DateTime.UtcNow.Year, DateTime.UtcNow.AddDays(7).Month, DateTime.UtcNow.AddDays(7).Day);
        if (!await db.CustomerSpecialDates.AnyAsync(x => x.CustomerId == customer.Id && x.Label == "Demo anniversary", ct)) db.CustomerSpecialDates.Add(new CustomerSpecialDate { TenantId = tenantId, CustomerId = customer.Id, Label = "Demo anniversary", Date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10)), IsAnnual = true, ReminderDaysBefore = 7 });
        if (completedOrder is not null && !await db.CustomerReviews.AnyAsync(x => x.OrderId == completedOrder.Id && x.CustomerId == customer.Id, ct)) db.CustomerReviews.Add(new CustomerReview { TenantId = tenantId, CustomerId = customer.Id, OrderId = completedOrder.Id, ProductId = product.Id, Rating = 4, Title = "Beautiful demo cake", Comment = $"A great {prefix} celebration cake.", Status = "Pending" });
        var ticket = await db.CustomerSupportTickets.SingleOrDefaultAsync(x => x.TicketNumber == $"CARE-{prefix}-001", ct);
        if (ticket is null)
        {
            ticket = new CustomerSupportTicket { TenantId = tenantId, CustomerId = customer.Id, OrderId = completedOrder?.Id, TicketNumber = $"CARE-{prefix}-001", Subject = "Demo delivery question", Status = "Open", Priority = "Normal", AssignedToUserId = staff?.Id, SlaDueAtUtc = DateTime.UtcNow.AddHours(24) };
            db.CustomerSupportTickets.Add(ticket);
            await db.SaveChangesAsync(ct);
            db.CustomerSupportMessages.Add(new CustomerSupportMessage { TenantId = tenantId, TicketId = ticket.Id, CustomerId = customer.Id, IsStaffMessage = false, Body = "Please confirm the delivery window for my next celebration order." });
        }
    }
}
