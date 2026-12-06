using System.Security.Claims;
using CakeShop.Application.Storefront;
using CakeShop.Infrastructure.Storefront;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using FluentValidation;

namespace CakeShop.Api.Controllers.Store;

[ApiController]
[Authorize(Policy = "customer")]
[Route("api/v1/store/me")]
public sealed class StoreCustomerOrdersController(CustomerOrderService orders, CustomerOrderActionService actions,
    IValidator<CustomerOrderActionRequest> actionValidator, IValidator<CustomerOrderChangeRequest> changeValidator,
    CustomerPortalService portal, IValidator<CustomerIssueReportRequest> issueValidator) : ControllerBase
{
    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard(CancellationToken ct)
    {
        if (!TryCustomerId(out var customerId)) return Unauthorized(new { code = "LOGIN_REQUIRED", message = "A valid customer session is required." });
        return ToAction(await orders.DashboardAsync(customerId, ct));
    }

    [HttpGet("orders")]
    public async Task<IActionResult> List([FromQuery] string? status, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] string? q, [FromQuery] string? fulfilmentType, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        if (!TryCustomerId(out var customerId)) return Unauthorized(new { code = "LOGIN_REQUIRED", message = "A valid customer session is required." });
        return ToAction(await orders.ListAsync(customerId, status, from, to, q, fulfilmentType, page, pageSize, ct));
    }

    [HttpGet("orders/{id:guid}")]
    public async Task<IActionResult> Detail(Guid id, CancellationToken ct)
    {
        if (!TryCustomerId(out var customerId)) return Unauthorized(new { code = "LOGIN_REQUIRED", message = "A valid customer session is required." });
        return ToAction(await orders.DetailAsync(customerId, id, ct));
    }

    [HttpGet("orders/{id:guid}/cancellation-quote")]
    public async Task<IActionResult> CancellationQuote(Guid id, CancellationToken ct)
    {
        if (!TryCustomerId(out var customerId)) return Unauthorized(new { code = "LOGIN_REQUIRED", message = "A valid customer session is required." });
        return ToAction(await actions.CancellationQuoteAsync(customerId, id, ct));
    }

    [HttpPost("orders/{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] CustomerOrderActionRequest request,
        [FromHeader(Name = "Idempotency-Key")] string idempotencyKey, CancellationToken ct)
    {
        if (!TryCustomerId(out var customerId)) return Unauthorized(new { code = "LOGIN_REQUIRED", message = "A valid customer session is required." });
        var validation = await actionValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        return ToAction(await actions.CancelAsync(customerId, id, request.Reason, idempotencyKey, ct));
    }

    [HttpPost("orders/{id:guid}/cancellation-request")]
    public async Task<IActionResult> RequestCancellation(Guid id, [FromBody] CustomerOrderActionRequest request,
        [FromHeader(Name = "Idempotency-Key")] string idempotencyKey, CancellationToken ct)
    {
        if (!TryCustomerId(out var customerId)) return Unauthorized(new { code = "LOGIN_REQUIRED", message = "A valid customer session is required." });
        var validation = await actionValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        return ToAction(await actions.RequestCancellationAsync(customerId, id, request.Reason, idempotencyKey, ct));
    }

    [HttpPost("orders/{id:guid}/change-request")]
    public async Task<IActionResult> RequestChange(Guid id, [FromBody] CustomerOrderChangeRequest request,
        [FromHeader(Name = "Idempotency-Key")] string idempotencyKey, CancellationToken ct)
    {
        if (!TryCustomerId(out var customerId)) return Unauthorized(new { code = "LOGIN_REQUIRED", message = "A valid customer session is required." });
        var validation = await changeValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        return ToAction(await actions.RequestChangeAsync(customerId, id, request.Details, idempotencyKey, ct));
    }

    [HttpPost("orders/{id:guid}/report-issue")]
    public async Task<IActionResult> ReportIssue(Guid id, CustomerIssueReportRequest request, CancellationToken ct)
    {
        if (!TryCustomerId(out var customerId)) return Unauthorized(new { code = "LOGIN_REQUIRED", message = "A valid customer session is required." });
        var validation = await issueValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        var result = await portal.CreateIssueReportAsync(customerId, id, request, ct);
        return result.IsSuccess ? Ok(result.Value) : result.ErrorCode switch
        {
            "ORDER_NOT_FOUND" or "CUSTOMER_NOT_FOUND" => NotFound(new { code = result.ErrorCode, message = result.ErrorMessage }),
            "ISSUE_ALREADY_OPEN" => Conflict(new { code = result.ErrorCode, message = result.ErrorMessage }),
            _ => BadRequest(new { code = result.ErrorCode, message = result.ErrorMessage })
        };
    }

    [HttpPost("orders/{id:guid}/issue-photos")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(80 * 1024 * 1024)]
    public async Task<IActionResult> UploadIssuePhotos(Guid id, List<IFormFile> files, CancellationToken ct)
    {
        if (!TryCustomerId(out var customerId)) return Unauthorized(new { code = "LOGIN_REQUIRED" });
        if (files.Count is < 1 or > 8 || files.Any(file => file.Length is 0 or > 10 * 1024 * 1024))
            return BadRequest(new { code = "INVALID_PHOTO_COUNT_OR_SIZE", message = "Upload one to eight image files, each up to 10 MB." });
        var streams = files.Select(file => (Content: file.OpenReadStream(), file.FileName)).ToArray();
        try
        {
            var result = await portal.UploadIssuePhotosAsync(customerId, id, streams, ct);
            return result.IsSuccess ? Ok(result.Value) : result.ErrorCode is "ORDER_NOT_FOUND" or "CUSTOMER_NOT_FOUND"
                ? NotFound(new { code = result.ErrorCode, message = result.ErrorMessage })
                : BadRequest(new { code = result.ErrorCode, message = result.ErrorMessage });
        }
        catch (InvalidDataException ex) { return BadRequest(new { code = "INVALID_ISSUE_PHOTO", message = ex.Message }); }
        finally { foreach (var stream in streams) await stream.Content.DisposeAsync(); }
    }

    private bool TryCustomerId(out Guid customerId) => Guid.TryParse(User.FindFirstValue("customer_id"), out customerId) &&
        Guid.TryParse(User.FindFirstValue("tenant_id"), out _);

    private IActionResult ToAction<T>(CustomerOrderOperationResult<T> result) where T : class => result.IsSuccess
        ? Ok(result.Value)
        : result.ErrorCode == "ORDER_NOT_FOUND" ? NotFound(new { code = result.ErrorCode, message = result.ErrorMessage })
        : result.ErrorCode is "CANCELLATION_NOT_AVAILABLE" or "CHANGE_NOT_AVAILABLE" or "REQUEST_PENDING" or "IDEMPOTENCY_CONFLICT"
            ? Conflict(new { code = result.ErrorCode, message = result.ErrorMessage })
            : BadRequest(new { code = result.ErrorCode, message = result.ErrorMessage });
}
