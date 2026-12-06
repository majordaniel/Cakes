using CakeShop.Domain.Common;

namespace CakeShop.Domain.Entities;

public sealed class CmsBanner : TenantEntity
{
    public string Title { get; set; } = string.Empty;
    public string? Subtitle { get; set; }
    public string ImageUrl { get; set; } = string.Empty;
    public string? LinkUrl { get; set; }
    public string Position { get; set; } = "HomeTop";
    public int SortOrder { get; set; }
    public bool IsPublished { get; set; }
    public DateTime? PublishAtUtc { get; set; }
    public DateTime? UnpublishAtUtc { get; set; }
}

public sealed class CmsPage : TenantEntity
{
    public string Title { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Summary { get; set; }
    public string BodyHtml { get; set; } = string.Empty;
    public bool IsPublished { get; set; }
    public DateTime? PublishAtUtc { get; set; }
    public DateTime? UnpublishAtUtc { get; set; }
    public string? SeoTitle { get; set; }
    public string? SeoDescription { get; set; }
}

public sealed class CmsFaq : TenantEntity
{
    public string Question { get; set; } = string.Empty;
    public string AnswerHtml { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsPublished { get; set; }
}

public sealed class CmsBlogPost : TenantEntity
{
    public string Title { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Summary { get; set; }
    public string BodyHtml { get; set; } = string.Empty;
    public string? CoverImageUrl { get; set; }
    public string? AuthorName { get; set; }
    public bool IsPublished { get; set; }
    public DateTime? PublishAtUtc { get; set; }
    public DateTime? UnpublishAtUtc { get; set; }
    public string? SeoTitle { get; set; }
    public string? SeoDescription { get; set; }
}

public sealed class CmsMenu : TenantEntity
{
    public string Name { get; set; } = string.Empty;
    public string Location { get; set; } = "Header";
    public List<CmsMenuItem> Items { get; set; } = [];
}

public sealed class CmsMenuItem : TenantEntity
{
    public Guid MenuId { get; set; }
    public Guid? ParentItemId { get; set; }
    public string Label { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public bool IsExternal { get; set; }
    public int SortOrder { get; set; }
}

public sealed class CmsFeaturedItem : TenantEntity
{
    public string Kind { get; set; } = "Product";
    public Guid TargetId { get; set; }
    public string? Label { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime? StartsAtUtc { get; set; }
    public DateTime? EndsAtUtc { get; set; }
}

public sealed class CmsSiteSettings : TenantEntity
{
    public string SocialLinksJson { get; set; } = "[]";
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    public string? ContactAddress { get; set; }
}
