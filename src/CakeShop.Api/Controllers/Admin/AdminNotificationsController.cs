using CakeShop.Api.Authorization;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Notifications;
using CakeShop.Infrastructure.Notifications;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin/notifications")]
public sealed class AdminNotificationsController(NotificationAdminService notifications, ICurrentUser currentUser) : ControllerBase
{
    [HttpGet("templates")]
    [HasPermission("notifications.view")]
    public Task<IReadOnlyList<NotificationTemplateDto>> Templates(CancellationToken ct) => notifications.ListTemplatesAsync(ct);

    [HttpPost("templates")]
    [HasPermission("notifications.manage")]
    public async Task<IActionResult> CreateTemplate(NotificationTemplateRequest request, CancellationToken ct) => await Save(null, request, ct);

    [HttpPut("templates/{id:guid}")]
    [HasPermission("notifications.manage")]
    public async Task<IActionResult> UpdateTemplate(Guid id, NotificationTemplateRequest request, CancellationToken ct) => await Save(id, request, ct);

    [HttpPost("preview")]
    [HasPermission("notifications.manage")]
    public IActionResult Preview(NotificationPreviewRequest request)
    { try { var rendered = NotificationAdminService.Preview(request); return Ok(new { rendered.Subject, rendered.Body }); }
      catch (InvalidOperationException ex) { return BadRequest(new { code = "INVALID_TEMPLATE", message = ex.Message }); } }

    [HttpPost("test-send")]
    [HasPermission("notifications.manage")]
    public async Task<IActionResult> TestSend(NotificationTestSendRequest request, CancellationToken ct)
    { try { return Accepted(new { id = await notifications.TestSendAsync(request, ct) }); }
      catch (KeyNotFoundException ex) { return NotFound(new { code = "TEMPLATE_NOT_FOUND", message = ex.Message }); }
      catch (InvalidOperationException ex) { return BadRequest(new { code = "INVALID_TEMPLATE", message = ex.Message }); } }

    [HttpGet("logs")]
    [HasPermission("notifications.view")]
    public async Task<IActionResult> Logs([FromQuery] string? status, [FromQuery] string? channel, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 30, CancellationToken ct = default)
    { var result = await notifications.ListLogsAsync(status, channel, page, pageSize, ct); return Ok(new { result.Items, result.Total, Page = page, PageSize = pageSize }); }

    [HttpPost("logs/{id:guid}/retry")]
    [HasPermission("notifications.manage")]
    public async Task<IActionResult> Retry(Guid id, CancellationToken ct) => await notifications.RetryAsync(id, ct) ? Accepted() : NotFound();

    [HttpGet("channels")]
    [HasPermission("notifications.view")]
    public Task<NotificationChannelFlags> Channels(CancellationToken ct) => notifications.GetFlagsAsync(ct);

    [HttpPut("channels")]
    [HasPermission("notifications.manage")]
    public async Task<IActionResult> SetChannels(NotificationChannelFlagsRequest request, CancellationToken ct)
    { await notifications.SetFlagsAsync(request, ct); return NoContent(); }

    [HttpGet("staff-preferences")]
    [HasPermission("notifications.preferences")]
    public async Task<IActionResult> StaffPreferences(CancellationToken ct)
    { if (!Guid.TryParse(currentUser.UserId, out var userId)) return Unauthorized();
      try { return Ok(await notifications.GetStaffPreferencesAsync(userId, ct)); }
      catch (KeyNotFoundException) { return NotFound(); } }

    [HttpPut("staff-preferences")]
    [HasPermission("notifications.preferences")]
    public async Task<IActionResult> SaveStaffPreferences(StaffNotificationPreferencesRequest request, CancellationToken ct)
    { if (!Guid.TryParse(currentUser.UserId, out var userId)) return Unauthorized();
      try { return Ok(await notifications.SetStaffPreferencesAsync(userId, request, ct)); }
      catch (KeyNotFoundException) { return NotFound(); } }

    private async Task<IActionResult> Save(Guid? id, NotificationTemplateRequest request, CancellationToken ct)
    { try { var result = await notifications.SaveTemplateAsync(id, request, ct); return id is null ? CreatedAtAction(nameof(Templates), result) : Ok(result); }
      catch (KeyNotFoundException) { return NotFound(); }
      catch (ArgumentException ex) { return BadRequest(new { code = "INVALID_TEMPLATE", message = ex.Message }); } }
}
