using CakeShop.Application.Abstractions;
using CakeShop.Application.Catalog;
using CakeShop.Application.Common;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using CakeShop.Infrastructure.Plans;

namespace CakeShop.Infrastructure.Catalog;

public sealed class ProductService(AppDbContext db, IFileStorage fileStorage, PlanLimitService? planLimits = null)
{
    public async Task<PagedResult<ProductResponse>> GetProductsAsync(CatalogPageQuery request, CancellationToken ct)
    {
        var query = Filter(db.Products.AsNoTracking(), request);
        var total = await query.LongCountAsync(ct);
        var products = await query.OrderBy(product => product.Name).ThenBy(product => product.Id)
            .Skip((request.SafePage - 1) * request.SafePageSize).Take(request.SafePageSize).ToListAsync(ct);
        var responses = await ToResponsesAsync(products, ct);
        return new(responses, request.SafePage, request.SafePageSize, total);
    }

    public async Task<ProductResponse?> GetProductAsync(Guid id, CancellationToken ct)
    {
        var product = await db.Products.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id, ct);
        if (product is null) return null;
        return (await ToResponsesAsync([product], ct)).Single();
    }

    public async Task<Result<ProductResponse>> CreateProductAsync(ProductRequest request, CancellationToken ct)
    {
        if (db.CurrentTenantId is Guid tenantId && planLimits is not null)
        {
            var limit = await planLimits.CheckAsync(tenantId, "products", ct);
            if (!limit.Allowed) return Result<ProductResponse>.Failure(limit.Code, limit.Message);
        }
        var slug = NormalizeSlug(request.Slug);
        var unique = await ValidateUniqueFieldsAsync(slug, request.Sku, null, ct);
        if (unique is not null) return Result<ProductResponse>.Failure(unique.Value.Code, unique.Value.Message);
        var validation = await ValidateReferencesAsync(request.CategoryIds, request.BrandId, ct);
        if (validation is not null) return Result<ProductResponse>.Failure(validation.Value.Code, validation.Value.Message);

        var product = new Product();
        Apply(product, request, slug);
        db.Products.Add(product);
        AddCategoryMappings(product.Id, request.CategoryIds);
        Audit("product.created", product.Id);
        await db.SaveChangesAsync(ct);
        return Result<ProductResponse>.Success((await GetProductAsync(product.Id, ct))!);
    }

    public async Task<Result<ProductResponse>> UpdateProductAsync(Guid id, ProductRequest request, CancellationToken ct)
    {
        var product = await db.Products.SingleOrDefaultAsync(item => item.Id == id, ct);
        if (product is null) return Result<ProductResponse>.Failure("NOT_FOUND", "Product not found.");
        var unique = await ValidateUniqueFieldsAsync(NormalizeSlug(request.Slug), request.Sku, id, ct);
        if (unique is not null) return Result<ProductResponse>.Failure(unique.Value.Code, unique.Value.Message);
        var validation = await ValidateReferencesAsync(request.CategoryIds, request.BrandId, ct);
        if (validation is not null) return Result<ProductResponse>.Failure(validation.Value.Code, validation.Value.Message);

        Apply(product, request, NormalizeSlug(request.Slug));
        await ApplyCategoryMappingsAsync(id, request.CategoryIds, ct);
        Audit("product.updated", id);
        await db.SaveChangesAsync(ct);
        return Result<ProductResponse>.Success((await GetProductAsync(id, ct))!);
    }

    public async Task<Result<bool>> SetActiveAsync(Guid id, bool isActive, CancellationToken ct)
    {
        var product = await db.Products.SingleOrDefaultAsync(item => item.Id == id, ct);
        if (product is null) return Result<bool>.Failure("NOT_FOUND", "Product not found.");
        product.IsActive = isActive;
        Audit(isActive ? "product.activated" : "product.deactivated", id);
        await db.SaveChangesAsync(ct);
        return Result<bool>.Success(true);
    }

    public async Task<Result<bool>> DeleteProductAsync(Guid id, CancellationToken ct)
    {
        var product = await db.Products.SingleOrDefaultAsync(item => item.Id == id, ct);
        if (product is null) return Result<bool>.Failure("NOT_FOUND", "Product not found.");
        var images = await db.ProductImages.Where(image => image.ProductId == id).ToListAsync(ct);
        var mappings = await db.ProductCategories.Where(mapping => mapping.ProductId == id).ToListAsync(ct);
        db.ProductImages.RemoveRange(images);
        db.ProductCategories.RemoveRange(mappings);
        db.Products.Remove(product);
        Audit("product.deleted", id);
        await db.SaveChangesAsync(ct);
        if (db.CurrentTenantId is Guid tenantId)
            foreach (var image in images) await fileStorage.DeleteImageAsync(tenantId, image.StorageKey, ct);
        return Result<bool>.Success(true);
    }

    public async Task<Result<ProductResponse>> DuplicateProductAsync(Guid id, CancellationToken ct)
    {
        var source = await db.Products.SingleOrDefaultAsync(item => item.Id == id, ct);
        if (source is null) return Result<ProductResponse>.Failure("NOT_FOUND", "Product not found.");
        var mappings = await db.ProductCategories.Where(mapping => mapping.ProductId == id).Select(mapping => mapping.CategoryId).ToListAsync(ct);
        if (mappings.Count == 0) return Result<ProductResponse>.Failure("PRODUCT_REQUIRES_CATEGORY", "A duplicated product needs at least one category.");
        var sourceImages = await db.ProductImages.AsNoTracking().Where(image => image.ProductId == id).OrderBy(image => image.SortOrder).ToListAsync(ct);
        var suffix = 1;
        var slug = $"{source.Slug}-copy";
        while (await db.Products.AnyAsync(item => item.Slug == slug, ct))
        {
            suffix++;
            slug = $"{source.Slug}-copy-{suffix}";
        }
        var duplicate = new Product
        {
            Name = $"{source.Name} (Copy)", Slug = slug, ShortDescription = source.ShortDescription,
            Description = source.Description, BasePrice = source.BasePrice, Sku = null,
            MinimumDepositPercent = source.MinimumDepositPercent,
            LeadTimeHours = source.LeadTimeHours, ProductionUnits = source.ProductionUnits,
            IsActive = false, IsFeatured = false, AllowCustomMessage = source.AllowCustomMessage,
            MaxMessageLength = source.MaxMessageLength, AllowReferenceImage = source.AllowReferenceImage,
            AllergenInfo = source.AllergenInfo, BrandId = source.BrandId,
            SeoTitle = source.SeoTitle, SeoDescription = source.SeoDescription
        };
        db.Products.Add(duplicate);
        AddCategoryMappings(duplicate.Id, mappings);
        var copiedImages = new List<StoredImageVariants>();
        var currentTenantId = db.CurrentTenantId;
        if (sourceImages.Count > 0 && !currentTenantId.HasValue)
            throw new InvalidOperationException("A tenant context is required to duplicate catalog images.");
        try
        {
            if (sourceImages.Count > 0)
            {
                foreach (var sourceImage in sourceImages)
                {
                    var copied = await fileStorage.CopyImageAsync(currentTenantId!.Value, "products", id,
                        duplicate.Id, sourceImage.StorageKey, ct);
                    copiedImages.Add(copied);
                    db.ProductImages.Add(new ProductImage
                    {
                        ProductId = duplicate.Id, ThumbUrl = copied.ThumbUrl, MediumUrl = copied.MediumUrl,
                        LargeUrl = copied.LargeUrl, StorageKey = copied.StorageKey, AltText = sourceImage.AltText,
                        SortOrder = sourceImage.SortOrder, IsPrimary = sourceImage.IsPrimary
                    });
                }
            }
            Audit("product.duplicated", duplicate.Id);
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            if (currentTenantId is Guid tenantId)
                foreach (var copied in copiedImages) await fileStorage.DeleteImageAsync(tenantId, copied.StorageKey, CancellationToken.None);
            throw;
        }
        return Result<ProductResponse>.Success((await GetProductAsync(duplicate.Id, ct))!);
    }

    public async Task<Result<ProductImageUploadResponse>> UploadImageAsync(Guid productId, Stream content,
        string fileName, string? altText, bool makePrimary, CancellationToken ct)
    {
        var product = await db.Products.SingleOrDefaultAsync(item => item.Id == productId, ct);
        if (product is null) return Result<ProductImageUploadResponse>.Failure("NOT_FOUND", "Product not found.");
        if (db.CurrentTenantId is not Guid tenantId) throw new InvalidOperationException("A tenant context is required to store catalog images.");
        var stored = await fileStorage.StoreImageAsync(tenantId, "products", productId, content, fileName, ct);
        var images = await db.ProductImages.Where(image => image.ProductId == productId).OrderBy(image => image.SortOrder).ToListAsync(ct);
        var makeThisPrimary = makePrimary || images.Count == 0;
        if (makeThisPrimary) foreach (var image in images) image.IsPrimary = false;
        var imageEntity = new ProductImage
        {
            ProductId = productId, ThumbUrl = stored.ThumbUrl, MediumUrl = stored.MediumUrl, LargeUrl = stored.LargeUrl,
            StorageKey = stored.StorageKey, AltText = altText?.Trim(), SortOrder = images.Count, IsPrimary = makeThisPrimary
        };
        db.ProductImages.Add(imageEntity);
        Audit("product.image.uploaded", imageEntity.Id);
        try { await db.SaveChangesAsync(ct); }
        catch
        {
            await fileStorage.DeleteImageAsync(tenantId, stored.StorageKey, ct);
            throw;
        }
        return Result<ProductImageUploadResponse>.Success(ToUploadImageResponse(imageEntity));
    }

    public async Task<Result<bool>> DeleteImageAsync(Guid productId, Guid imageId, CancellationToken ct)
    {
        var image = await db.ProductImages.SingleOrDefaultAsync(item => item.Id == imageId && item.ProductId == productId, ct);
        if (image is null) return Result<bool>.Failure("NOT_FOUND", "Product image not found.");
        var wasPrimary = image.IsPrimary;
        var storageKey = image.StorageKey;
        db.ProductImages.Remove(image);
        if (wasPrimary)
        {
            var replacement = await db.ProductImages.Where(item => item.ProductId == productId && item.Id != imageId)
                .OrderBy(item => item.SortOrder).FirstOrDefaultAsync(ct);
            if (replacement is not null) replacement.IsPrimary = true;
        }
        Audit("product.image.deleted", imageId);
        await db.SaveChangesAsync(ct);
        if (db.CurrentTenantId is Guid tenantId) await fileStorage.DeleteImageAsync(tenantId, storageKey, ct);
        return Result<bool>.Success(true);
    }

    public async Task<Result<int>> ReplaceCategoriesAsync(Guid productId, IReadOnlyCollection<Guid> categoryIds, CancellationToken ct)
    {
        if (categoryIds.Count == 0) return Result<int>.Failure("PRODUCT_REQUIRES_CATEGORY", "A product must belong to at least one category.");
        var validation = await ValidateReferencesAsync(categoryIds, null, ct);
        if (validation is not null) return Result<int>.Failure(validation.Value.Code, validation.Value.Message);
        var product = await db.Products.AnyAsync(item => item.Id == productId, ct);
        if (!product) return Result<int>.Failure("NOT_FOUND", "Product not found.");
        await ApplyCategoryMappingsAsync(productId, categoryIds, ct);
        Audit("product.categories.updated", productId);
        await db.SaveChangesAsync(ct);
        return Result<int>.Success(categoryIds.Count);
    }

    private IQueryable<Product> Filter(IQueryable<Product> query, CatalogPageQuery request)
    {
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(product => product.Name.Contains(search) || product.Slug.Contains(search) ||
                (product.Sku != null && product.Sku.Contains(search)));
        }
        if (request.IsActive.HasValue) query = query.Where(product => product.IsActive == request.IsActive.Value);
        if (request.MinPrice.HasValue) query = query.Where(product => product.BasePrice >= request.MinPrice.Value);
        if (request.MaxPrice.HasValue) query = query.Where(product => product.BasePrice <= request.MaxPrice.Value);
        if (request.CategoryId.HasValue)
            query = query.Where(product => db.ProductCategories.Any(mapping => mapping.ProductId == product.Id && mapping.CategoryId == request.CategoryId));
        return query;
    }

    private async Task<IReadOnlyList<ProductResponse>> ToResponsesAsync(IReadOnlyList<Product> products, CancellationToken ct)
    {
        if (products.Count == 0) return [];
        var ids = products.Select(product => product.Id).ToArray();
        var categoryMappings = await db.ProductCategories.AsNoTracking().Where(mapping => ids.Contains(mapping.ProductId)).ToListAsync(ct);
        var categories = categoryMappings.GroupBy(mapping => mapping.ProductId)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<Guid>)group.Select(mapping => mapping.CategoryId).ToArray());
        var images = await db.ProductImages.AsNoTracking().Where(image => ids.Contains(image.ProductId))
            .OrderBy(image => image.SortOrder).ToListAsync(ct);
        var imageGroups = images.GroupBy(image => image.ProductId).ToDictionary(group => group.Key, group => (IReadOnlyList<ProductImageResponse>)group.Select(ToImageResponse).ToList());
        return products.Select(product => new ProductResponse(product.Id, categories.GetValueOrDefault(product.Id, []), product.Name, product.Slug,
            product.ShortDescription, product.Description, product.BasePrice, product.Sku, product.LeadTimeHours, product.ProductionUnits,
            product.IsActive, product.IsFeatured, product.AllowCustomMessage, product.MaxMessageLength, product.AllowReferenceImage,
            product.AllergenInfo, product.BrandId, product.SeoTitle, product.SeoDescription,
            imageGroups.GetValueOrDefault(product.Id, []), product.RowVersion, product.MinimumDepositPercent)).ToArray();
    }

    private async Task<(string Code, string Message)?> ValidateUniqueFieldsAsync(string slug, string? sku, Guid? exceptId, CancellationToken ct)
    {
        if (await db.Products.AnyAsync(product => product.Slug == slug && product.Id != exceptId, ct))
            return ("PRODUCT_SLUG_EXISTS", "A product with this slug already exists.");
        if (!string.IsNullOrWhiteSpace(sku) && await db.Products.AnyAsync(product => product.Sku == sku.Trim() && product.Id != exceptId, ct))
            return ("PRODUCT_SKU_EXISTS", "A product with this SKU already exists.");
        return null;
    }

    private async Task<(string Code, string Message)?> ValidateReferencesAsync(IReadOnlyCollection<Guid> categoryIds, Guid? brandId, CancellationToken ct)
    {
        if (categoryIds.Count == 0) return ("PRODUCT_REQUIRES_CATEGORY", "A product must belong to at least one category.");
        var ids = categoryIds.Distinct().ToArray();
        if (ids.Length != categoryIds.Count) return ("DUPLICATE_CATEGORY_IDS", "Category ids must be unique.");
        if (await db.Categories.CountAsync(category => ids.Contains(category.Id), ct) != ids.Length)
            return ("CATEGORY_NOT_FOUND", "One or more categories were not found.");
        if (brandId.HasValue && !await db.Brands.AnyAsync(brand => brand.Id == brandId, ct))
            return ("BRAND_NOT_FOUND", "Brand not found.");
        return null;
    }

    private async Task ApplyCategoryMappingsAsync(Guid productId, IReadOnlyCollection<Guid> categoryIds, CancellationToken ct)
    {
        var existing = await db.ProductCategories.Where(mapping => mapping.ProductId == productId).ToListAsync(ct);
        var requested = categoryIds.ToHashSet();
        var existingIds = existing.Select(mapping => mapping.CategoryId).ToHashSet();
        db.ProductCategories.RemoveRange(existing.Where(mapping => !requested.Contains(mapping.CategoryId)));
        foreach (var categoryId in requested.Where(categoryId => !existingIds.Contains(categoryId)))
            db.ProductCategories.Add(new ProductCategory { ProductId = productId, CategoryId = categoryId });
    }

    private void AddCategoryMappings(Guid productId, IEnumerable<Guid> categoryIds)
    {
        foreach (var categoryId in categoryIds.Distinct()) db.ProductCategories.Add(new ProductCategory { ProductId = productId, CategoryId = categoryId });
    }

    private void Audit(string action, Guid id) => db.AuditLogs.Add(new AuditLog
    {
        TenantId = db.CurrentTenantId, Action = action, Entity = "Product", EntityId = id, At = DateTime.UtcNow
    });

    private static void Apply(Product product, ProductRequest request, string slug)
    {
        product.Name = request.Name.Trim(); product.Slug = slug; product.ShortDescription = request.ShortDescription?.Trim();
        product.Description = request.Description; product.BasePrice = request.BasePrice; product.Sku = string.IsNullOrWhiteSpace(request.Sku) ? null : request.Sku.Trim();
        product.MinimumDepositPercent = request.MinimumDepositPercent;
        product.LeadTimeHours = request.LeadTimeHours; product.ProductionUnits = request.ProductionUnits; product.IsActive = request.IsActive;
        product.IsFeatured = request.IsFeatured; product.AllowCustomMessage = request.AllowCustomMessage; product.MaxMessageLength = request.MaxMessageLength;
        product.AllowReferenceImage = request.AllowReferenceImage; product.AllergenInfo = request.AllergenInfo?.Trim(); product.BrandId = request.BrandId;
        product.SeoTitle = request.SeoTitle?.Trim(); product.SeoDescription = request.SeoDescription?.Trim();
    }

    private static string NormalizeSlug(string slug) => slug.Trim().ToLowerInvariant();
    private static ProductImageResponse ToImageResponse(ProductImage image) => new(image.Id, image.ThumbUrl, image.MediumUrl,
        image.LargeUrl, image.AltText, image.SortOrder, image.IsPrimary);
    private static ProductImageUploadResponse ToUploadImageResponse(ProductImage image) => new(image.Id, image.ThumbUrl,
        image.MediumUrl, image.LargeUrl, image.AltText, image.SortOrder, image.IsPrimary);
}
