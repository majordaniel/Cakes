using System.Security.Claims;
using CakeShop.Application.Storefront;
using CakeShop.Infrastructure.Storefront;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Store;

[ApiController]
[Authorize(Policy = "customer")]
[Route("api/v1/store/me")]
public sealed class StoreCustomerPortalController(CustomerPortalService portal,
    IValidator<CustomerProfileUpdateRequest> profileValidator, IValidator<CustomerAddressRequest> addressValidator,
    IValidator<CustomerSpecialDateRequest> specialDateValidator, IValidator<CustomerReviewRequest> reviewValidator,
    IValidator<CustomerSupportTicketRequest> ticketValidator, IValidator<CustomerSupportMessageRequest> messageValidator) : ControllerBase
{
    [HttpGet("profile")]
    public async Task<IActionResult> Profile(CancellationToken ct) =>
        TryCustomerId(out var id) ? Action(await portal.GetProfileAsync(id, ct)) : Unauthorized();

    [HttpPut("profile")]
    public async Task<IActionResult> UpdateProfile(CustomerProfileUpdateRequest request, CancellationToken ct)
    {
        if (!TryCustomerId(out var id)) return Unauthorized();
        var validation = await profileValidator.ValidateAsync(request, ct);
        return validation.IsValid ? Action(await portal.UpdateProfileAsync(id, request, ct)) : BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
    }

    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(CustomerPasswordChangeRequest request, CancellationToken ct) =>
        TryCustomerId(out var id) ? Action(await portal.ChangePasswordAsync(id, request, ct)) : Unauthorized();

    [HttpPost("verify-email")]
    public async Task<IActionResult> VerifyEmail(CustomerContactVerificationRequest request, CancellationToken ct) =>
        TryCustomerId(out var id) ? Action(await portal.VerifyContactAsync(id, "email", request, ct)) : Unauthorized();

    [HttpPost("verify-phone")]
    public async Task<IActionResult> VerifyPhone(CustomerContactVerificationRequest request, CancellationToken ct) =>
        TryCustomerId(out var id) ? Action(await portal.VerifyContactAsync(id, "phone", request, ct)) : Unauthorized();

    [HttpPost("security/two-factor/code")]
    public async Task<IActionResult> TwoFactorCode(CancellationToken ct) =>
        TryCustomerId(out var id) ? Action(await portal.RequestTwoFactorCodeAsync(id, ct)) : Unauthorized();

    [HttpPut("security/two-factor")]
    public async Task<IActionResult> TwoFactor(CustomerTwoFactorRequest request, CancellationToken ct) =>
        TryCustomerId(out var id) ? Action(await portal.SetTwoFactorAsync(id, request, ct)) : Unauthorized();

    [HttpGet("preferences")]
    public async Task<IActionResult> Preferences(CancellationToken ct) =>
        TryCustomerId(out var id) ? Ok(await portal.GetPreferencesAsync(id, ct)) : Unauthorized();

    [HttpPut("preferences")]
    public async Task<IActionResult> UpdatePreferences(CustomerNotificationPreferencesRequest request, CancellationToken ct) =>
        TryCustomerId(out var id) ? Action(await portal.UpdatePreferencesAsync(id, request, ct)) : Unauthorized();

    [HttpGet("addresses")]
    public async Task<IActionResult> Addresses(CancellationToken ct) =>
        TryCustomerId(out var id) ? Ok(await portal.GetAddressesAsync(id, ct)) : Unauthorized();

    [HttpPost("addresses")]
    public async Task<IActionResult> CreateAddress(CustomerAddressRequest request, CancellationToken ct)
    {
        if (!TryCustomerId(out var id)) return Unauthorized();
        var validation = await addressValidator.ValidateAsync(request, ct);
        return validation.IsValid ? Action(await portal.CreateAddressAsync(id, request, ct)) : BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
    }

    [HttpPut("addresses/{addressId:guid}")]
    public async Task<IActionResult> UpdateAddress(Guid addressId, CustomerAddressRequest request, CancellationToken ct)
    {
        if (!TryCustomerId(out var id)) return Unauthorized();
        var validation = await addressValidator.ValidateAsync(request, ct);
        return validation.IsValid ? Action(await portal.UpdateAddressAsync(id, addressId, request, ct)) : BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
    }

    [HttpDelete("addresses/{addressId:guid}")]
    public async Task<IActionResult> DeleteAddress(Guid addressId, CancellationToken ct) =>
        TryCustomerId(out var id) ? await portal.DeleteAddressAsync(id, addressId, ct) ? NoContent() : NotFound() : Unauthorized();

    [HttpGet("special-dates")]
    public async Task<IActionResult> SpecialDates(CancellationToken ct) =>
        TryCustomerId(out var id) ? Ok(await portal.GetSpecialDatesAsync(id, ct)) : Unauthorized();

    [HttpPost("special-dates")]
    public async Task<IActionResult> CreateSpecialDate(CustomerSpecialDateRequest request, CancellationToken ct)
    {
        if (!TryCustomerId(out var id)) return Unauthorized();
        var validation = await specialDateValidator.ValidateAsync(request, ct);
        return validation.IsValid ? Action(await portal.CreateSpecialDateAsync(id, request, ct)) : BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
    }

    [HttpPut("special-dates/{specialDateId:guid}")]
    public async Task<IActionResult> UpdateSpecialDate(Guid specialDateId, CustomerSpecialDateRequest request, CancellationToken ct)
    {
        if (!TryCustomerId(out var id)) return Unauthorized();
        var validation = await specialDateValidator.ValidateAsync(request, ct);
        return validation.IsValid ? Action(await portal.UpdateSpecialDateAsync(id, specialDateId, request, ct)) : BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
    }

    [HttpDelete("special-dates/{specialDateId:guid}")]
    public async Task<IActionResult> DeleteSpecialDate(Guid specialDateId, CancellationToken ct) =>
        TryCustomerId(out var id) ? await portal.DeleteSpecialDateAsync(id, specialDateId, ct) ? NoContent() : NotFound() : Unauthorized();

    [HttpGet("reviews")]
    public async Task<IActionResult> Reviews(CancellationToken ct) =>
        TryCustomerId(out var id) ? Ok(await portal.GetReviewsAsync(id, ct)) : Unauthorized();

    [HttpPost("reviews")]
    public async Task<IActionResult> CreateReview(CustomerReviewRequest request, CancellationToken ct)
    {
        if (!TryCustomerId(out var id)) return Unauthorized();
        var validation = await reviewValidator.ValidateAsync(request, ct);
        return validation.IsValid ? Action(await portal.CreateReviewAsync(id, request, ct)) : BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
    }

    [HttpGet("support-tickets")]
    public async Task<IActionResult> SupportTickets(CancellationToken ct) =>
        TryCustomerId(out var id) ? Ok(await portal.GetSupportTicketsAsync(id, ct)) : Unauthorized();

    [HttpPost("support-tickets")]
    public async Task<IActionResult> CreateSupportTicket(CustomerSupportTicketRequest request, CancellationToken ct)
    {
        if (!TryCustomerId(out var id)) return Unauthorized();
        var validation = await ticketValidator.ValidateAsync(request, ct);
        return validation.IsValid ? Action(await portal.CreateSupportTicketAsync(id, request, ct)) : BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
    }

    [HttpPost("support-tickets/{ticketId:guid}/messages")]
    public async Task<IActionResult> AddSupportMessage(Guid ticketId, CustomerSupportMessageRequest request, CancellationToken ct)
    {
        if (!TryCustomerId(out var id)) return Unauthorized();
        var validation = await messageValidator.ValidateAsync(request, ct);
        return validation.IsValid ? Action(await portal.AddSupportMessageAsync(id, ticketId, request.Message, ct)) : BadRequest(new ValidationProblemDetails(validation.ToDictionary()));
    }

    [HttpGet("notifications")]
    public async Task<IActionResult> Notifications([FromQuery] int page = 1, [FromQuery] int pageSize = 30, CancellationToken ct = default) =>
        TryCustomerId(out var id) ? Ok(await portal.GetNotificationsAsync(id, page, pageSize, ct)) : Unauthorized();

    [HttpPost("notifications/{notificationId:guid}/read")]
    public async Task<IActionResult> MarkNotificationRead(Guid notificationId, CancellationToken ct) =>
        TryCustomerId(out var id) ? await portal.MarkNotificationReadAsync(id, notificationId, ct) ? NoContent() : NotFound() : Unauthorized();

    [HttpGet("export")]
    public async Task<IActionResult> Export(CancellationToken ct) =>
        TryCustomerId(out var id) ? Action(await portal.ExportAsync(id, ct)) : Unauthorized();

    [HttpPost("leave")]
    public async Task<IActionResult> Leave(CancellationToken ct) =>
        TryCustomerId(out var id) ? Action(await portal.LeaveAsync(id, ct)) : Unauthorized();

    private bool TryCustomerId(out Guid id) => Guid.TryParse(User.FindFirstValue("customer_id"), out id) &&
        Guid.TryParse(User.FindFirstValue("tenant_id"), out _);

    private IActionResult Action<T>(CustomerPortalResult<T> result) where T : class => result.IsSuccess ? Ok(result.Value) :
        result.ErrorCode is "CUSTOMER_NOT_FOUND" or "ORDER_NOT_FOUND" or "ADDRESS_NOT_FOUND" or "SPECIAL_DATE_NOT_FOUND" or "TICKET_NOT_FOUND" or "REVIEW_NOT_FOUND"
            ? NotFound(new { code = result.ErrorCode, message = result.ErrorMessage })
            : result.ErrorCode is "REVIEW_NOT_ELIGIBLE" or "REVIEW_ALREADY_EXISTS" or "TICKET_CLOSED" or "CONTACT_IN_USE"
                ? Conflict(new { code = result.ErrorCode, message = result.ErrorMessage })
                : BadRequest(new { code = result.ErrorCode, message = result.ErrorMessage });
}
