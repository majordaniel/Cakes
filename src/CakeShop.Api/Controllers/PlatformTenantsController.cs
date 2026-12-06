using CakeShop.Api.Authorization;
using CakeShop.Application.Tenants;
using CakeShop.Infrastructure.Identity;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers;

[ApiController]
[Route("api/v1/platform/tenants")]
public sealed class PlatformTenantsController(TenantCreationService tenantCreationService, PlatformConsoleService platformConsoleService) : ControllerBase
{
    [HttpGet]
    [HasPermission("platform.tenants.view")]
    public async Task<ActionResult<IReadOnlyList<PlatformTenantResponse>>> List(CancellationToken cancellationToken) =>
        Ok(await platformConsoleService.GetTenantsAsync(cancellationToken));

    [HttpGet("{tenantId:guid}")]
    [HasPermission("platform.tenants.view")]
    public async Task<ActionResult<PlatformTenantResponse>> GetById(Guid tenantId, CancellationToken cancellationToken)
    {
        var tenant = await platformConsoleService.GetTenantAsync(tenantId, cancellationToken);
        return tenant is null ? NotFound() : Ok(tenant);
    }

    [HttpPost]
    [HasPermission("platform.tenants.create")]
    public async Task<IActionResult> Create([FromBody] CreateTenantWithOwnerRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.TenantName) || string.IsNullOrWhiteSpace(request.Slug) ||
            string.IsNullOrWhiteSpace(request.PrimaryHost) || string.IsNullOrWhiteSpace(request.OwnerFullName) ||
            string.IsNullOrWhiteSpace(request.OwnerEmail) || string.IsNullOrWhiteSpace(request.OwnerPassword) ||
            request.OwnerPassword.Length < 12)
            return BadRequest(new { code = "VALIDATION_ERROR" });

        var result = await tenantCreationService.CreateAsync(request, cancellationToken);
        return result is null
            ? Conflict(new { code = "TENANT_OR_DOMAIN_EXISTS" })
            : CreatedAtAction(nameof(GetById), new { tenantId = result.TenantId }, result);
    }

    [HttpPut("{tenantId:guid}")]
    [HasPermission("platform.tenants.update")]
    public async Task<ActionResult<PlatformTenantResponse>> Update(Guid tenantId, UpdatePlatformTenantRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var updated = await platformConsoleService.UpdateTenantAsync(tenantId, request, cancellationToken);
            return updated is null ? NotFound() : Ok(updated);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { code = "VALIDATION_ERROR", message = exception.Message });
        }
    }

    [HttpPatch("{tenantId:guid}/status")]
    [HasPermission("platform.tenants.status")]
    public async Task<IActionResult> SetStatus(Guid tenantId, SetPlatformTenantStatusRequest request, CancellationToken cancellationToken)
    {
        var updated = await platformConsoleService.SetTenantStatusAsync(tenantId, request.Suspended, cancellationToken);
        return updated ? NoContent() : NotFound();
    }

    [HttpDelete("{tenantId:guid}")]
    [HasPermission("platform.tenants.status")]
    public async Task<IActionResult> Delete(Guid tenantId, CancellationToken cancellationToken)
    {
        var deleted = await platformConsoleService.DeleteTenantAsync(tenantId, cancellationToken);
        return deleted ? NoContent() : NotFound();
    }
}
