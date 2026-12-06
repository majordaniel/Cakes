using CakeShop.Application.Cms;
using CakeShop.Infrastructure.Cms;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;

namespace CakeShop.Api.Controllers.Store;

[ApiController]
[Route("api/v1/store")]
public sealed class StoreCmsController(ICmsService cms) : ControllerBase
{
    [HttpGet("home")]
    [OutputCache(PolicyName = "StoreCatalog")]
    public Task<CmsHomeResponse> Home(CancellationToken ct) => cms.GetHomeAsync(ct);

    [HttpGet("banners")]
    [OutputCache(PolicyName = "StoreCatalog")]
    public Task<IReadOnlyList<CmsBannerResponse>> Banners(CancellationToken ct) => cms.GetPublishedBannersAsync(ct);

    [HttpGet("pages/{slug}")]
    [OutputCache(PolicyName = "StoreCatalog")]
    public async Task<IActionResult> Page(string slug, CancellationToken ct)
    { var row = await cms.GetPublishedPageAsync(slug, ct); return row is null ? NotFound(new { code = "PAGE_NOT_FOUND" }) : Ok(row); }

    [HttpGet("faqs")]
    [OutputCache(PolicyName = "StoreCatalog")]
    public Task<IReadOnlyList<CmsFaqResponse>> Faqs(CancellationToken ct) => cms.GetPublishedFaqsAsync(ct);

    [HttpGet("blog")]
    [OutputCache(PolicyName = "StoreCatalog")]
    public Task<IReadOnlyList<CmsBlogPostResponse>> Blog(CancellationToken ct) => cms.GetPublishedPostsAsync(ct);

    [HttpGet("blog/{slug}")]
    [OutputCache(PolicyName = "StoreCatalog")]
    public async Task<IActionResult> BlogPost(string slug, CancellationToken ct)
    { var row = await cms.GetPublishedPostAsync(slug, ct); return row is null ? NotFound(new { code = "BLOG_POST_NOT_FOUND" }) : Ok(row); }

    [HttpGet("menus/{location}")]
    [OutputCache(PolicyName = "StoreCatalog")]
    public async Task<IActionResult> Menu(string location, CancellationToken ct)
    {
        if (location is not ("Header" or "Footer")) return BadRequest(new { code = "INVALID_MENU_LOCATION" });
        return Ok(await cms.GetPublicMenuAsync(location, ct));
    }

    [HttpGet("sitemap")]
    [OutputCache(PolicyName = "StoreCatalog")]
    public Task<IReadOnlyList<CmsSitemapEntry>> Sitemap(CancellationToken ct) => cms.GetSitemapAsync(ct);
}
