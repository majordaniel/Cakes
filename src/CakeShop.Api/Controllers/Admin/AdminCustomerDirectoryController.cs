using CakeShop.Api.Authorization;
using CakeShop.Application.Storefront;
using CakeShop.Infrastructure;
using CakeShop.Infrastructure.Storefront;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin/customers")]
[HasPermission("customers.view")]
public sealed class AdminCustomerDirectoryController(OrderManagementService orders, PaymentsService payments) : ControllerBase
{
    [HttpGet("lookup")]
    public async Task<IActionResult> Lookup([FromQuery] string search, CancellationToken ct) =>
        Ok(await orders.LookupCustomersAsync(search, ct));

    [HttpGet("{customerId:guid}/orders")]
    public async Task<IActionResult> Orders(Guid customerId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await orders.ListCustomerOrdersAsync(customerId, page, pageSize, ct);
        return Ok(result);
    }

    [HttpGet("{customerId:guid}/transactions")]
    public async Task<IActionResult> Transactions(Guid customerId, [FromQuery] string? type, [FromQuery] string? status,
        [FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] Guid? orderId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        var result = await payments.ListCustomerTransactionsForStaffAsync(customerId,
            new(type, status, from, to, orderId, page, pageSize), ct);
        return result.IsSuccess ? Ok(result.Value) : NotFound(new { code = result.ErrorCode, message = result.ErrorMessage });
    }
}
