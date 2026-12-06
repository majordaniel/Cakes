namespace CakeShop.Application.Cms;

/// <summary>Fields used to create or edit a storefront banner.</summary>
public sealed record CmsBannerRequest(string Title, string? Subtitle, string ImageUrl, string? LinkUrl,
    string Position, int SortOrder, bool IsPublished, DateTime? PublishAtUtc, DateTime? UnpublishAtUtc);
/// <summary>Editable CMS banner.</summary>
public sealed record CmsBannerResponse(Guid Id, string Title, string? Subtitle, string ImageUrl, string? LinkUrl,
    string Position, int SortOrder, bool IsPublished, DateTime? PublishAtUtc, DateTime? UnpublishAtUtc);
/// <summary>Fields used to create or edit a static content page.</summary>
public sealed record CmsPageRequest(string Title, string Slug, string? Summary, string BodyHtml, bool IsPublished,
    DateTime? PublishAtUtc, DateTime? UnpublishAtUtc, string? SeoTitle, string? SeoDescription);
/// <summary>CMS page returned to authorized staff.</summary>
public sealed record CmsPageResponse(Guid Id, string Title, string Slug, string? Summary, string BodyHtml, bool IsPublished,
    DateTime? PublishAtUtc, DateTime? UnpublishAtUtc, string? SeoTitle, string? SeoDescription);
/// <summary>Fields used to create or edit a frequently asked question.</summary>
public sealed record CmsFaqRequest(string Question, string AnswerHtml, int SortOrder, bool IsPublished);
/// <summary>CMS FAQ returned to staff or storefront.</summary>
public sealed record CmsFaqResponse(Guid Id, string Question, string AnswerHtml, int SortOrder, bool IsPublished);
/// <summary>Fields used to create or edit a blog post.</summary>
public sealed record CmsBlogPostRequest(string Title, string Slug, string? Summary, string BodyHtml, string? CoverImageUrl,
    string? AuthorName, bool IsPublished, DateTime? PublishAtUtc, DateTime? UnpublishAtUtc,
    string? SeoTitle, string? SeoDescription);
/// <summary>Blog post returned by the CMS API.</summary>
public sealed record CmsBlogPostResponse(Guid Id, string Title, string Slug, string? Summary, string BodyHtml,
    string? CoverImageUrl, string? AuthorName, bool IsPublished, DateTime? PublishAtUtc, DateTime? UnpublishAtUtc,
    string? SeoTitle, string? SeoDescription);
/// <summary>Menu item editing contract.</summary>
public sealed record CmsMenuItemRequest(Guid? Id, Guid? ParentItemId, string Label, string Url, bool IsExternal, int SortOrder);
/// <summary>Menu editing contract.</summary>
public sealed record CmsMenuRequest(string Name, string Location, IReadOnlyList<CmsMenuItemRequest> Items);
/// <summary>Menu item used in a public menu tree.</summary>
public sealed record CmsMenuItemResponse(Guid Id, string Label, string Url, bool IsExternal, int SortOrder,
    IReadOnlyList<CmsMenuItemResponse> Children);
/// <summary>Menu returned by the CMS API.</summary>
public sealed record CmsMenuResponse(Guid Id, string Name, string Location, IReadOnlyList<CmsMenuItemResponse> Items);
/// <summary>A product or category configured for a storefront feature section.</summary>
public sealed record CmsFeaturedItemRequest(string Kind, Guid TargetId, string? Label, int SortOrder,
    bool IsActive, DateTime? StartsAtUtc, DateTime? EndsAtUtc);
/// <summary>Featured item with the storefront presentation fields.</summary>
public sealed record CmsFeaturedItemResponse(Guid Id, string Kind, Guid TargetId, string? Label, int SortOrder,
    bool IsActive, DateTime? StartsAtUtc, DateTime? EndsAtUtc, string Name, string Slug, string? ImageUrl, decimal? Price);
/// <summary>Tenant social links and public contact details.</summary>
public sealed record CmsSiteSettingsRequest(string? ContactEmail, string? ContactPhone, string? ContactAddress,
    IReadOnlyList<CmsSocialLink> SocialLinks);
/// <summary>One tenant social profile link.</summary>
public sealed record CmsSocialLink(string Label, string Url);
/// <summary>Public settings displayed by tenant storefronts.</summary>
public sealed record CmsSiteSettingsResponse(string? ContactEmail, string? ContactPhone, string? ContactAddress,
    IReadOnlyList<CmsSocialLink> SocialLinks);
/// <summary>Product teaser for CMS home content.</summary>
public sealed record CmsHomeProduct(Guid Id, string Name, string Slug, string? ImageUrl, decimal Price);
/// <summary>Category teaser for CMS home content.</summary>
public sealed record CmsHomeCategory(Guid Id, string Name, string Slug, string? ImageUrl);
/// <summary>Published homepage content for a tenant.</summary>
public sealed record CmsHomeResponse(IReadOnlyList<CmsBannerResponse> Banners,
    IReadOnlyList<CmsHomeCategory> FeaturedCategories, IReadOnlyList<CmsHomeProduct> FeaturedProducts,
    IReadOnlyList<CmsBlogPostResponse> RecentPosts, IReadOnlyList<CmsMenuItemResponse> HeaderMenu,
    IReadOnlyList<CmsMenuItemResponse> FooterMenu, CmsSiteSettingsResponse SiteSettings,
    string? SeoTitle, string? SeoDescription);
/// <summary>CMS image upload result.</summary>
public sealed record CmsImageResponse(string StorageKey, string ThumbUrl, string MediumUrl, string LargeUrl);
/// <summary>Published page metadata used to create tenant sitemap entries.</summary>
public sealed record CmsSitemapEntry(string Path, DateTime? LastModifiedUtc, string? ChangeFrequency, double Priority);
