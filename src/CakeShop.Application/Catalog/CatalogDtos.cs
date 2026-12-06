using CakeShop.Application.Abstractions;

namespace CakeShop.Application.Catalog;

public sealed record CatalogPageQuery(int Page = 1, int PageSize = 20, string? Search = null,
    bool? IsActive = null, Guid? CategoryId = null, decimal? MinPrice = null, decimal? MaxPrice = null)
{
    public int SafePage => Math.Max(Page, 1);
    public int SafePageSize => Math.Clamp(PageSize, 1, 100);
}

public sealed record CategoryListQuery(int Page = 1, int PageSize = 50, string? Search = null,
    bool? IsActive = null, Guid? ParentCategoryId = null, bool IncludeRoot = true)
{
    public int SafePage => Math.Max(Page, 1);
    public int SafePageSize => Math.Clamp(PageSize, 1, 100);
}

public sealed record CategoryRequest(Guid? ParentCategoryId, string Name, string Slug, int SortOrder,
    bool IsActive, string? SeoTitle, string? SeoDescription);
public sealed record CategoryResponse(Guid Id, Guid? ParentCategoryId, string Name, string Slug, int SortOrder,
    string? ImageUrl, string? ImageThumbUrl, string? ImageLargeUrl, bool IsActive, string? SeoTitle, string? SeoDescription);
public sealed record ReorderCategoriesRequest(Guid? ParentCategoryId, IReadOnlyList<Guid> CategoryIds);
public sealed record DeleteCategoryRequest(Guid? ReassignProductsToCategoryId);
public sealed record BulkCategoryMappingRequest(IReadOnlyList<Guid> ProductIds);
public sealed record UpdateProductCategoriesRequest(IReadOnlyList<Guid> CategoryIds);

public sealed record ProductRequest(IReadOnlyList<Guid> CategoryIds, string Name, string Slug,
    string? ShortDescription, string? Description, decimal BasePrice, string? Sku, int LeadTimeHours,
    int ProductionUnits, bool IsActive, bool IsFeatured, bool AllowCustomMessage, int MaxMessageLength,
    bool AllowReferenceImage, string? AllergenInfo, Guid? BrandId, string? SeoTitle, string? SeoDescription,
    decimal? MinimumDepositPercent = null);
public sealed record ProductImageResponse(Guid Id, string ThumbUrl, string MediumUrl, string LargeUrl,
    string? AltText, int SortOrder, bool IsPrimary);
public sealed record ProductResponse(Guid Id, IReadOnlyList<Guid> CategoryIds, string Name, string Slug,
    string? ShortDescription, string? Description, decimal BasePrice, string? Sku, int LeadTimeHours,
    int ProductionUnits, bool IsActive, bool IsFeatured, bool AllowCustomMessage, int MaxMessageLength,
    bool AllowReferenceImage, string? AllergenInfo, Guid? BrandId, string? SeoTitle, string? SeoDescription,
    IReadOnlyList<ProductImageResponse> Images, byte[] RowVersion, decimal? MinimumDepositPercent = null);
public sealed record ProductImageUploadResponse(Guid Id, string ThumbUrl, string MediumUrl, string LargeUrl,
    string? AltText, int SortOrder, bool IsPrimary);
