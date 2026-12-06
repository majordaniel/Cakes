using System.Security.Claims;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Inventory;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure.Inventory;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.IntegrationTests.Inventory;

public sealed class InventoryServiceTests
{
    [Fact]
    public async Task ConcurrentStockAdjustmentsAreNotLost()
    {
        var f = await Fixture.CreateAsync();
        var tasks = Enumerable.Range(0, 24).Select(async _ =>
        {
            await using var db = f.NewDb();
            var service = f.Service(db);
            Assert.NotNull(await service.AdjustStockAsync(new(f.Branch.Id, f.Ingredient.Id, 1m, "count"), default));
        });
        await Task.WhenAll(tasks);
        f.Db.ChangeTracker.Clear();
        Assert.Equal(24m, await f.Db.IngredientStocks.Where(x => x.BranchId == f.Branch.Id && x.IngredientId == f.Ingredient.Id).Select(x => x.Quantity).SingleAsync());
        Assert.Equal(24, await f.Db.StockMovements.CountAsync(x => x.Type == "Adjustment"));
    }

    [Fact]
    public async Task TransferRequiresReceiverConfirmationAndRecordsDiscrepancy()
    {
        var f = await Fixture.CreateAsync();
        var destination = new Branch { TenantId = f.TenantId, Name = "Receiver", Code = "REC" };
        f.Db.Branches.Add(destination);
        f.Db.IngredientStocks.Add(new IngredientStock { TenantId = f.TenantId, BranchId = f.Branch.Id, IngredientId = f.Ingredient.Id, Quantity = 10m });
        await f.Db.SaveChangesAsync();
        var service = f.Service(f.Db);
        var draft = await service.CreateTransferAsync(new(f.Branch.Id, destination.Id, null, [new(f.Ingredient.Id, 8m)]), default);
        Assert.NotNull(draft); var line = Assert.Single(draft.Lines);
        var sent = await service.SendTransferAsync(draft.Id, default);
        Assert.Equal("InTransit", sent!.Status);
        Assert.Equal("Discrepancy", (await service.ReceiveTransferAsync(draft.Id, new([new(line.Id, 7m)], "One unit missing"), default))!.Status);
        Assert.Equal("One unit missing", (await f.Db.StockTransfers.SingleAsync(x => x.Id == draft.Id)).DiscrepancyNote);
        Assert.Equal(7m, await f.Db.IngredientStocks.Where(x => x.BranchId == destination.Id).Select(x => x.Quantity).SingleAsync());
        Assert.Equal(2, await f.Db.StockMovements.CountAsync(x => x.Type == "Transfer"));
    }

    [Fact]
    public async Task RecipeDeductionUsesTenantSettingAndPostsProductionMovement()
    {
        var f = await Fixture.CreateAsync();
        var product = new Product { TenantId = f.TenantId, Name = "Test cake", Slug = "test-cake", BasePrice = 100m, ProductionUnits = 2 };
        var item = new OrderItem { TenantId = f.TenantId, ProductId = product.Id, Quantity = 2, ProductNameSnapshot = product.Name, ProductSlugSnapshot = product.Slug };
        var ticket = new ProductionTicket { TenantId = f.TenantId, ProductId = product.Id, OrderItemId = item.Id, BranchId = f.Branch.Id, OrderId = Guid.NewGuid(), ProductNameSnapshot = product.Name, OrderNumberSnapshot = "T-1", Quantity = 2 };
        var recipe = new Recipe { TenantId = f.TenantId, ProductId = product.Id, Name = "Base", ProductionUnits = 1m };
        f.Db.AddRange(product, item, ticket, recipe, new RecipeLine { TenantId = f.TenantId, RecipeId = recipe.Id, IngredientId = f.Ingredient.Id, QuantityPerProductionUnit = 0.5m },
            new TenantSetting { TenantId = f.TenantId, Key = "Inventory.DeductOnProductionReady", Value = "true" },
            new IngredientStock { TenantId = f.TenantId, BranchId = f.Branch.Id, IngredientId = f.Ingredient.Id, Quantity = 20m });
        await f.Db.SaveChangesAsync();
        Assert.True(await f.Service(f.Db).PrepareProductionDeductionAsync(ticket, Guid.NewGuid(), f.UserId, default));
        await f.Db.SaveChangesAsync();
        Assert.Equal(18m, await f.Db.IngredientStocks.Where(x => x.BranchId == f.Branch.Id).Select(x => x.Quantity).SingleAsync());
        Assert.Equal(-2m, await f.Db.StockMovements.Where(x => x.Type == "Production").Select(x => x.Quantity).SingleAsync());
    }

    [Fact]
    public async Task TenantAndBranchFiltersRestrictStockViews()
    {
        var f = await Fixture.CreateAsync("inventory.view", assignedToBranch: true);
        var other = new Branch { TenantId = f.TenantId, Name = "Other", Code = "OTH" };
        var hiddenIngredient = new Ingredient { TenantId = f.TenantId, Name = "Hidden", Unit = "kg", CostPerUnit = 1m };
        f.Db.AddRange(other, hiddenIngredient,
            new IngredientStock { TenantId = f.TenantId, BranchId = f.Branch.Id, IngredientId = f.Ingredient.Id, Quantity = 5m },
            new IngredientStock { TenantId = f.TenantId, BranchId = other.Id, IngredientId = f.Ingredient.Id, Quantity = 9m },
            new IngredientStock { TenantId = f.TenantId, BranchId = other.Id, IngredientId = hiddenIngredient.Id, Quantity = 8m });
        await f.Db.SaveChangesAsync();
        var visible = await f.Service(f.Db).StockAsync(null, default);
        Assert.Equal(2, visible!.Count);
        Assert.All(visible, row => Assert.Equal(f.Branch.Id, row.BranchId));
        f.Tenant.Set("other.local", Guid.NewGuid());
        Assert.Empty(await f.Service(f.Db).IngredientsAsync(default) ?? []);
    }

    private sealed class Fixture
    {
        private Fixture(Guid tenantId, Guid userId, TenantContext tenant, DbContextOptions<AppDbContext> options, AppDbContext db, Branch branch, Ingredient ingredient, string permission)
        { TenantId = tenantId; UserId = userId; Tenant = tenant; Options = options; Db = db; Branch = branch; Ingredient = ingredient; Permission = permission; }
        public Guid TenantId { get; } public Guid UserId { get; } public TenantContext Tenant { get; } public DbContextOptions<AppDbContext> Options { get; }
        public AppDbContext Db { get; } public Branch Branch { get; } public Ingredient Ingredient { get; } public string Permission { get; }
        public AppDbContext NewDb() => new(Options, Tenant, new TestUser(UserId));
        public InventoryService Service(AppDbContext db) => new(db, new BranchScope(db, new TestUser(UserId), Accessor(Permission)), new TestUser(UserId));
        public static async Task<Fixture> CreateAsync(string permission = "inventory.manage", bool assignedToBranch = false)
        {
            var tenantId = Guid.NewGuid(); var userId = Guid.NewGuid(); var tenant = new TenantContext(); tenant.Set("inventory.local", tenantId);
            var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase("inventory-" + Guid.NewGuid().ToString("N")).Options;
            var db = new AppDbContext(options, tenant, new TestUser(userId));
            var branch = new Branch { TenantId = tenantId, Name = "Test", Code = "TST" };
            var ingredient = new Ingredient { TenantId = tenantId, Name = "Flour", Unit = "kg", CostPerUnit = 4m, ReorderLevel = 2m };
            db.AddRange(new Tenant { Id = tenantId, Name = "Test", Slug = "test" }, branch, ingredient);
            if (assignedToBranch) db.UserBranches.Add(new UserBranch { TenantId = tenantId, UserId = userId, BranchId = branch.Id });
            await db.SaveChangesAsync(); return new(tenantId, userId, tenant, options, db, branch, ingredient, permission);
        }
        private IHttpContextAccessor Accessor(string permission)
        {
            var claims = new List<Claim> { new("permission", permission), new("permission", "branches.view") };
            if (!Permission.Contains("view-assigned", StringComparison.Ordinal) && Permission != "inventory.view") claims.Add(new("permission", "branches.view-all"));
            if (Permission == "inventory.manage") claims.Add(new("permission", "branches.manage-all"));
            return new FixedAccessor(new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test")) });
        }
    }

    private sealed class FixedAccessor(HttpContext context) : IHttpContextAccessor { public HttpContext? HttpContext { get; set; } = context; }
    private sealed class TestUser(Guid id) : ICurrentUser { public string? UserId => id.ToString(); }
}
