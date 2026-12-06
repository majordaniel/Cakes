using CakeShop.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers;

[ApiController]
[Route("api/v1/store/config")]
public sealed class StoreConfigController(StoreConfigService storeConfigService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var config = await storeConfigService.GetAsync(cancellationToken);
        return config is null ? NotFound(new { code = "TENANT_NOT_FOUND" }) : Ok(config);
    }
}
