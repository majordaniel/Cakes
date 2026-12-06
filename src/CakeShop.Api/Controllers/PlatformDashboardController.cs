using CakeShop.Api.Authorization;
using CakeShop.Application.Tenants;
using CakeShop.Infrastructure.Identity;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers;

[ApiController]
[Route("api/v1/platform/dashboard")]
[HasPermission("platform.dashboard.view")]
public sealed class PlatformDashboardController(PlatformConsoleService platformConsoleService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PlatformDashboardResponse>> Get(CancellationToken cancellationToken) =>
        Ok(await platformConsoleService.GetDashboardAsync(cancellationToken));
}
