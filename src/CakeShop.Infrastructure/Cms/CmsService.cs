using System.Security.Claims;
using System.Text.Json;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Cms;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.Cms;

public sealed class CmsService(AppDbContext db, IFileStorage files, RichTextSanitizer sanitizer,
    IHttpContextAccessor httpContextAccessor) : ICmsService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<CmsBannerResponse>> ListBannersAsync(CancellationToken ct) =>
        (await db.CmsBanners.AsNoTracking().OrderBy(x => x.Position).ThenBy(x => x.SortOrder).ThenBy(x => x.Title).ToListAsync(ct)).Select(Map).ToArray();

    public async Task<CmsBannerResponse?> SaveBannerAsync(Guid? id, CmsBannerRequest request, CancellationToken ct)
    {
        ValidateText(request.Title, 200, "Title"); ValidateUrl(request.ImageUrl, false); ValidateUrl(request.LinkUrl, true);
        ValidateSchedule(request.PublishAtUtc, request.UnpublishAtUtc);
        if (request.Position is not ("HomeTop" or "HomeMid" or "HomeBottom")) throw new ArgumentException("Banner position is invalid.");
        var entity = id.HasValue ? await db.CmsBanners.SingleOrDefaultAsync(x => x.Id == id, ct) : new CmsBanner();
        if (entity is null) return null;
        entity.Title = request.Title.Trim(); entity.Subtitle = TrimOrNull(request.Subtitle); entity.ImageUrl = request.ImageUrl.Trim();
        entity.LinkUrl = TrimOrNull(request.LinkUrl); entity.Position = request.Position; entity.SortOrder = request.SortOrder;
        entity.IsPublished = request.IsPublished; entity.PublishAtUtc = request.PublishAtUtc; entity.UnpublishAtUtc = request.UnpublishAtUtc;
        if (!id.HasValue) db.CmsBanners.Add(entity);
        Audit(id.HasValue ? "cms.banner.updated" : "cms.banner.created", "CmsBanner", entity.Id);
        await db.SaveChangesAsync(ct); return Map(entity);
    }

    public async Task<bool> DeleteBannerAsync(Guid id, CancellationToken ct)
    {
        var row = await db.CmsBanners.SingleOrDefaultAsync(x => x.Id == id, ct); if (row is null) return false;
        db.CmsBanners.Remove(row); Audit("cms.banner.deleted", "CmsBanner", row.Id); await db.SaveChangesAsync(ct); return true;
    }

    public async Task<IReadOnlyList<CmsPageResponse>> ListPagesAsync(CancellationToken ct) =>
        (await db.CmsPages.AsNoTracking().OrderBy(x => x.Title).ToListAsync(ct)).Select(Map).ToArray();

    public async Task<CmsPageResponse?> SavePageAsync(Guid? id, CmsPageRequest request, CancellationToken ct)
    {
        ValidateText(request.Title, 200, "Title"); ValidateSlug(request.Slug); ValidateSchedule(request.PublishAtUtc, request.UnpublishAtUtc);
        await EnsureUniquePageSlugAsync(request.Slug, id, ct);
        var entity = id.HasValue ? await db.CmsPages.SingleOrDefaultAsync(x => x.Id == id, ct) : new CmsPage();
        if (entity is null) return null;
        entity.Title = request.Title.Trim(); entity.Slug = NormalizeSlug(request.Slug); entity.Summary = TrimOrNull(request.Summary);
        entity.BodyHtml = sanitizer.Sanitize(request.BodyHtml); entity.IsPublished = request.IsPublished;
        entity.PublishAtUtc = request.PublishAtUtc; entity.UnpublishAtUtc = request.UnpublishAtUtc;
        entity.SeoTitle = TrimOrNull(request.SeoTitle); entity.SeoDescription = TrimOrNull(request.SeoDescription);
        if (!id.HasValue) db.CmsPages.Add(entity);
        Audit(id.HasValue ? "cms.page.updated" : "cms.page.created", "CmsPage", entity.Id);
        await db.SaveChangesAsync(ct); return Map(entity);
    }

    public async Task<bool> DeletePageAsync(Guid id, CancellationToken ct)
    {
        var row = await db.CmsPages.SingleOrDefaultAsync(x => x.Id == id, ct); if (row is null) return false;
        db.CmsPages.Remove(row); Audit("cms.page.deleted", "CmsPage", id); await db.SaveChangesAsync(ct); return true;
    }

    public async Task<IReadOnlyList<CmsFaqResponse>> ListFaqsAsync(CancellationToken ct) =>
        (await db.CmsFaqs.AsNoTracking().OrderBy(x => x.SortOrder).ThenBy(x => x.Question).ToListAsync(ct)).Select(Map).ToArray();

    public async Task<CmsFaqResponse?> SaveFaqAsync(Guid? id, CmsFaqRequest request, CancellationToken ct)
    {
        ValidateText(request.Question, 500, "Question");
        var entity = id.HasValue ? await db.CmsFaqs.SingleOrDefaultAsync(x => x.Id == id, ct) : new CmsFaq();
        if (entity is null) return null;
        entity.Question = request.Question.Trim(); entity.AnswerHtml = sanitizer.Sanitize(request.AnswerHtml);
        entity.SortOrder = request.SortOrder; entity.IsPublished = request.IsPublished;
        if (!id.HasValue) db.CmsFaqs.Add(entity);
        Audit(id.HasValue ? "cms.faq.updated" : "cms.faq.created", "CmsFaq", entity.Id);
        await db.SaveChangesAsync(ct); return Map(entity);
    }

    public async Task<bool> DeleteFaqAsync(Guid id, CancellationToken ct)
    {
        var row = await db.CmsFaqs.SingleOrDefaultAsync(x => x.Id == id, ct); if (row is null) return false;
        db.CmsFaqs.Remove(row); Audit("cms.faq.deleted", "CmsFaq", id); await db.SaveChangesAsync(ct); return true;
    }

    public async Task<IReadOnlyList<CmsBlogPostResponse>> ListPostsAsync(CancellationToken ct) =>
        (await db.CmsBlogPosts.AsNoTracking().OrderByDescending(x => x.PublishAtUtc ?? x.CreatedAt).ToListAsync(ct)).Select(Map).ToArray();

    public async Task<CmsBlogPostResponse?> SavePostAsync(Guid? id, CmsBlogPostRequest request, CancellationToken ct)
    {
        ValidateText(request.Title, 240, "Title"); ValidateSlug(request.Slug); ValidateSchedule(request.PublishAtUtc, request.UnpublishAtUtc);
        ValidateUrl(request.CoverImageUrl, true); await EnsureUniquePostSlugAsync(request.Slug, id, ct);
        var entity = id.HasValue ? await db.CmsBlogPosts.SingleOrDefaultAsync(x => x.Id == id, ct) : new CmsBlogPost();
        if (entity is null) return null;
        entity.Title = request.Title.Trim(); entity.Slug = NormalizeSlug(request.Slug); entity.Summary = TrimOrNull(request.Summary);
        entity.BodyHtml = sanitizer.Sanitize(request.BodyHtml); entity.CoverImageUrl = TrimOrNull(request.CoverImageUrl);
        entity.AuthorName = TrimOrNull(request.AuthorName); entity.IsPublished = request.IsPublished;
        entity.PublishAtUtc = request.PublishAtUtc; entity.UnpublishAtUtc = request.UnpublishAtUtc;
        entity.SeoTitle = TrimOrNull(request.SeoTitle); entity.SeoDescription = TrimOrNull(request.SeoDescription);
        if (!id.HasValue) db.CmsBlogPosts.Add(entity);
        Audit(id.HasValue ? "cms.blog-post.updated" : "cms.blog-post.created", "CmsBlogPost", entity.Id);
        await db.SaveChangesAsync(ct); return Map(entity);
    }

    public async Task<bool> DeletePostAsync(Guid id, CancellationToken ct)
    {
        var row = await db.CmsBlogPosts.SingleOrDefaultAsync(x => x.Id == id, ct); if (row is null) return false;
        db.CmsBlogPosts.Remove(row); Audit("cms.blog-post.deleted", "CmsBlogPost", id); await db.SaveChangesAsync(ct); return true;
    }

    public async Task<IReadOnlyList<CmsMenuResponse>> ListMenusAsync(CancellationToken ct)
    {
        var menus = await db.CmsMenus.AsNoTracking().OrderBy(x => x.Location).ToListAsync(ct);
        var ids = menus.Select(x => x.Id).ToArray();
        var items = await db.CmsMenuItems.AsNoTracking().Where(x => ids.Contains(x.MenuId)).OrderBy(x => x.SortOrder).ToListAsync(ct);
        return menus.Select(menu => new CmsMenuResponse(menu.Id, menu.Name, menu.Location, BuildMenu(items, menu.Id, null))).ToArray();
    }

    public async Task<CmsMenuResponse?> SaveMenuAsync(Guid? id, CmsMenuRequest request, CancellationToken ct)
    {
        ValidateText(request.Name, 120, "Name");
        if (request.Location is not ("Header" or "Footer")) throw new ArgumentException("Menu location must be Header or Footer.");
        if (request.Items.Count > 100) throw new ArgumentException("A menu cannot contain more than 100 items.");
        var entity = id.HasValue ? await db.CmsMenus.Include(x => x.Items).SingleOrDefaultAsync(x => x.Id == id, ct) : new CmsMenu();
        if (entity is null) return null;
        var ids = request.Items.Select(x => x.Id ?? Guid.NewGuid()).ToHashSet();
        if (request.Items.Any(x => x.ParentItemId.HasValue && !ids.Contains(x.ParentItemId.Value)))
            throw new ArgumentException("Every parent menu item must belong to this menu.");
        if (request.Items.Any(x => x.ParentItemId == x.Id)) throw new ArgumentException("A menu item cannot be its own parent.");
        entity.Name = request.Name.Trim(); entity.Location = request.Location;
        if (!id.HasValue) db.CmsMenus.Add(entity);
        else db.CmsMenuItems.RemoveRange(entity.Items);
        var itemMap = request.Items.Select((item, index) => new CmsMenuItem
        {
            Id = item.Id ?? Guid.NewGuid(), MenuId = entity.Id, ParentItemId = item.ParentItemId,
            Label = item.Label.Trim(), Url = item.Url.Trim(), IsExternal = item.IsExternal, SortOrder = index
        }).ToDictionary(x => x.Id);
        foreach (var item in itemMap.Values)
        {
            if (string.IsNullOrWhiteSpace(item.Label) || item.Label.Length > 160) throw new ArgumentException("Menu item labels must contain 1 to 160 characters.");
            ValidateUrl(item.Url, false);
            if (item.ParentItemId.HasValue && !itemMap.ContainsKey(item.ParentItemId.Value)) throw new ArgumentException("Menu parent is invalid.");
            db.CmsMenuItems.Add(item);
        }
        Audit(id.HasValue ? "cms.menu.updated" : "cms.menu.created", "CmsMenu", entity.Id);
        await db.SaveChangesAsync(ct);
        return new CmsMenuResponse(entity.Id, entity.Name, entity.Location, BuildMenu(itemMap.Values.ToList(), entity.Id, null));
    }

    public async Task<bool> DeleteMenuAsync(Guid id, CancellationToken ct)
    {
        var menu = await db.CmsMenus.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (menu is null) return false;
        db.CmsMenus.Remove(menu);
        Audit("cms.menu.deleted", "CmsMenu", menu.Id);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<CmsFeaturedItemResponse>> ListFeaturedAsync(CancellationToken ct)
    {
        var all = await db.CmsFeaturedItems.AsNoTracking().OrderBy(x => x.Kind).ThenBy(x => x.SortOrder).ToListAsync(ct);
        return await MapFeaturedAsync(all, ct);
    }

    public async Task<bool> SaveFeaturedAsync(IReadOnlyList<CmsFeaturedItemRequest> items, CancellationToken ct)
    {
        if (items.Count > 50) throw new ArgumentException("No more than 50 home-page featured items are allowed.");
        foreach (var item in items)
        {
            if (item.Kind is not ("Product" or "Category") || item.TargetId == Guid.Empty)
                throw new ArgumentException("Featured items must target a product or category.");
            if (item.StartsAtUtc.HasValue && item.EndsAtUtc.HasValue && item.EndsAtUtc <= item.StartsAtUtc)
                throw new ArgumentException("Featured item end time must follow its start time.");
            var exists = item.Kind == "Product" ? await db.Products.AnyAsync(x => x.Id == item.TargetId, ct)
                : await db.Categories.AnyAsync(x => x.Id == item.TargetId, ct);
            if (!exists) throw new ArgumentException("A featured product or category was not found in this tenant.");
        }
        db.CmsFeaturedItems.RemoveRange(await db.CmsFeaturedItems.ToListAsync(ct));
        db.CmsFeaturedItems.AddRange(items.Select((item, i) => new CmsFeaturedItem
        {
            Kind = item.Kind, TargetId = item.TargetId, Label = TrimOrNull(item.Label), SortOrder = item.SortOrder == 0 ? i : item.SortOrder,
            IsActive = item.IsActive, StartsAtUtc = item.StartsAtUtc, EndsAtUtc = item.EndsAtUtc
        }));
        Audit("cms.home-featured.updated", "CmsFeaturedItem", Guid.Empty); await db.SaveChangesAsync(ct); return true;
    }

    public async Task<CmsSiteSettingsResponse> GetSiteSettingsAsync(CancellationToken ct)
    {
        var row = await db.CmsSiteSettings.AsNoTracking().SingleOrDefaultAsync(ct);
        return row is null ? new(null, null, null, []) : Map(row);
    }

    public async Task<CmsSiteSettingsResponse> SaveSiteSettingsAsync(CmsSiteSettingsRequest request, CancellationToken ct)
    {
        if (request.SocialLinks.Count > 12) throw new ArgumentException("No more than 12 social links are allowed.");
        foreach (var link in request.SocialLinks) { ValidateText(link.Label, 60, "Social link label"); ValidateUrl(link.Url, false, absoluteOnly: true); }
        var row = await db.CmsSiteSettings.SingleOrDefaultAsync(ct);
        var isNew = row is null;
        row ??= new CmsSiteSettings();
        row.ContactEmail = TrimOrNull(request.ContactEmail); row.ContactPhone = TrimOrNull(request.ContactPhone);
        row.ContactAddress = TrimOrNull(request.ContactAddress); row.SocialLinksJson = JsonSerializer.Serialize(request.SocialLinks, JsonOptions);
        if (isNew) db.CmsSiteSettings.Add(row);
        Audit("cms.site-settings.updated", "CmsSiteSettings", row.Id); await db.SaveChangesAsync(ct); return Map(row);
    }

    public async Task<CmsImageResponse> UploadImageAsync(Stream stream, string fileName, CancellationToken ct)
    {
        var tenantId = db.CurrentTenantId ?? throw new InvalidOperationException("Tenant context is required for CMS image uploads.");
        var image = await files.StoreImageAsync(tenantId, "cms", Guid.NewGuid(), stream, fileName, ct);
        return new(image.StorageKey, image.ThumbUrl, image.MediumUrl, image.LargeUrl);
    }

    public async Task<CmsHomeResponse> GetHomeAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var bannerRows = await db.CmsBanners.AsNoTracking().Where(x => x.IsPublished && (!x.PublishAtUtc.HasValue || x.PublishAtUtc <= now) && (!x.UnpublishAtUtc.HasValue || x.UnpublishAtUtc > now))
            .OrderBy(x => x.Position).ThenBy(x => x.SortOrder).ToListAsync(ct);
        var banners = bannerRows.Select(Map).ToArray();
        var featured = await db.CmsFeaturedItems.AsNoTracking().Where(x => x.IsActive && (!x.StartsAtUtc.HasValue || x.StartsAtUtc <= now) && (!x.EndsAtUtc.HasValue || x.EndsAtUtc > now))
            .OrderBy(x => x.Kind).ThenBy(x => x.SortOrder).ToListAsync(ct);
        var mapped = await MapFeaturedAsync(featured, ct);
        var settings = await GetSiteSettingsAsync(ct);
        var recentRows = await PublishedPostsQuery(now).OrderByDescending(x => x.PublishAtUtc ?? x.CreatedAt).Take(3).ToListAsync(ct);
        var recentPosts = recentRows.Select(Map).ToArray();
        var header = await GetPublicMenuAsync("Header", ct); var footer = await GetPublicMenuAsync("Footer", ct);
        var theme = await db.TenantThemes.AsNoTracking().Select(x => new { x.SeoTitle, x.SeoDescription }).SingleOrDefaultAsync(ct);
        return new(banners, mapped.Where(x => x.Kind == "Category").Select(x => new CmsHomeCategory(x.TargetId, x.Name, x.Slug, x.ImageUrl)).ToArray(),
            mapped.Where(x => x.Kind == "Product").Select(x => new CmsHomeProduct(x.TargetId, x.Name, x.Slug, x.ImageUrl, x.Price ?? 0m)).ToArray(),
            recentPosts, header, footer, settings, theme?.SeoTitle, theme?.SeoDescription);
    }

    public async Task<CmsPageResponse?> GetPublishedPageAsync(string slug, CancellationToken ct)
    {
        var now = DateTime.UtcNow; var normalized = NormalizeSlug(slug);
        var row = await db.CmsPages.AsNoTracking().Where(x => x.Slug == normalized && x.IsPublished &&
            (!x.PublishAtUtc.HasValue || x.PublishAtUtc <= now) && (!x.UnpublishAtUtc.HasValue || x.UnpublishAtUtc > now))
            .Select(x => new CmsPageResponse(x.Id, x.Title, x.Slug, x.Summary, x.BodyHtml, x.IsPublished, x.PublishAtUtc, x.UnpublishAtUtc, x.SeoTitle, x.SeoDescription))
            .SingleOrDefaultAsync(ct);
        return row is null ? null : row with { BodyHtml = sanitizer.Sanitize(row.BodyHtml) };
    }

    public async Task<IReadOnlyList<CmsFaqResponse>> GetPublishedFaqsAsync(CancellationToken ct) =>
        (await db.CmsFaqs.AsNoTracking().Where(x => x.IsPublished).OrderBy(x => x.SortOrder)
            .Select(x => new CmsFaqResponse(x.Id, x.Question, x.AnswerHtml, x.SortOrder, x.IsPublished)).ToListAsync(ct))
            .Select(x => x with { AnswerHtml = sanitizer.Sanitize(x.AnswerHtml) }).ToArray();

    public async Task<IReadOnlyList<CmsBlogPostResponse>> GetPublishedPostsAsync(CancellationToken ct) =>
        (await PublishedPostsQuery(DateTime.UtcNow).AsNoTracking().OrderByDescending(x => x.PublishAtUtc ?? x.CreatedAt)
            .Select(x => new CmsBlogPostResponse(x.Id, x.Title, x.Slug, x.Summary, x.BodyHtml, x.CoverImageUrl, x.AuthorName,
                x.IsPublished, x.PublishAtUtc, x.UnpublishAtUtc, x.SeoTitle, x.SeoDescription)).ToListAsync(ct))
            .Select(Sanitize).ToArray();

    public async Task<IReadOnlyList<CmsBannerResponse>> GetPublishedBannersAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var rows = await db.CmsBanners.AsNoTracking().Where(x => x.IsPublished && (!x.PublishAtUtc.HasValue || x.PublishAtUtc <= now) &&
            (!x.UnpublishAtUtc.HasValue || x.UnpublishAtUtc > now)).OrderBy(x => x.Position).ThenBy(x => x.SortOrder).ToListAsync(ct);
        return rows.Select(Map).ToArray();
    }

    public async Task<CmsBlogPostResponse?> GetPublishedPostAsync(string slug, CancellationToken ct)
    {
        var now = DateTime.UtcNow; var normalized = NormalizeSlug(slug);
        var row = await PublishedPostsQuery(now).AsNoTracking().Where(x => x.Slug == normalized)
            .Select(x => new CmsBlogPostResponse(x.Id, x.Title, x.Slug, x.Summary, x.BodyHtml, x.CoverImageUrl, x.AuthorName,
                x.IsPublished, x.PublishAtUtc, x.UnpublishAtUtc, x.SeoTitle, x.SeoDescription)).SingleOrDefaultAsync(ct);
        return row is null ? null : Sanitize(row);
    }

    public async Task<IReadOnlyList<CmsMenuItemResponse>> GetPublicMenuAsync(string location, CancellationToken ct)
    {
        var menu = await db.CmsMenus.AsNoTracking().SingleOrDefaultAsync(x => x.Location == location, ct);
        if (menu is null) return [];
        var items = await db.CmsMenuItems.AsNoTracking().Where(x => x.MenuId == menu.Id).OrderBy(x => x.SortOrder).ToListAsync(ct);
        return BuildMenu(items, menu.Id, null);
    }

    public async Task<IReadOnlyList<CmsSitemapEntry>> GetSitemapAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var pages = await db.CmsPages.AsNoTracking().Where(x => x.IsPublished && (!x.PublishAtUtc.HasValue || x.PublishAtUtc <= now) && (!x.UnpublishAtUtc.HasValue || x.UnpublishAtUtc > now))
            .Select(x => new CmsSitemapEntry("/pages/" + x.Slug, x.UpdatedAt ?? x.CreatedAt, "monthly", 0.6)).ToListAsync(ct);
        var posts = await PublishedPostsQuery(now).AsNoTracking().Select(x => new CmsSitemapEntry("/blog/" + x.Slug, x.UpdatedAt ?? x.CreatedAt, "monthly", 0.5)).ToListAsync(ct);
        var categories = await db.Categories.AsNoTracking().Where(x => x.IsActive)
            .Select(x => new CmsSitemapEntry("/category/" + x.Slug, x.UpdatedAt ?? x.CreatedAt, "weekly", 0.6)).ToListAsync(ct);
        var catalog = await db.Products.AsNoTracking().Where(x => x.IsActive).Select(x => new CmsSitemapEntry("/product/" + x.Slug, x.UpdatedAt ?? x.CreatedAt, "weekly", 0.7)).ToListAsync(ct);
        return new CmsSitemapEntry[] { new("/", DateTime.UtcNow, "daily", 1), new("/shop", DateTime.UtcNow, "daily", 0.8), new("/faq", DateTime.UtcNow, "monthly", 0.4) }
            .Concat(pages).Concat(posts).Concat(categories).Concat(catalog).ToArray();
    }

    private IQueryable<CmsBlogPost> PublishedPostsQuery(DateTime now) => db.CmsBlogPosts.Where(x => x.IsPublished &&
        (!x.PublishAtUtc.HasValue || x.PublishAtUtc <= now) && (!x.UnpublishAtUtc.HasValue || x.UnpublishAtUtc > now));

    private async Task<IReadOnlyList<CmsFeaturedItemResponse>> MapFeaturedAsync(IReadOnlyList<CmsFeaturedItem> items, CancellationToken ct)
    {
        var categoryIds = items.Where(x => x.Kind == "Category").Select(x => x.TargetId).Distinct().ToArray();
        var productIds = items.Where(x => x.Kind == "Product").Select(x => x.TargetId).Distinct().ToArray();
        var categories = await db.Categories.AsNoTracking().Where(x => categoryIds.Contains(x.Id) && x.IsActive)
            .ToDictionaryAsync(x => x.Id, x => new { x.Name, x.Slug, x.ImageUrl }, ct);
        var products = await db.Products.AsNoTracking().Where(x => productIds.Contains(x.Id) && x.IsActive)
            .Select(x => new { x.Id, x.Name, x.Slug, x.BasePrice, ImageUrl = db.ProductImages.Where(i => i.ProductId == x.Id)
                .OrderBy(i => i.SortOrder).Select(i => (string?)i.MediumUrl).FirstOrDefault() })
            .ToDictionaryAsync(x => x.Id, ct);
        var result = new List<CmsFeaturedItemResponse>(items.Count);
        foreach (var item in items)
        {
            if (item.Kind == "Category" && categories.TryGetValue(item.TargetId, out var category))
                result.Add(new(item.Id, item.Kind, item.TargetId, item.Label, item.SortOrder, item.IsActive, item.StartsAtUtc, item.EndsAtUtc, category.Name, category.Slug, category.ImageUrl, null));
            else if (item.Kind == "Product" && products.TryGetValue(item.TargetId, out var product))
                result.Add(new(item.Id, item.Kind, item.TargetId, item.Label, item.SortOrder, item.IsActive, item.StartsAtUtc, item.EndsAtUtc, product.Name, product.Slug, product.ImageUrl, product.BasePrice));
        }
        return result;
    }

    private IReadOnlyList<CmsMenuItemResponse> BuildMenu(IEnumerable<CmsMenuItem> items, Guid menuId, Guid? parentId)
    {
        var all = items.Where(x => x.MenuId == menuId).ToArray(); var path = new HashSet<Guid>();
        IReadOnlyList<CmsMenuItemResponse> Build(Guid? parent) => all.Where(x => x.ParentItemId == parent).OrderBy(x => x.SortOrder)
            .Where(x => path.Add(x.Id)).Select(x => new CmsMenuItemResponse(x.Id, x.Label, x.Url, x.IsExternal, x.SortOrder, Build(x.Id))).ToArray();
        return Build(parentId);
    }

    private async Task EnsureUniquePageSlugAsync(string slug, Guid? id, CancellationToken ct)
    { var key = NormalizeSlug(slug); if (await db.CmsPages.AnyAsync(x => x.Slug == key && (!id.HasValue || x.Id != id.Value), ct)) throw new ArgumentException("A page already uses this slug."); }
    private async Task EnsureUniquePostSlugAsync(string slug, Guid? id, CancellationToken ct)
    { var key = NormalizeSlug(slug); if (await db.CmsBlogPosts.AnyAsync(x => x.Slug == key && (!id.HasValue || x.Id != id.Value), ct)) throw new ArgumentException("A blog post already uses this slug."); }

    private void Audit(string action, string entity, Guid id)
    {
        var userId = Guid.TryParse(httpContextAccessor.HttpContext?.User.FindFirstValue("sub"), out var parsed) ? parsed : (Guid?)null;
        db.AuditLogs.Add(new AuditLog { Action = action, Entity = entity, EntityId = id, UserId = userId,
            IpAddress = httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString(), At = DateTime.UtcNow });
    }

    private static string NormalizeSlug(string slug) => string.Join('-', slug.Trim().ToLowerInvariant().Split([' ', '/'], StringSplitOptions.RemoveEmptyEntries));
    private static string? TrimOrNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static void ValidateSlug(string slug)
    {
        if (string.IsNullOrWhiteSpace(slug) || slug.Length > 180 || slug.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '-' or '_')))
            throw new ArgumentException("Slug must contain only letters, numbers, hyphens, or underscores.");
    }
    private static void ValidateText(string value, int max, string field)
    { if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > max) throw new ArgumentException($"{field} is required and cannot exceed {max} characters."); }
    private static void ValidateUrl(string? value, bool nullable, bool absoluteOnly = false)
    {
        if (string.IsNullOrWhiteSpace(value)) { if (nullable) return; throw new ArgumentException("A URL is required."); }
        if (value.Length > 1000 || value.StartsWith("//", StringComparison.Ordinal) || value.Any(char.IsControl)) throw new ArgumentException("URL is invalid.");
        if (Uri.TryCreate(value, UriKind.Absolute, out var uri))
        {
            if (uri.Scheme is not ("https" or "http" or "mailto" or "tel")) throw new ArgumentException("Only HTTP, HTTPS, mailto, and tel links are allowed.");
        }
        else if (absoluteOnly || !value.StartsWith('/')) throw new ArgumentException("URL must be an absolute HTTP(S) link or a local path.");
    }
    private static void ValidateSchedule(DateTime? start, DateTime? end)
    { if (start.HasValue && end.HasValue && end <= start) throw new ArgumentException("Unpublish time must be after publish time."); }

    private static CmsBannerResponse Map(CmsBanner x) => new(x.Id, x.Title, x.Subtitle, x.ImageUrl, x.LinkUrl, x.Position, x.SortOrder, x.IsPublished, x.PublishAtUtc, x.UnpublishAtUtc);
    private static CmsPageResponse Map(CmsPage x) => new(x.Id, x.Title, x.Slug, x.Summary, x.BodyHtml, x.IsPublished, x.PublishAtUtc, x.UnpublishAtUtc, x.SeoTitle, x.SeoDescription);
    private CmsFaqResponse Map(CmsFaq x) => new(x.Id, x.Question, sanitizer.Sanitize(x.AnswerHtml), x.SortOrder, x.IsPublished);
    private CmsBlogPostResponse Map(CmsBlogPost x) => Sanitize(new(x.Id, x.Title, x.Slug, x.Summary, x.BodyHtml, x.CoverImageUrl, x.AuthorName, x.IsPublished, x.PublishAtUtc, x.UnpublishAtUtc, x.SeoTitle, x.SeoDescription));
    private static CmsSiteSettingsResponse Map(CmsSiteSettings x) => new(x.ContactEmail, x.ContactPhone, x.ContactAddress,
        JsonSerializer.Deserialize<IReadOnlyList<CmsSocialLink>>(x.SocialLinksJson, JsonOptions) ?? []);
    private CmsBlogPostResponse Sanitize(CmsBlogPostResponse x) => x with { BodyHtml = sanitizer.Sanitize(x.BodyHtml) };
}
