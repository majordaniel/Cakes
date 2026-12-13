using CakeShop.Api.Authorization;
using CakeShop.Application.Tenants;
using CakeShop.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers;

[ApiController]
[Route("api/v1/platform/security")]
public sealed class PlatformSecurityController(PlatformSecurityService security) : ControllerBase
{
    [HttpGet("users")]
    [HasPermission("platform.users.view")]
    public async Task<ActionResult<IReadOnlyList<PlatformUserResponse>>> Users(CancellationToken ct) => Ok(await security.ListUsersAsync(ct));

    [HttpGet("tenants/{tenantId:guid}/admins")]
    [HasPermission("platform.impersonation.start")]
    public async Task<ActionResult<IReadOnlyList<TenantAdminResponse>>> TenantAdmins(Guid tenantId, CancellationToken ct) => Ok(await security.ListTenantAdminsAsync(tenantId, ct));

    [HttpPost("users/invite")]
    [HasPermission("platform.users.manage")]
    public async Task<ActionResult<PlatformUserResponse>> Invite([FromBody] InvitePlatformUserRequest request, CancellationToken ct)
    {
        try
        {
            var result = await security.InviteAsync(request, ct);
            return Ok(new { user = result.User, inviteToken = result.InviteToken });
        }
        catch (InvalidOperationException exception) { return Conflict(new { code = "PLATFORM_USER_CONFLICT", message = exception.Message }); }
    }

    [AllowAnonymous]
    [HttpPost("users/invite/accept")]
    public async Task<ActionResult<PlatformUserResponse>> AcceptInvite([FromBody] AcceptPlatformInviteRequest request, CancellationToken ct)
    {
        var result = await security.AcceptInviteAsync(request, ct);
        return result is null ? BadRequest(new { code = "INVITE_INVALID_OR_EXPIRED" }) : Ok(result);
    }

    [HttpPatch("users/{userId:guid}")]
    [HasPermission("platform.users.manage")]
    public async Task<ActionResult<PlatformUserResponse>> UpdateUser(Guid userId, [FromBody] UpdatePlatformUserRequest request, CancellationToken ct)
    {
        try
        {
            var result = await security.UpdateUserAsync(userId, request, ct);
            return result is null ? NotFound() : Ok(result);
        }
        catch (InvalidOperationException exception) { return BadRequest(new { code = "PLATFORM_USER_UPDATE_REJECTED", message = exception.Message }); }
    }

    [HttpPost("impersonation")]
    [HasPermission("platform.impersonation.start")]
    public async Task<ActionResult<ImpersonationResponse>> StartImpersonation([FromBody] StartImpersonationCommand command, CancellationToken ct)
    {
        try
        {
            var result = await security.StartImpersonationAsync(command.TenantId, command.TargetUserId, command.Request, ct);
            return result is null ? NotFound(new { code = "TARGET_NOT_FOUND" }) : Ok(result);
        }
        catch (ArgumentException exception) { return BadRequest(new { code = "VALIDATION_ERROR", message = exception.Message }); }
    }

    [HttpPost("impersonation/{sessionId:guid}/end")]
    [Authorize]
    public async Task<IActionResult> EndImpersonation(Guid sessionId, CancellationToken ct) =>
        await security.EndImpersonationAsync(sessionId, ct) ? NoContent() : NotFound(new { code = "SESSION_NOT_FOUND" });

    [HttpGet("audit-logs")]
    [HasPermission("platform.audit.view")]
    public async Task<ActionResult<AuditLogPage>> AuditLogs([FromQuery] AuditLogQuery query, CancellationToken ct) => Ok(await security.GetAuditLogsAsync(query, ct));

    [HttpGet("audit-logs/export")]
    [HasPermission("platform.audit.view")]
    public async Task<FileContentResult> ExportAuditLogs([FromQuery] AuditLogQuery query, CancellationToken ct) =>
        File(System.Text.Encoding.UTF8.GetBytes(await security.ExportAuditCsvAsync(query, ct)), "text/csv", "audit-log.csv");
}

public sealed record StartImpersonationCommand(Guid TenantId, Guid TargetUserId, StartImpersonationRequest Request);
