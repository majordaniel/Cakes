using CakeShop.Api.Authorization;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Storefront;
using CakeShop.Infrastructure.Storefront;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin/settings/cancellation-policy")]
public sealed class AdminCancellationSettingsController(CustomerOrderActionService settings, ICurrentUser currentUser,
    IValidator<TenantCancellationSettingsRequest> validator) : ControllerBase
{
    [HttpGet]
    [HasPermission("tenant.settings.view")]
    public Task<TenantCancellationSettingsResponse> Get(CancellationToken ct) => settings.GetSettingsAsync(ct);

    [HttpPut]
    [HasPermission("tenant.settings.manage")]
    public async Task<IActionResult> Update([FromBody] TenantCancellationSettingsRequest request, CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        if (!Guid.TryParse(currentUser.UserId, out var staffUserId)) return Unauthorized();
        return Ok(await settings.UpdateSettingsAsync(request, staffUserId, ct));
    }
}
