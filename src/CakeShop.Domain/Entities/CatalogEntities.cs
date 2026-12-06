using CakeShop.Domain.Common;

namespace CakeShop.Domain.Entities;

public sealed class Category : TenantEntity
{
    public Guid? ParentCategoryId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public string? ImageUrl { get; set; }
    public string? ImageThumbUrl { get; set; }
    public string? ImageLargeUrl { get; set; }
    public string? ImageStorageKey { get; set; }
    public bool IsActive { get; set; } = true;
    public string? SeoTitle { get; set; }
    public string? SeoDescription { get; set; }
}

public sealed class Product : TenantEntity
{
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? ShortDescription { get; set; }
    public string? Description { get; set; }
    public decimal BasePrice { get; set; }
    public decimal? MinimumDepositPercent { get; set; }
    public string? Sku { get; set; }
    public int LeadTimeHours { get; set; }
    public int ProductionUnits { get; set; } = 1;
    public bool IsActive { get; set; } = true;
    public bool IsFeatured { get; set; }
    public bool AllowCustomMessage { get; set; }
    public int MaxMessageLength { get; set; }
    public bool AllowReferenceImage { get; set; }
    public string? AllergenInfo { get; set; }
    public Guid? BrandId { get; set; }
    public string? SeoTitle { get; set; }
    public string? SeoDescription { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class ProductImage : TenantEntity
{
    public Guid ProductId { get; set; }
    public string ThumbUrl { get; set; } = string.Empty;
    public string MediumUrl { get; set; } = string.Empty;
    public string LargeUrl { get; set; } = string.Empty;
    public string StorageKey { get; set; } = string.Empty;
    public string? AltText { get; set; }
    public int SortOrder { get; set; }
    public bool IsPrimary { get; set; }
}

public sealed class ProductCategory : TenantEntity
{
    public Guid ProductId { get; set; }
    public Guid CategoryId { get; set; }
}
