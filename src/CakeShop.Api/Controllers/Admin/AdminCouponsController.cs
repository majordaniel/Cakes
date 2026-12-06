using CakeShop.Api.Authorization;
using CakeShop.Application.Promotions;
using CakeShop.Infrastructure.Promotions;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin/coupons")]
[HasPermission("promotions.manage")]
public sealed class AdminCouponsController(PromotionService service) : ControllerBase
{
    [HttpGet]
    public Task<CouponPage> List([FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null, CancellationToken ct = default) => service.ListAsync(page, pageSize, search, ct);

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var result = await service.GetAsync(id, ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CouponRequest request, CancellationToken ct)
    {
        try { var result = await service.CreateAsync(request, ct); return CreatedAtAction(nameof(Get), new { id = result.Id }, result); }
        catch (ArgumentException exception) { return BadRequest(new { code = "INVALID_COUPON", message = exception.Message }); }
        catch (Microsoft.EntityFrameworkCore.DbUpdateException) { return Conflict(new { code = "COUPON_CODE_EXISTS", message = "A coupon with this code already exists." }); }
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] CouponRequest request, CancellationToken ct)
    {
        try { var result = await service.UpdateAsync(id, request, ct); return result is null ? NotFound() : Ok(result); }
        catch (ArgumentException exception) { return BadRequest(new { code = "INVALID_COUPON", message = exception.Message }); }
        catch (Microsoft.EntityFrameworkCore.DbUpdateException) { return Conflict(new { code = "COUPON_CODE_EXISTS", message = "A coupon with this code already exists." }); }
    }

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] bool active, CancellationToken ct) =>
        await service.SetActiveAsync(id, active, ct) ? NoContent() : NotFound();
}
