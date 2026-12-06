namespace CakeShop.Application.Cms;

public interface ICmsService
{
    Task<IReadOnlyList<CmsBannerResponse>> ListBannersAsync(CancellationToken ct);
    Task<CmsBannerResponse?> SaveBannerAsync(Guid? id, CmsBannerRequest request, CancellationToken ct);
    Task<bool> DeleteBannerAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<CmsPageResponse>> ListPagesAsync(CancellationToken ct);
    Task<CmsPageResponse?> SavePageAsync(Guid? id, CmsPageRequest request, CancellationToken ct);
    Task<bool> DeletePageAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<CmsFaqResponse>> ListFaqsAsync(CancellationToken ct);
    Task<CmsFaqResponse?> SaveFaqAsync(Guid? id, CmsFaqRequest request, CancellationToken ct);
    Task<bool> DeleteFaqAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<CmsBlogPostResponse>> ListPostsAsync(CancellationToken ct);
    Task<CmsBlogPostResponse?> SavePostAsync(Guid? id, CmsBlogPostRequest request, CancellationToken ct);
    Task<bool> DeletePostAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<CmsMenuResponse>> ListMenusAsync(CancellationToken ct);
    Task<CmsMenuResponse?> SaveMenuAsync(Guid? id, CmsMenuRequest request, CancellationToken ct);
    Task<bool> DeleteMenuAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<CmsFeaturedItemResponse>> ListFeaturedAsync(CancellationToken ct);
    Task<bool> SaveFeaturedAsync(IReadOnlyList<CmsFeaturedItemRequest> items, CancellationToken ct);
    Task<CmsSiteSettingsResponse> GetSiteSettingsAsync(CancellationToken ct);
    Task<CmsSiteSettingsResponse> SaveSiteSettingsAsync(CmsSiteSettingsRequest request, CancellationToken ct);
    Task<CmsImageResponse> UploadImageAsync(Stream stream, string fileName, CancellationToken ct);
    Task<CmsHomeResponse> GetHomeAsync(CancellationToken ct);
    Task<CmsPageResponse?> GetPublishedPageAsync(string slug, CancellationToken ct);
    Task<IReadOnlyList<CmsFaqResponse>> GetPublishedFaqsAsync(CancellationToken ct);
    Task<IReadOnlyList<CmsBlogPostResponse>> GetPublishedPostsAsync(CancellationToken ct);
    Task<IReadOnlyList<CmsBannerResponse>> GetPublishedBannersAsync(CancellationToken ct);
    Task<CmsBlogPostResponse?> GetPublishedPostAsync(string slug, CancellationToken ct);
    Task<IReadOnlyList<CmsMenuItemResponse>> GetPublicMenuAsync(string location, CancellationToken ct);
    Task<IReadOnlyList<CmsSitemapEntry>> GetSitemapAsync(CancellationToken ct);
}
