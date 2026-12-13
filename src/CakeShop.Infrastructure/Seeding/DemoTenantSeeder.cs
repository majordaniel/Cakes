using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using CakeShop.Infrastructure.Finance;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;

namespace CakeShop.Infrastructure.Seeding;

public sealed class DemoTenantSeeder(AppDbContext db, TenantContext tenantContext, ITenantDomainResolver domainResolver,
    IHostEnvironment environment)
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        DemoSeedGuard.RequireDevelopment(environment);
        await SeedMasterTenantAsync(cancellationToken);
        await SeedTenantAsync("XYZ Cakes & Pastries", "cakes-cream-demo", "xyz.localhost", "cakesandcream.local", "#8B2942", cancellationToken);
        await SeedTenantAsync("ABC Bakery & Confectionery", "sugar-bloom-demo", "abc.localhost", "sugarbloom.local", "#27655A", cancellationToken);
    }

    private async Task SeedMasterTenantAsync(CancellationToken cancellationToken)
    {
        var tenant = await db.Tenants.SingleOrDefaultAsync(x => x.IsMaster, cancellationToken);
        if (tenant is null)
        {
            tenant = new Tenant
            {
                Name = "CakeShop Platform",
                Slug = "cakeshop-master",
                IsMaster = true,
                TimeZone = "Africa/Lagos",
                Currency = "NGN"
            };
            db.Tenants.Add(tenant);
            await db.SaveChangesAsync(cancellationToken);
        }

        tenantContext.Set("localhost", tenant.Id, isPlatformContext: true);
        var domain = await db.TenantDomains.IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.Host == "localhost" && !x.IsDeleted, cancellationToken);
        if (domain is null)
            db.TenantDomains.Add(new TenantDomain
            {
                TenantId = tenant.Id,
                Host = "localhost",
                IsPrimary = true,
                IsVerified = true,
                SslStatus = "Active"
            });
        else if (domain.TenantId != tenant.Id)
            throw new InvalidOperationException("The localhost domain is already assigned to a non-master tenant.");

        await db.SaveChangesAsync(cancellationToken);
        domainResolver.Invalidate("localhost");
    }

    private async Task SeedTenantAsync(string name, string slug, string host, string legacyHost,
        string primaryColor, CancellationToken cancellationToken)
    {
        var tenant = await db.Tenants.SingleOrDefaultAsync(x => x.Slug == slug, cancellationToken);
        if (tenant is null)
        {
            tenant = new Tenant { Name = name, Slug = slug, TimeZone = "Africa/Lagos", Currency = "NGN" };
            db.Tenants.Add(tenant);
            await db.SaveChangesAsync(cancellationToken);
        }
        else if (!string.Equals(tenant.Name, name, StringComparison.Ordinal))
        {
            tenant.Name = name;
        }

        tenantContext.Set(host, tenant.Id);
        // Platform seeding checks globally unique domains before a tenant scope can be established.
        var domain = await db.TenantDomains.IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.Host == host && !x.IsDeleted, cancellationToken);
        if (domain is null)
        {
            domain = await db.TenantDomains.IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.TenantId == tenant.Id && x.Host == legacyHost && !x.IsDeleted, cancellationToken);
            if (domain is not null)
            {
                domain.Host = host;
                domain.IsPrimary = true;
                domain.IsVerified = true;
                domain.SslStatus = "Active";
            }
        }
        if (domain is null)
            db.TenantDomains.Add(new TenantDomain { TenantId = tenant.Id, Host = host, IsPrimary = true, IsVerified = true, SslStatus = "Active" });
        else if (domain.TenantId != tenant.Id)
            throw new InvalidOperationException($"The {host} domain is already assigned to another tenant.");
        var legacyDomain = await db.TenantDomains.IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.TenantId == tenant.Id && x.Host == legacyHost && !x.IsDeleted, cancellationToken);
        if (legacyDomain is not null)
        {
            legacyDomain.IsDeleted = true;
            legacyDomain.DeletedAt = DateTime.UtcNow;
        }
        var theme = await db.TenantThemes.SingleOrDefaultAsync(cancellationToken);
        if (theme is null)
            db.TenantThemes.Add(new TenantTheme { TenantId = tenant.Id, PrimaryColor = primaryColor,
                SecondaryColor = slug == "cakes-cream-demo" ? "#F7E8E5" : "#E5F1E9", SeoTitle = name,
                SeoDescription = $"Handcrafted cakes and pastries from {name}." });
        else
        {
            theme.PrimaryColor = primaryColor;
            theme.SecondaryColor = slug == "cakes-cream-demo" ? "#F7E8E5" : "#E5F1E9";
            theme.SeoTitle = name;
            theme.SeoDescription = $"Handcrafted cakes and pastries from {name}.";
        }
        var storefrontName = await db.TenantSettings.SingleOrDefaultAsync(x => x.Key == "StorefrontName", cancellationToken);
        if (storefrontName is null)
            db.TenantSettings.Add(new TenantSetting { TenantId = tenant.Id, Key = "StorefrontName", Value = name });
        else
            storefrontName.Value = name;
        if (!await db.TenantSettings.AnyAsync(x => x.Key == "AllowGuestCheckout", cancellationToken))
            db.TenantSettings.Add(new TenantSetting { TenantId = tenant.Id, Key = "AllowGuestCheckout", Value = "false" });
        await SeedSettingAsync("CancellationCutoffHours", "24", cancellationToken);
        await SeedSettingAsync("CancellationRefundPolicy", "Full", cancellationToken);
        await SeedSettingAsync("CancellationFeePercentage", "0", cancellationToken);
        await SeedSettingAsync("StoreCreditEnabled", "false", cancellationToken);
        await SeedSettingAsync("RefundOwnerApprovalThreshold", "0", cancellationToken);
        await SeedSettingAsync("ExpenseApprovalLimit", "100000", cancellationToken);
        await SeedSettingAsync("CashUpVarianceApprovalThreshold", "5000", cancellationToken);
        await SeedSettingAsync("AutoCloseAfterHours", "48", cancellationToken);
        await SeedSettingAsync("Notifications.BirthdayReminderDays", "7", cancellationToken);
        await SeedSettingAsync("Notifications.AbandonedCartRemindersEnabled", "false", cancellationToken);
        await SeedSettingAsync("Notifications.AbandonedCartReminderAfterHours", "24", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await LedgerService.SeedChartAsync(db, tenant.Id, cancellationToken);
        await SeedExpenseCategoriesAsync(tenant.Id, cancellationToken);
        await SeedBusinessSetupAsync(tenant.Id, name, cancellationToken);
        await SeedCatalogAsync(tenant.Id, cancellationToken);
        domainResolver.Invalidate(host);
        domainResolver.Invalidate(legacyHost);
    }

    private async Task SeedSettingAsync(string key, string value, CancellationToken cancellationToken)
    {
        if (!await db.TenantSettings.AnyAsync(x => x.Key == key, cancellationToken))
            db.TenantSettings.Add(new TenantSetting { Key = key, Value = value });
    }

    private async Task SeedExpenseCategoriesAsync(Guid tenantId, CancellationToken ct)
    {
        if (await db.ExpenseCategories.AnyAsync(ct)) return;
        var categories = new (string Name, string Code)[]
        {
            ("Ingredients", "ingredients"), ("Packaging", "packaging"), ("Payroll", "payroll"),
            ("Utilities", "utilities"), ("Delivery", "delivery"), ("Marketing", "marketing"),
            ("Maintenance", "maintenance"), ("Other", "other")
        };
        db.ExpenseCategories.AddRange(categories.Select(x => new ExpenseCategory
            { TenantId = tenantId, Name = x.Name, Code = x.Code, IsActive = true }));
        await db.SaveChangesAsync(ct);
    }

    private async Task SeedBusinessSetupAsync(Guid tenantId, string tenantName, CancellationToken cancellationToken)
    {
        if (await db.Branches.AnyAsync(cancellationToken)) return;
        var branches = new[]
        {
            new Branch { TenantId = tenantId, Name = $"{tenantName} — Ikeja", Code = "IKEJA", Address = "Ikeja, Lagos", Phone = "+2348000000101", AcceptsPickup = true, AcceptsDelivery = true },
            new Branch { TenantId = tenantId, Name = $"{tenantName} — Lekki", Code = "LEKKI", Address = "Lekki, Lagos", Phone = "+2348000000102", AcceptsPickup = true, AcceptsDelivery = true },
            new Branch { TenantId = tenantId, Name = $"{tenantName} — Surulere", Code = "SURULERE", Address = "Surulere, Lagos", Phone = "+2348000000103", AcceptsPickup = true, AcceptsDelivery = false }
        };
        var zones = new[]
        {
            new DeliveryZone { TenantId = tenantId, Name = "Ikeja & Mainland", Code = "IKEJA-MAINLAND", Fee = 2500m, FreeAbove = 50000m, MinOrder = 5000m, AreasJson = "[\"Ikeja\",\"Maryland\"]" },
            new DeliveryZone { TenantId = tenantId, Name = "Lekki & Island", Code = "LEKKI-ISLAND", Fee = 4000m, FreeAbove = 75000m, MinOrder = 7500m, AreasJson = "[\"Lekki\",\"Victoria Island\"]" },
            new DeliveryZone { TenantId = tenantId, Name = "Surulere & West", Code = "SURULERE-WEST", Fee = 3000m, MinOrder = 5000m, AreasJson = "[\"Surulere\",\"Mushin\"]" }
        };
        db.Branches.AddRange(branches);
        db.DeliveryZones.AddRange(zones);
        foreach (var (branch, index) in branches.Select((branch, index) => (branch, index)))
        {
            foreach (var day in Enum.GetValues<DayOfWeek>())
            {
                var closed = day == DayOfWeek.Sunday;
                db.BranchOpeningHours.Add(new BranchOpeningHours { TenantId = tenantId, BranchId = branch.Id, DayOfWeek = day,
                    IsClosed = closed, OpensAt = closed ? null : new TimeOnly(8, 0), ClosesAt = closed ? null : new TimeOnly(18, 0) });
                if (!closed) db.BranchCapacities.Add(new BranchCapacity { TenantId = tenantId, BranchId = branch.Id, DefaultDayOfWeek = day, CapacityUnits = 40 + index * 10 });
            }
            db.BranchHolidays.Add(new BranchHoliday { TenantId = tenantId, BranchId = branch.Id, Name = "New Year's Day", StartsOn = new DateOnly(DateTime.UtcNow.Year + 1, 1, 1), EndsOn = new DateOnly(DateTime.UtcNow.Year + 1, 1, 1) });
            db.BranchDeliveryZones.Add(new BranchDeliveryZone { TenantId = tenantId, BranchId = branch.Id, DeliveryZoneId = zones[index].Id });
            foreach (var (start, end) in new[] { (new TimeOnly(9, 0), new TimeOnly(12, 0)), (new TimeOnly(12, 0), new TimeOnly(15, 0)), (new TimeOnly(15, 0), new TimeOnly(18, 0)) })
                db.TimeSlots.Add(new TimeSlot { TenantId = tenantId, BranchId = branch.Id, StartsAt = start, EndsAt = end, MaxOrders = 12, IsActive = true });
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedCatalogAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var tenantSlug = await db.Tenants.Where(x => x.Id == tenantId).Select(x => x.Slug).SingleAsync(cancellationToken);
        var prefix = tenantSlug == "cakes-cream-demo" ? "xyz" : "abc";
        var categoryNames = tenantSlug == "cakes-cream-demo"
            ? new[] { "Signature Cakes", "Celebration Cakes", "Cupcakes", "Fresh Pastries", "Cookies", "Seasonal Treats" }
            : new[] { "Celebration Bakes", "Party Cakes", "Cupcake Boxes", "Savory & Sweet", "Tea Biscuits", "Festive Specials" };
        var descriptions = tenantSlug == "cakes-cream-demo"
            ? new[] { "Vanilla bean", "Dark chocolate", "Red velvet", "Lemon zest", "Carrot and walnut", "Strawberry cream", "Mocha swirl", "Coconut cloud", "Pineapple upside-down", "Salted caramel", "Banana spice", "Cookies and cream", "Blueberry crumb", "Classic butter", "Cinnamon sugar", "Honey almond", "Double chocolate", "Ginger snap", "Orange blossom", "Peanut butter", "Mango passion", "Coffee walnut", "Raspberry rose", "Golden celebration" }
            : new[] { "Honey sponge", "Koko cocoa", "Tropical velvet", "Citrus butter", "Spiced garden", "Berry chiffon", "Espresso cream", "Coconut milk", "Caramel pineapple", "Sea-salt fudge", "Plantain spice", "Cream biscuit", "Blueberry yoghurt", "Golden butter", "Cardamom sugar", "Honey almond", "Triple chocolate", "Ginger coconut", "Orange zest", "Peanut crunch", "Mango sunshine", "Coffee pecan", "Raspberry hibiscus", "Palm-wine fruit" };
        var existingCategories = await db.Categories.OrderBy(x => x.SortOrder).ThenBy(x => x.Name).ToListAsync(cancellationToken);
        var categories = new List<Category>();
        for (var i = 0; i < categoryNames.Length; i++)
        {
            var targetSlug = $"{prefix}-{Slug(categoryNames[i])}";
            var category = existingCategories.FirstOrDefault(x => x.Slug == targetSlug)
                ?? existingCategories.ElementAtOrDefault(i);
            if (category is null)
            {
                category = new Category { TenantId = tenantId, SortOrder = i };
                db.Categories.Add(category);
                existingCategories.Add(category);
            }
            category.Name = categoryNames[i];
            category.Slug = targetSlug;
            category.IsActive = true;
            category.ParentCategoryId = i == 0 ? null : categories[0].Id;
            category.SeoTitle = category.Name;
            categories.Add(category);
        }
        await db.SaveChangesAsync(cancellationToken);

        var branches = await db.Branches.OrderBy(x => x.Code).ToListAsync(cancellationToken);
        for (var index = 0; index < descriptions.Length; index++)
        {
            var sku = $"{prefix.ToUpperInvariant()}-DEMO-{index + 1:000}";
            var product = await db.Products.SingleOrDefaultAsync(x => x.Sku == sku, cancellationToken);
            if (product is null)
            {
                // Adopt the original twelve local demo products in place so old order snapshots remain linked.
                var legacySku = $"DEMO-{index + 1:000}";
                product = await db.Products.SingleOrDefaultAsync(x => x.Sku == legacySku, cancellationToken);
                if (product is not null) product.Sku = sku;
                else { product = new Product { TenantId = tenantId, Sku = sku }; db.Products.Add(product); }
            }
            product.Name = $"{(tenantSlug == "cakes-cream-demo" ? "XYZ" : "ABC")} {descriptions[index]} {new[] { "Cake", "Cake", "Cupcake Box", "Bake Box", "Biscuit Box", "Seasonal Box" }[Math.Min(index / 4, 5)]}";
            product.Slug = $"{prefix}-{Slug(descriptions[index])}-{index + 1:00}";
            product.ShortDescription = $"A locally crafted {descriptions[index].ToLowerInvariant()} favourite, baked fresh by {categoryNames[Math.Min(index / 4, 5)]}.";
            product.Description = product.ShortDescription;
            product.BasePrice = 6500m + (index * 1375m);
            product.LeadTimeHours = index % 6 == 0 ? 48 : 24;
            product.ProductionUnits = index % 5 == 0 ? 2 : 1;
            product.IsActive = true;
            product.IsFeatured = index < 4;
            product.AllowCustomMessage = index < 16;
            product.MaxMessageLength = product.AllowCustomMessage ? 200 : 0;
            product.AllowReferenceImage = index < 12;
            product.AllergenInfo = (index % 3) switch { 0 => "Contains milk and eggs.", 1 => "Contains wheat and gluten.", _ => "May contain nuts." };
            product.SeoTitle = product.Name;
            product.SeoDescription = product.ShortDescription;
            await db.SaveChangesAsync(cancellationToken);

            var categoryIds = index < 4 ? new[] { categories[0].Id, categories[1].Id } : [categories[Math.Min(index / 4 + 1, 5)].Id];
            var mappings = await db.ProductCategories.Where(x => x.ProductId == product.Id).ToListAsync(cancellationToken);
            db.ProductCategories.RemoveRange(mappings.Where(x => !categoryIds.Contains(x.CategoryId)));
            foreach (var categoryId in categoryIds.Where(id => mappings.All(x => x.CategoryId != id)))
                db.ProductCategories.Add(new ProductCategory { TenantId = tenantId, ProductId = product.Id, CategoryId = categoryId });
            await db.SaveChangesAsync(cancellationToken);

            if (!await db.ProductImages.AnyAsync(x => x.ProductId == product.Id, cancellationToken))
            {
                var imageBase = $"/uploads/tenants/{tenantId:N}/catalog/products/{product.Id:N}/demo";
                db.ProductImages.Add(new ProductImage { TenantId = tenantId, ProductId = product.Id,
                    StorageKey = $"tenants/{tenantId:N}/catalog/products/{product.Id:N}/demo.svg",
                    ThumbUrl = $"{imageBase}.svg", MediumUrl = $"{imageBase}.svg", LargeUrl = $"{imageBase}.svg",
                    AltText = product.Name, IsPrimary = true });
            }
            await SeedProductOptionsAsync(tenantId, product, branches, cancellationToken);
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedProductOptionsAsync(Guid tenantId, Product product, IReadOnlyList<Branch> branches, CancellationToken ct)
    {
        var groups = await db.OptionGroups.Where(x => x.ProductId == product.Id).OrderBy(x => x.SortOrder).ToListAsync(ct);
        if (groups.Count == 0)
        {
            groups =
            [
                new OptionGroup { TenantId = tenantId, ProductId = product.Id, Kind = Domain.Enums.OptionGroupKind.Variety, Name = "Variety", SelectionType = Domain.Enums.OptionSelectionType.SingleSelect, DisplayStyle = Domain.Enums.OptionDisplayStyle.Chips, IsRequired = true, SortOrder = 0 },
                new OptionGroup { TenantId = tenantId, ProductId = product.Id, Kind = Domain.Enums.OptionGroupKind.Colour, Name = "Colour", SelectionType = Domain.Enums.OptionSelectionType.SingleSelect, DisplayStyle = Domain.Enums.OptionDisplayStyle.Swatch, IsRequired = true, SortOrder = 1 },
                new OptionGroup { TenantId = tenantId, ProductId = product.Id, Kind = Domain.Enums.OptionGroupKind.Size, Name = "Size", SelectionType = Domain.Enums.OptionSelectionType.SingleSelect, DisplayStyle = Domain.Enums.OptionDisplayStyle.Dropdown, IsRequired = true, SortOrder = 2 }
            ];
            db.OptionGroups.AddRange(groups);
            db.OptionValues.AddRange(
                new OptionValue { TenantId = tenantId, OptionGroupId = groups[0].Id, Label = "Vanilla", IsDefault = true },
                new OptionValue { TenantId = tenantId, OptionGroupId = groups[0].Id, Label = "Chocolate", PriceDelta = 1500m, SortOrder = 1 },
                new OptionValue { TenantId = tenantId, OptionGroupId = groups[1].Id, Label = "Cream", ColourHex = "#FFF4D6", IsDefault = true },
                new OptionValue { TenantId = tenantId, OptionGroupId = groups[1].Id, Label = "Berry", ColourHex = tenantId.ToString("N")[..1] == "a" ? "#2D806C" : "#D96C8C", PriceDelta = 500m, SortOrder = 1 },
                new OptionValue { TenantId = tenantId, OptionGroupId = groups[2].Id, Label = "8 servings", IsDefault = true },
                new OptionValue { TenantId = tenantId, OptionGroupId = groups[2].Id, Label = "16 servings", PriceDelta = 7000m, ProductionUnitsDelta = 1, SortOrder = 1 });
        }
        await db.SaveChangesAsync(ct);
        var addOns = new[]
        {
            (Name: "Birthday message plaque", Price: 1500m), (Name: "Candle set", Price: 800m), (Name: "Gift wrap", Price: 1200m)
        };
        foreach (var definition in addOns)
        {
            var addOn = await db.AddOns.SingleOrDefaultAsync(x => x.Name == definition.Name, ct);
            if (addOn is null)
            {
                addOn = new AddOn { TenantId = tenantId, Name = definition.Name, Description = $"Add {definition.Name.ToLowerInvariant()} to your order.", Price = definition.Price };
                db.AddOns.Add(addOn);
                await db.SaveChangesAsync(ct);
            }
            if (!await db.ProductAddOns.AnyAsync(x => x.ProductId == product.Id && x.AddOnId == addOn.Id, ct))
                db.ProductAddOns.Add(new ProductAddOn { TenantId = tenantId, ProductId = product.Id, AddOnId = addOn.Id, IsAvailable = true, SortOrder = addOns.ToList().FindIndex(x => x.Name == definition.Name) });
        }
        foreach (var (branch, index) in branches.Select((branch, index) => (branch, index)))
            if (!await db.BranchProducts.AnyAsync(x => x.ProductId == product.Id && x.BranchId == branch.Id, ct))
                db.BranchProducts.Add(new BranchProduct { TenantId = tenantId, ProductId = product.Id, BranchId = branch.Id,
                    IsAvailable = true, PriceOverride = index == 1 && product.BasePrice >= 30000m ? product.BasePrice + 750m : null });
    }

    private static string Slug(string value) => string.Join('-', value.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
}
