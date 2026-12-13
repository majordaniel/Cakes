using CakeShop.Api.Authorization;
using CakeShop.Application.Tenants;
using CakeShop.Infrastructure.Identity;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers;

[ApiController]
[Route("api/v1/platform")]
public sealed class PlatformDomainsController(PlatformConsoleService platformConsoleService) : ControllerBase
{
    [HttpGet("domains/{domainId:guid}")]
    [HasPermission("platform.domains.view")]
    public async Task<ActionResult<PlatformDomainResponse>> GetById(Guid domainId, CancellationToken cancellationToken)
    {
        var domain = await platformConsoleService.GetDomainAsync(domainId, cancellationToken);
        return domain is null ? NotFound() : Ok(domain);
    }

    [HttpGet("domains")]
    [HasPermission("platform.domains.view")]
    public async Task<ActionResult<IReadOnlyList<PlatformDomainResponse>>> List(CancellationToken cancellationToken) =>
        Ok(await platformConsoleService.GetDomainsAsync(cancellationToken));

    [HttpPost("tenants/{tenantId:guid}/domains")]
    [HasPermission("platform.domains.manage")]
    public async Task<IActionResult> Add(Guid tenantId, AttachPlatformDomainRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var domain = await platformConsoleService.AddDomainAsync(tenantId, request, cancellationToken);
            return domain is null ? NotFound() : Created($"/api/v1/platform/domains/{domain.Id}", domain);
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { code = "DOMAIN_ALREADY_ASSIGNED_OR_INVALID", message = exception.Message });
        }
    }

    [HttpPost("domains/{domainId:guid}/verify")]
    [HasPermission("platform.domains.manage")]
    public async Task<ActionResult<PlatformDomainResponse>> Verify(Guid domainId, VerifyPlatformDomainRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var domain = await platformConsoleService.VerifyDomainAsync(domainId, request, cancellationToken);
            return domain is null ? NotFound() : Ok(domain);
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(new { code = "DOMAIN_VERIFICATION_FAILED", message = exception.Message });
        }
    }
}
