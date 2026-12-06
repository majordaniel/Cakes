using CakeShop.Api.Authorization;
using CakeShop.Application.Cms;
using CakeShop.Infrastructure.Cms;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin/cms")]
[HasPermission("cms.manage")]
public sealed class AdminCmsController(ICmsService cms) : ControllerBase
{
    [HttpGet("banners")]
    public Task<IReadOnlyList<CmsBannerResponse>> Banners(CancellationToken ct) => cms.ListBannersAsync(ct);
    [HttpPost("banners")]
    public Task<IActionResult> CreateBanner(CmsBannerRequest request, CancellationToken ct) => SaveResult(cms.SaveBannerAsync(null, request, ct), true);
    [HttpPut("banners/{id:guid}")]
    public Task<IActionResult> UpdateBanner(Guid id, CmsBannerRequest request, CancellationToken ct) => SaveResult(cms.SaveBannerAsync(id, request, ct), false);
    [HttpDelete("banners/{id:guid}")]
    public async Task<IActionResult> DeleteBanner(Guid id, CancellationToken ct) => await cms.DeleteBannerAsync(id, ct) ? NoContent() : NotFound();

    [HttpGet("pages")]
    public Task<IReadOnlyList<CmsPageResponse>> Pages(CancellationToken ct) => cms.ListPagesAsync(ct);
    [HttpPost("pages")]
    public Task<IActionResult> CreatePage(CmsPageRequest request, CancellationToken ct) => SaveResult(cms.SavePageAsync(null, request, ct), true);
    [HttpPut("pages/{id:guid}")]
    public Task<IActionResult> UpdatePage(Guid id, CmsPageRequest request, CancellationToken ct) => SaveResult(cms.SavePageAsync(id, request, ct), false);
    [HttpDelete("pages/{id:guid}")]
    public async Task<IActionResult> DeletePage(Guid id, CancellationToken ct) => await cms.DeletePageAsync(id, ct) ? NoContent() : NotFound();

    [HttpGet("faqs")]
    public Task<IReadOnlyList<CmsFaqResponse>> Faqs(CancellationToken ct) => cms.ListFaqsAsync(ct);
    [HttpPost("faqs")]
    public Task<IActionResult> CreateFaq(CmsFaqRequest request, CancellationToken ct) => SaveResult(cms.SaveFaqAsync(null, request, ct), true);
    [HttpPut("faqs/{id:guid}")]
    public Task<IActionResult> UpdateFaq(Guid id, CmsFaqRequest request, CancellationToken ct) => SaveResult(cms.SaveFaqAsync(id, request, ct), false);
    [HttpDelete("faqs/{id:guid}")]
    public async Task<IActionResult> DeleteFaq(Guid id, CancellationToken ct) => await cms.DeleteFaqAsync(id, ct) ? NoContent() : NotFound();

    [HttpGet("blog")]
    public Task<IReadOnlyList<CmsBlogPostResponse>> Blog(CancellationToken ct) => cms.ListPostsAsync(ct);
    [HttpPost("blog")]
    public Task<IActionResult> CreatePost(CmsBlogPostRequest request, CancellationToken ct) => SaveResult(cms.SavePostAsync(null, request, ct), true);
    [HttpPut("blog/{id:guid}")]
    public Task<IActionResult> UpdatePost(Guid id, CmsBlogPostRequest request, CancellationToken ct) => SaveResult(cms.SavePostAsync(id, request, ct), false);
    [HttpDelete("blog/{id:guid}")]
    public async Task<IActionResult> DeletePost(Guid id, CancellationToken ct) => await cms.DeletePostAsync(id, ct) ? NoContent() : NotFound();

    [HttpGet("menus")]
    public Task<IReadOnlyList<CmsMenuResponse>> Menus(CancellationToken ct) => cms.ListMenusAsync(ct);
    [HttpPost("menus")]
    public Task<IActionResult> CreateMenu(CmsMenuRequest request, CancellationToken ct) => SaveResult(cms.SaveMenuAsync(null, request, ct), true);
    [HttpPut("menus/{id:guid}")]
    public Task<IActionResult> UpdateMenu(Guid id, CmsMenuRequest request, CancellationToken ct) => SaveResult(cms.SaveMenuAsync(id, request, ct), false);
    [HttpDelete("menus/{id:guid}")]
    public async Task<IActionResult> DeleteMenu(Guid id, CancellationToken ct) => await cms.DeleteMenuAsync(id, ct) ? NoContent() : NotFound();

    [HttpGet("featured")]
    public Task<IReadOnlyList<CmsFeaturedItemResponse>> Featured(CancellationToken ct) => cms.ListFeaturedAsync(ct);
    [HttpPut("featured")]
    public async Task<IActionResult> SaveFeatured(IReadOnlyList<CmsFeaturedItemRequest> request, CancellationToken ct)
    { try { await cms.SaveFeaturedAsync(request, ct); return NoContent(); } catch (ArgumentException ex) { return BadRequest(new { code = "INVALID_FEATURED_CONTENT", message = ex.Message }); } }

    [HttpGet("site-settings")]
    public Task<CmsSiteSettingsResponse> SiteSettings(CancellationToken ct) => cms.GetSiteSettingsAsync(ct);
    [HttpPut("site-settings")]
    public async Task<IActionResult> SaveSiteSettings(CmsSiteSettingsRequest request, CancellationToken ct)
    { try { return Ok(await cms.SaveSiteSettingsAsync(request, ct)); } catch (ArgumentException ex) { return BadRequest(new { code = "INVALID_SITE_SETTINGS", message = ex.Message }); } }

    [HttpPost("images")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<IActionResult> UploadImage(IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length is <= 0 or > 10 * 1024 * 1024) return BadRequest(new { code = "INVALID_IMAGE", message = "Choose an image smaller than 10 MB." });
        try { await using var stream = file.OpenReadStream(); return Ok(await cms.UploadImageAsync(stream, file.FileName, ct)); }
        catch (InvalidDataException ex) { return BadRequest(new { code = "INVALID_IMAGE", message = ex.Message }); }
    }

    private async Task<IActionResult> SaveResult<T>(Task<T?> saveTask, bool created) where T : class
    {
        try
        {
            var value = await saveTask;
            return value is null ? NotFound() : created ? StatusCode(StatusCodes.Status201Created, value) : Ok(value);
        }
        catch (ArgumentException ex) { return BadRequest(new { code = "INVALID_CMS_CONTENT", message = ex.Message }); }
    }
}
