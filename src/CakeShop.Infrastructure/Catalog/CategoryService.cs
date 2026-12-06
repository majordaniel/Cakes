using CakeShop.Application.Abstractions;
using CakeShop.Application.Catalog;
using CakeShop.Application.Common;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.Catalog;

public sealed class CategoryService(AppDbContext db, IFileStorage fileStorage)
{
    public async Task<PagedResult<CategoryResponse>> GetCategoriesAsync(CategoryListQuery request, CancellationToken ct)
    {
        var query = db.Categories.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(category => category.Name.Contains(search) || category.Slug.Contains(search));
        }
        if (request.IsActive.HasValue) query = query.Where(category => category.IsActive == request.IsActive.Value);
        if (request.ParentCategoryId.HasValue) query = query.Where(category => category.ParentCategoryId == request.ParentCategoryId);
        else if (!request.IncludeRoot) query = query.Where(category => category.ParentCategoryId != null);

        query = query.OrderBy(category => category.ParentCategoryId).ThenBy(category => category.SortOrder).ThenBy(category => category.Name);
        var total = await query.LongCountAsync(ct);
        var items = await query.Skip((request.SafePage - 1) * request.SafePageSize).Take(request.SafePageSize)
            .Select(category => ToResponse(category)).ToListAsync(ct);
        return new(items, request.SafePage, request.SafePageSize, total);
    }

    public async Task<CategoryResponse?> GetCategoryAsync(Guid id, CancellationToken ct)
    {
        var item = await db.Categories.AsNoTracking().SingleOrDefaultAsync(category => category.Id == id, ct);
        return item is null ? null : ToResponse(item);
    }

    public async Task<Result<CategoryResponse>> CreateCategoryAsync(CategoryRequest request, CancellationToken ct)
    {
        var slug = NormalizeSlug(request.Slug);
        if (await db.Categories.AnyAsync(category => category.Slug == slug, ct))
            return Result<CategoryResponse>.Failure("CATEGORY_SLUG_EXISTS", "A category with this slug already exists.");
        if (request.ParentCategoryId.HasValue && !await db.Categories.AnyAsync(category => category.Id == request.ParentCategoryId, ct))
            return Result<CategoryResponse>.Failure("PARENT_CATEGORY_NOT_FOUND", "Parent category not found.");

        var category = new Category();
        Apply(category, request, slug);
        db.Categories.Add(category);
        Audit("category.created", category.Id);
        await db.SaveChangesAsync(ct);
        return Result<CategoryResponse>.Success(ToResponse(category));
    }

    public async Task<Result<CategoryResponse>> UpdateCategoryAsync(Guid id, CategoryRequest request, CancellationToken ct)
    {
        var category = await db.Categories.SingleOrDefaultAsync(item => item.Id == id, ct);
        if (category is null) return Result<CategoryResponse>.Failure("NOT_FOUND", "Category not found.");
        var slug = NormalizeSlug(request.Slug);
        if (await db.Categories.AnyAsync(item => item.Id != id && item.Slug == slug, ct))
            return Result<CategoryResponse>.Failure("CATEGORY_SLUG_EXISTS", "A category with this slug already exists.");
        if (request.ParentCategoryId == id || (request.ParentCategoryId.HasValue &&
            !await db.Categories.AnyAsync(item => item.Id == request.ParentCategoryId, ct)))
            return Result<CategoryResponse>.Failure("INVALID_PARENT_CATEGORY", "Parent category is invalid.");
        if (request.ParentCategoryId.HasValue && await WouldCreateCycleAsync(id, request.ParentCategoryId.Value, ct))
            return Result<CategoryResponse>.Failure("CATEGORY_CYCLE", "A category cannot be its own ancestor.");

        Apply(category, request, slug);
        Audit("category.updated", id);
        await db.SaveChangesAsync(ct);
        return Result<CategoryResponse>.Success(ToResponse(category));
    }

    public async Task<Result<bool>> SetActiveAsync(Guid id, bool isActive, CancellationToken ct)
    {
        var category = await db.Categories.SingleOrDefaultAsync(item => item.Id == id, ct);
        if (category is null) return Result<bool>.Failure("NOT_FOUND", "Category not found.");
        category.IsActive = isActive;
        Audit(isActive ? "category.activated" : "category.deactivated", id);
        await db.SaveChangesAsync(ct);
        return Result<bool>.Success(true);
    }

    public async Task<Result<bool>> ReorderAsync(ReorderCategoriesRequest request, CancellationToken ct)
    {
        var ids = request.CategoryIds.Distinct().ToArray();
        if (ids.Length != request.CategoryIds.Count) return Result<bool>.Failure("DUPLICATE_CATEGORY_IDS", "Category ids must be unique.");
        var categories = await db.Categories.Where(item => ids.Contains(item.Id)).ToListAsync(ct);
        if (categories.Count != ids.Length) return Result<bool>.Failure("CATEGORY_NOT_FOUND", "One or more categories were not found.");
        if (request.ParentCategoryId.HasValue &&
            (!await db.Categories.AnyAsync(item => item.Id == request.ParentCategoryId, ct) || ids.Contains(request.ParentCategoryId.Value)))
            return Result<bool>.Failure("INVALID_PARENT_CATEGORY", "Parent category is invalid.");
        foreach (var category in categories)
        {
            if (request.ParentCategoryId.HasValue && await WouldCreateCycleAsync(category.Id, request.ParentCategoryId.Value, ct))
                return Result<bool>.Failure("CATEGORY_CYCLE", "The new ordering would create a category cycle.");
        }

        var byId = categories.ToDictionary(item => item.Id);
        for (var index = 0; index < ids.Length; index++)
        {
            byId[ids[index]].ParentCategoryId = request.ParentCategoryId;
            byId[ids[index]].SortOrder = index;
        }
        Audit("category.reordered", request.ParentCategoryId ?? Guid.Empty);
        await db.SaveChangesAsync(ct);
        return Result<bool>.Success(true);
    }

    public async Task<Result<bool>> DeleteCategoryAsync(Guid id, Guid? reassignProductsToCategoryId, CancellationToken ct)
    {
        var category = await db.Categories.SingleOrDefaultAsync(item => item.Id == id, ct);
        if (category is null) return Result<bool>.Failure("NOT_FOUND", "Category not found.");
        if (reassignProductsToCategoryId == id) return Result<bool>.Failure("INVALID_REASSIGNMENT", "Products cannot be reassigned to the category being deleted.");
        if (reassignProductsToCategoryId.HasValue &&
            !await db.Categories.AnyAsync(item => item.Id == reassignProductsToCategoryId && item.IsActive, ct))
            return Result<bool>.Failure("REASSIGN_CATEGORY_NOT_FOUND", "The reassignment category was not found or is inactive.");

        var existingMappings = await db.ProductCategories.Where(mapping => mapping.CategoryId == id).ToListAsync(ct);
        if (existingMappings.Count > 0 && !reassignProductsToCategoryId.HasValue)
            return Result<bool>.Failure("CATEGORY_HAS_PRODUCTS", "Reassign products before deleting this category.");
        if (reassignProductsToCategoryId.HasValue)
        {
            var productIds = existingMappings.Select(mapping => mapping.ProductId).Distinct().ToArray();
            var alreadyMapped = await db.ProductCategories.Where(mapping => mapping.CategoryId == reassignProductsToCategoryId && productIds.Contains(mapping.ProductId))
                .Select(mapping => mapping.ProductId).ToListAsync(ct);
            var alreadyMappedSet = alreadyMapped.ToHashSet();
            foreach (var productId in productIds.Where(productId => !alreadyMappedSet.Contains(productId)))
                db.ProductCategories.Add(new ProductCategory { ProductId = productId, CategoryId = reassignProductsToCategoryId.Value });
            db.ProductCategories.RemoveRange(existingMappings);
        }

        var children = await db.Categories.Where(item => item.ParentCategoryId == id).ToListAsync(ct);
        foreach (var child in children) child.ParentCategoryId = category.ParentCategoryId;
        var storageKey = category.ImageStorageKey;
        db.Categories.Remove(category);
        Audit("category.deleted", id);
        await db.SaveChangesAsync(ct);
        if (storageKey is not null && db.CurrentTenantId is Guid tenantId)
            await fileStorage.DeleteImageAsync(tenantId, storageKey, ct);
        return Result<bool>.Success(true);
    }

    public async Task<Result<StoredImageVariants>> UploadImageAsync(Guid id, Stream content, string fileName, CancellationToken ct)
    {
        var category = await db.Categories.SingleOrDefaultAsync(item => item.Id == id, ct);
        if (category is null) return Result<StoredImageVariants>.Failure("NOT_FOUND", "Category not found.");
        if (db.CurrentTenantId is not Guid tenantId) throw new InvalidOperationException("A tenant context is required to store catalog images.");
        var image = await fileStorage.StoreImageAsync(tenantId, "categories", category.Id, content, fileName, ct);
        var previousKey = category.ImageStorageKey;
        category.ImageStorageKey = image.StorageKey;
        category.ImageThumbUrl = image.ThumbUrl;
        category.ImageUrl = image.MediumUrl;
        category.ImageLargeUrl = image.LargeUrl;
        Audit("category.image.uploaded", id);
        await db.SaveChangesAsync(ct);
        if (previousKey is not null) await fileStorage.DeleteImageAsync(tenantId, previousKey, ct);
        return Result<StoredImageVariants>.Success(image);
    }

    public async Task<Result<int>> MapProductsAsync(Guid categoryId, IReadOnlyCollection<Guid> productIds, bool map, CancellationToken ct)
    {
        if (!await db.Categories.AnyAsync(category => category.Id == categoryId, ct))
            return Result<int>.Failure("NOT_FOUND", "Category not found.");
        var ids = productIds.Distinct().ToArray();
        if (ids.Length != productIds.Count) return Result<int>.Failure("DUPLICATE_PRODUCT_IDS", "Product ids must be unique.");
        var products = await db.Products.Where(product => ids.Contains(product.Id)).Select(product => product.Id).ToListAsync(ct);
        if (products.Count != ids.Length) return Result<int>.Failure("PRODUCT_NOT_FOUND", "One or more products were not found.");
        var mappings = await db.ProductCategories.Where(mapping => mapping.CategoryId == categoryId && ids.Contains(mapping.ProductId)).ToListAsync(ct);
        if (map)
        {
            var mapped = mappings.Select(mapping => mapping.ProductId).ToHashSet();
            foreach (var productId in ids.Where(productId => !mapped.Contains(productId)))
                db.ProductCategories.Add(new ProductCategory { ProductId = productId, CategoryId = categoryId });
        }
        else
        {
            foreach (var productId in ids)
            {
                var remaining = await db.ProductCategories.CountAsync(mapping => mapping.ProductId == productId && mapping.CategoryId != categoryId, ct);
                if (remaining == 0 && mappings.Any(mapping => mapping.ProductId == productId))
                    return Result<int>.Failure("PRODUCT_REQUIRES_CATEGORY", "A product must remain mapped to at least one category.");
            }
            db.ProductCategories.RemoveRange(mappings);
        }
        Audit(map ? "category.products.mapped" : "category.products.unmapped", categoryId);
        await db.SaveChangesAsync(ct);
        return Result<int>.Success(ids.Length);
    }

    private async Task<bool> WouldCreateCycleAsync(Guid categoryId, Guid proposedParentId, CancellationToken ct)
    {
        var visited = new HashSet<Guid>();
        var current = proposedParentId;
        while (visited.Add(current))
        {
            if (current == categoryId) return true;
            var parent = await db.Categories.Where(item => item.Id == current).Select(item => item.ParentCategoryId).SingleOrDefaultAsync(ct);
            if (parent is null) return false;
            current = parent.Value;
        }
        return true;
    }

    private void Audit(string action, Guid id) => db.AuditLogs.Add(new AuditLog
    {
        TenantId = db.CurrentTenantId, Action = action, Entity = "Category", EntityId = id, At = DateTime.UtcNow
    });

    private static void Apply(Category category, CategoryRequest request, string slug)
    {
        category.ParentCategoryId = request.ParentCategoryId;
        category.Name = request.Name.Trim();
        category.Slug = slug;
        category.SortOrder = request.SortOrder;
        category.IsActive = request.IsActive;
        category.SeoTitle = request.SeoTitle?.Trim();
        category.SeoDescription = request.SeoDescription?.Trim();
    }

    private static string NormalizeSlug(string slug) => slug.Trim().ToLowerInvariant();
    private static CategoryResponse ToResponse(Category category) => new(category.Id, category.ParentCategoryId, category.Name,
        category.Slug, category.SortOrder, category.ImageUrl, category.ImageThumbUrl, category.ImageLargeUrl,
        category.IsActive, category.SeoTitle, category.SeoDescription);
}
