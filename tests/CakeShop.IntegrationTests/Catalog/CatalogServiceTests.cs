using CakeShop.Application.Abstractions;
using CakeShop.Application.Catalog;
using CakeShop.Api.Controllers.Admin;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Catalog;
using CakeShop.Infrastructure.Files;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using SkiaSharp;

namespace CakeShop.IntegrationTests.Catalog;

public sealed class CatalogServiceTests
{
    [Fact]
    public async Task ProductsRequireCategoriesAndBulkMappingCannotRemoveTheLastCategory()
    {
        var options = Options();
        var tenantId = Guid.NewGuid();
        using var tenant = new TenantContext();
        tenant.Set("catalog.local", tenantId);
        await using var db = Context(options, tenant);
        var first = new Category { Name = "Cakes", Slug = "cakes" };
        var second = new Category { Name = "Celebration", Slug = "celebration" };
        db.Categories.AddRange(first, second);
        await db.SaveChangesAsync();
        var products = new ProductService(db, new FakeFileStorage());
        var created = await products.CreateProductAsync(MakeProduct([first.Id, second.Id]), CancellationToken.None);

        Assert.True(created.IsSuccess);
        Assert.Equal(2, created.Value!.CategoryIds.Count);
        var removeOne = await new CategoryService(db, new FakeFileStorage()).MapProductsAsync(first.Id, [created.Value.Id], false, CancellationToken.None);
        Assert.True(removeOne.IsSuccess);
        var removeLast = await new CategoryService(db, new FakeFileStorage()).MapProductsAsync(second.Id, [created.Value.Id], false, CancellationToken.None);
        Assert.False(removeLast.IsSuccess);
        Assert.Equal("PRODUCT_REQUIRES_CATEGORY", removeLast.ErrorCode);

        var productWithoutCategory = await products.CreateProductAsync(MakeProduct([]) with { Slug = "cake-without-category" }, CancellationToken.None);
        Assert.False(productWithoutCategory.IsSuccess);
        Assert.Equal("PRODUCT_REQUIRES_CATEGORY", productWithoutCategory.ErrorCode);
    }

    [Fact]
    public async Task CategoryDeleteBlocksProductsUntilTheyAreReassigned()
    {
        var options = Options();
        using var tenant = NewTenant();
        await using var db = Context(options, tenant);
        var category = new Category { Name = "Old", Slug = "old" };
        var target = new Category { Name = "New", Slug = "new" };
        db.Categories.AddRange(category, target);
        var product = new Product { Name = "Cake", Slug = "cake", BasePrice = 1000m };
        db.Products.Add(product);
        await db.SaveChangesAsync();
        db.ProductCategories.Add(new ProductCategory { ProductId = product.Id, CategoryId = category.Id });
        await db.SaveChangesAsync();
        var service = new CategoryService(db, new FakeFileStorage());

        var blocked = await service.DeleteCategoryAsync(category.Id, null, CancellationToken.None);
        Assert.False(blocked.IsSuccess);
        Assert.Equal("CATEGORY_HAS_PRODUCTS", blocked.ErrorCode);
        var reassigned = await service.DeleteCategoryAsync(category.Id, target.Id, CancellationToken.None);
        Assert.True(reassigned.IsSuccess);
        Assert.Equal(target.Id, await db.ProductCategories.Select(mapping => mapping.CategoryId).SingleAsync());
    }

    [Fact]
    public async Task ProductSlugUniquenessIsTenantScopedAndEnforcedByService()
    {
        var options = Options();
        var tenantAId = Guid.NewGuid();
        var tenantBId = Guid.NewGuid();
        using var tenantA = new TenantContext();
        tenantA.Set("tenant-a.local", tenantAId);
        await using (var dbA = Context(options, tenantA))
        {
            var category = new Category { Name = "Cakes", Slug = "cakes" };
            dbA.Categories.Add(category);
            await dbA.SaveChangesAsync();
            var service = new ProductService(dbA, new FakeFileStorage());
            var request = MakeProduct([category.Id]) with { Slug = "same-slug" };
            Assert.True((await service.CreateProductAsync(request, CancellationToken.None)).IsSuccess);
            var duplicate = await service.CreateProductAsync(request with { Name = "Another Cake" }, CancellationToken.None);
            Assert.Equal("PRODUCT_SLUG_EXISTS", duplicate.ErrorCode);
        }

        using var tenantB = new TenantContext();
        tenantB.Set("tenant-b.local", tenantBId);
        await using var dbB = Context(options, tenantB);
        var tenantBCategory = new Category { Name = "Cakes", Slug = "cakes" };
        dbB.Categories.Add(tenantBCategory);
        await dbB.SaveChangesAsync();
        var tenantBProduct = await new ProductService(dbB, new FakeFileStorage())
            .CreateProductAsync(MakeProduct([tenantBCategory.Id]) with { Slug = "same-slug" }, CancellationToken.None);
        Assert.True(tenantBProduct.IsSuccess);
    }

    [Fact]
    public async Task ProductListingAppliesCategoryActivePriceAndPagingFilters()
    {
        var options = Options();
        using var tenant = NewTenant();
        await using var db = Context(options, tenant);
        var category = new Category { Name = "Cupcakes", Slug = "cupcakes" };
        var otherCategory = new Category { Name = "Cookies", Slug = "cookies" };
        var includedA = new Product { Name = "Vanilla Cupcake", Slug = "vanilla-cupcake", BasePrice = 1200m, IsActive = true };
        var includedB = new Product { Name = "Chocolate Cupcake", Slug = "chocolate-cupcake", BasePrice = 1800m, IsActive = true };
        var inactive = new Product { Name = "Old Cupcake", Slug = "old-cupcake", BasePrice = 1500m, IsActive = false };
        var otherCategoryProduct = new Product { Name = "Cookie", Slug = "cookie", BasePrice = 1500m, IsActive = true };
        db.Categories.AddRange(category, otherCategory);
        db.Products.AddRange(includedA, includedB, inactive, otherCategoryProduct);
        await db.SaveChangesAsync();
        db.ProductCategories.AddRange(
            new ProductCategory { ProductId = includedA.Id, CategoryId = category.Id },
            new ProductCategory { ProductId = includedB.Id, CategoryId = category.Id },
            new ProductCategory { ProductId = inactive.Id, CategoryId = category.Id },
            new ProductCategory { ProductId = otherCategoryProduct.Id, CategoryId = otherCategory.Id });
        await db.SaveChangesAsync();

        var page = await new ProductService(db, new FakeFileStorage()).GetProductsAsync(
            new CatalogPageQuery(Page: 1, PageSize: 1, IsActive: true, CategoryId: category.Id, MinPrice: 1000m, MaxPrice: 2000m),
            CancellationToken.None);
        Assert.Equal(2, page.Total);
        Assert.Single(page.Items);
        Assert.Equal("Chocolate Cupcake", page.Items[0].Name);
        Assert.Equal(2, page.TotalPages);
    }

    [Fact]
    public async Task CategorySlugUniquenessIsTenantScopedAndEnforcedByService()
    {
        var options = Options();
        var tenantAId = Guid.NewGuid();
        var tenantBId = Guid.NewGuid();
        using var tenantA = new TenantContext();
        tenantA.Set("tenant-a.local", tenantAId);
        await using (var dbA = Context(options, tenantA))
        {
            var service = new CategoryService(dbA, new FakeFileStorage());
            var request = new CategoryRequest(null, "Cakes", "cakes", 0, true, null, null);
            Assert.True((await service.CreateCategoryAsync(request, CancellationToken.None)).IsSuccess);
            var duplicate = await service.CreateCategoryAsync(request with { Name = "Another Cakes" }, CancellationToken.None);
            Assert.Equal("CATEGORY_SLUG_EXISTS", duplicate.ErrorCode);
        }

        using var tenantB = new TenantContext();
        tenantB.Set("tenant-b.local", tenantBId);
        await using var dbB = Context(options, tenantB);
        Assert.True((await new CategoryService(dbB, new FakeFileStorage()).CreateCategoryAsync(
            new CategoryRequest(null, "Cakes", "cakes", 0, true, null, null), CancellationToken.None)).IsSuccess);
    }

    [Fact]
    public async Task AdminControllersReturnCreatedCatalogDtos()
    {
        var options = Options();
        using var tenant = NewTenant();
        await using var db = Context(options, tenant);
        var categoryController = new CategoriesController(new CategoryService(db, new FakeFileStorage()));
        var categoryResult = await categoryController.Create(new CategoryRequest(null, "Cakes", "cakes", 0, true, null, null), CancellationToken.None);
        var createdCategory = Assert.IsType<CreatedAtActionResult>(categoryResult);
        var category = Assert.IsType<CategoryResponse>(createdCategory.Value);
        Assert.NotEqual(Guid.Empty, category.Id);

        var productController = new ProductsController(new ProductService(db, new FakeFileStorage()));
        var productResult = await productController.Create(MakeProduct([category.Id]), CancellationToken.None);
        var createdProduct = Assert.IsType<CreatedAtActionResult>(productResult);
        Assert.IsType<ProductResponse>(createdProduct.Value);
    }

    [Fact]
    public async Task DuplicateProductCopiesImagesAndCategoriesIntoAnInactiveDraft()
    {
        var options = Options();
        using var tenant = NewTenant();
        await using var db = Context(options, tenant);
        var category = new Category { Name = "Cakes", Slug = "cakes" };
        var product = new Product { Name = "Cake", Slug = "cake", BasePrice = 10000m, IsActive = true };
        db.Categories.Add(category);
        db.Products.Add(product);
        await db.SaveChangesAsync();
        db.ProductCategories.Add(new ProductCategory { ProductId = product.Id, CategoryId = category.Id });
        db.ProductImages.Add(new ProductImage { ProductId = product.Id, ThumbUrl = "/t.webp", MediumUrl = "/m.webp",
            LargeUrl = "/l.webp", StorageKey = $"tenants/{tenant.TenantId:N}/catalog/products/{product.Id:N}/image-a", IsPrimary = true });
        await db.SaveChangesAsync();
        var storage = new FakeFileStorage();
        var result = await new ProductService(db, storage).DuplicateProductAsync(product.Id, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value!.IsActive);
        Assert.Equal(new[] { category.Id }, result.Value.CategoryIds);
        Assert.Single(result.Value.Images);
        Assert.Equal(1, storage.CopyCount);
        Assert.Equal(2, await db.Products.CountAsync());
        Assert.Equal(2, await db.ProductImages.CountAsync());
    }

    [Fact]
    public async Task ProductImageUploadMaintainsOnePrimaryAndPromotesAReplacementOnDelete()
    {
        var options = Options();
        using var tenant = NewTenant();
        await using var db = Context(options, tenant);
        var category = new Category { Name = "Cakes", Slug = "cakes" };
        var product = new Product { Name = "Cake", Slug = "cake", BasePrice = 10000m };
        db.Categories.Add(category);
        db.Products.Add(product);
        await db.SaveChangesAsync();
        db.ProductCategories.Add(new ProductCategory { ProductId = product.Id, CategoryId = category.Id });
        await db.SaveChangesAsync();
        var service = new ProductService(db, new FakeFileStorage());

        var first = await service.UploadImageAsync(product.Id, new MemoryStream([1]), "first.png", "First", false, CancellationToken.None);
        var second = await service.UploadImageAsync(product.Id, new MemoryStream([2]), "second.png", "Second", true, CancellationToken.None);
        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.False((await db.ProductImages.SingleAsync(image => image.Id == first.Value!.Id)).IsPrimary);
        Assert.True((await db.ProductImages.SingleAsync(image => image.Id == second.Value!.Id)).IsPrimary);

        Assert.True((await service.DeleteImageAsync(product.Id, second.Value!.Id, CancellationToken.None)).IsSuccess);
        Assert.True((await db.ProductImages.SingleAsync(image => image.Id == first.Value!.Id)).IsPrimary);
    }

    [Fact]
    public async Task LocalStorageWritesTenantPrefixedThumbMediumAndLargeWebpVariants()
    {
        var root = Path.Combine(Path.GetTempPath(), "CakeShopCatalogStorageTests", Guid.NewGuid().ToString("N"));
        try
        {
            var storage = new LocalFileStorage(root);
            var tenantId = Guid.NewGuid();
            var ownerId = Guid.NewGuid();
            using var bitmap = new SKBitmap(600, 300);
            bitmap.Erase(SKColors.CornflowerBlue);
            using var sourceImage = SKImage.FromBitmap(bitmap);
            using var png = sourceImage.Encode(SKEncodedImageFormat.Png, 100);
            await using var source = new MemoryStream(png.ToArray());

            var variants = await storage.StoreImageAsync(tenantId, "products", ownerId, source, "cake.png", CancellationToken.None);
            Assert.StartsWith($"tenants/{tenantId:N}/catalog/products/{ownerId:N}/", variants.StorageKey.Replace('\\', '/'));
            Assert.EndsWith("/thumb.webp", variants.ThumbUrl);
            Assert.EndsWith("/medium.webp", variants.MediumUrl);
            Assert.EndsWith("/large.webp", variants.LargeUrl);
            Assert.Equal(320, ReadWidth(Path.Combine(root, variants.StorageKey, "thumb.webp")));
            Assert.Equal(600, ReadWidth(Path.Combine(root, variants.StorageKey, "medium.webp")));
            await Assert.ThrowsAsync<InvalidOperationException>(() => storage.DeleteImageAsync(Guid.NewGuid(), variants.StorageKey, CancellationToken.None));

            await storage.DeleteImageAsync(tenantId, variants.StorageKey, CancellationToken.None);
            Assert.False(Directory.Exists(Path.Combine(root, variants.StorageKey)));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    private static int ReadWidth(string path)
    {
        using var stream = File.OpenRead(path);
        using var codec = SKCodec.Create(stream);
        return codec!.Info.Width;
    }

    private static ProductRequest MakeProduct(IReadOnlyList<Guid> categoryIds) => new(categoryIds, "Cake", "cake",
        "Short description", "Description", 15000m, null, 24, 1, true, false, false, 0, false, null, null, null, null);

    private static DbContextOptions<AppDbContext> Options() => new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase($"catalog-{Guid.NewGuid():N}").Options;

    private static TenantContext NewTenant()
    {
        var context = new TenantContext();
        context.Set("catalog.local", Guid.NewGuid());
        return context;
    }

    private static AppDbContext Context(DbContextOptions<AppDbContext> options, TenantContext tenant) =>
        new(options, tenant, new TestCurrentUser());

    private sealed class TestCurrentUser : CakeShop.Application.Abstractions.ICurrentUser
    {
        public string? UserId => null;
    }

    private sealed class FakeFileStorage : IFileStorage
    {
        public int CopyCount { get; private set; }
        private int _storeCount;

        public Task<StoredImageVariants> StoreImageAsync(Guid tenantId, string collection, Guid ownerId, Stream content,
            string originalFileName, CancellationToken cancellationToken)
        {
            var id = Interlocked.Increment(ref _storeCount);
            return Task.FromResult(new StoredImageVariants($"tenants/{tenantId:N}/{collection}/{ownerId:N}/image-{id}",
                $"thumb-{id}.webp", $"medium-{id}.webp", $"large-{id}.webp"));
        }

        public Task<StoredImageVariants> CopyImageAsync(Guid tenantId, string collection, Guid sourceOwnerId,
            Guid destinationOwnerId, string storageKey, CancellationToken cancellationToken)
        {
            CopyCount++;
            return Task.FromResult(new StoredImageVariants($"tenants/{tenantId:N}/{collection}/{destinationOwnerId:N}/image-copy",
                "thumb-copy.webp", "medium-copy.webp", "large-copy.webp"));
        }

        public Task DeleteImageAsync(Guid tenantId, string storageKey, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<StoredFile> StoreDocumentAsync(Guid tenantId, string collection, Guid ownerId, Stream content,
            string originalFileName, CancellationToken cancellationToken) => Task.FromResult(new StoredFile(
                $"tenants/{tenantId:N}/{collection}/{ownerId:N}/proof.pdf", "/proof.pdf", "proof.pdf", "application/pdf", 5));
    }
}
