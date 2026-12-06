using CakeShop.Api.Authorization;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Storefront;
using CakeShop.Infrastructure.Storefront;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Rider;

[ApiController]
[Route("api/v1/rider/deliveries")]
[HasPermission("delivery.update-own")]
public sealed class RiderDeliveriesController(LogisticsService logistics, ICurrentUser currentUser,
    IValidator<DeliveryProofRequest> proofValidator, IValidator<DeliveryFailureRequest> failureValidator,
    IFileStorage files, ITenantProvider tenantProvider) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Mine([FromQuery] DateOnly? date, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50, CancellationToken ct = default)
    {
        if (!Guid.TryParse(currentUser.UserId, out var riderId)) return Unauthorized();
        var result = await logistics.GetRiderDeliveriesAsync(riderId, date, page, pageSize, ct);
        return result is null ? Forbid() : Ok(result);
    }

    [HttpPost("{deliveryId:guid}/out")]
    public async Task<IActionResult> Out(Guid deliveryId, CancellationToken ct)
    {
        if (!Guid.TryParse(currentUser.UserId, out var riderId)) return Unauthorized();
        var result = await logistics.StartDeliveryAsync(deliveryId, riderId, ct);
        return result.IsSuccess ? Ok(result.Value) : ToError(result.ErrorCode, result.ErrorMessage);
    }

    [HttpPost("{deliveryId:guid}/delivered")]
    public async Task<IActionResult> Delivered(Guid deliveryId, [FromBody] DeliveryProofRequest request, CancellationToken ct)
    {
        var validation = await proofValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        if (!Guid.TryParse(currentUser.UserId, out var riderId)) return Unauthorized();
        var result = await logistics.MarkDeliveredAsync(deliveryId, request, riderId, ct);
        return result.IsSuccess ? Ok(result.Value) : ToError(result.ErrorCode, result.ErrorMessage);
    }

    [HttpPost("{deliveryId:guid}/proof-photo")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<IActionResult> UploadProofPhoto(Guid deliveryId, IFormFile file, CancellationToken ct)
    {
        if (!Guid.TryParse(currentUser.UserId, out var riderId)) return Unauthorized();
        if (file is null || file.Length == 0) return BadRequest(new { code = "PHOTO_REQUIRED" });
        if (!await logistics.CanUploadProofPhotoAsync(deliveryId, riderId, ct)) return NotFound();
        try
        {
            await using var stream = file.OpenReadStream();
            var stored = await files.StoreImageAsync(tenantProvider.TenantId ?? Guid.Empty, "delivery-proofs", deliveryId,
                stream, file.FileName, ct);
            return Ok(new DeliveryProofPhotoResponse(stored.LargeUrl));
        }
        catch (InvalidDataException ex) { return BadRequest(new { code = "INVALID_PHOTO", message = ex.Message }); }
        catch (ArgumentException ex) { return BadRequest(new { code = "INVALID_PHOTO", message = ex.Message }); }
    }

    [HttpPost("{deliveryId:guid}/failed")]
    public async Task<IActionResult> Failed(Guid deliveryId, [FromBody] DeliveryFailureRequest request, CancellationToken ct)
    {
        var validation = await failureValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
        if (!Guid.TryParse(currentUser.UserId, out var riderId)) return Unauthorized();
        var result = await logistics.FailDeliveryAsync(deliveryId, request, riderId, ct);
        return result.IsSuccess ? Ok(result.Value) : ToError(result.ErrorCode, result.ErrorMessage);
    }

    private IActionResult ToError(string? code, string? message) => code switch
    {
        "DELIVERY_NOT_FOUND" or "ORDER_NOT_FOUND" => NotFound(new { code, message }),
        "FORBIDDEN" => Forbid(),
        _ => Conflict(new { code, message })
    };
}
