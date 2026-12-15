using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Notifications;
using CakeShop.Application.Storefront;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure.Finance;
using CakeShop.Infrastructure.Plans;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CakeShop.Infrastructure.Storefront;

public sealed class CustomerPortalService(AppDbContext db,
    IPasswordHasher<CustomerAccount> passwordHasher, INotificationQueue? notifications = null,
    ISmsNotificationSender? smsNotifications = null, IConfiguration? configuration = null,
    BranchScope? branchScope = null, RefundService? refunds = null, PaymentsService? payments = null,
    ProductionService? production = null, IFileStorage? fileStorage = null, FeatureFlagService? featureFlags = null)
{
    public async Task<CustomerPortalResult<CustomerProfileResponse>> GetProfileAsync(Guid customerId, CancellationToken ct)
    {
        var pair = await OwnedMembershipAsync(customerId, ct);
        return pair is null ? Fail<CustomerProfileResponse>("CUSTOMER_NOT_FOUND", "Customer membership not found.") :
            CustomerPortalResult<CustomerProfileResponse>.Success(Profile(pair.Value.Customer, pair.Value.Account));
    }

    public async Task<CustomerPortalResult<CustomerProfileResponse>> UpdateProfileAsync(Guid customerId,
        CustomerProfileUpdateRequest request, CancellationToken ct)
    {
        var pair = await OwnedMembershipAsync(customerId, ct);
        if (pair is null) return Fail<CustomerProfileResponse>("CUSTOMER_NOT_FOUND", "Customer membership not found.");
        pair.Value.Account.FullName = request.FullName.Trim();
        pair.Value.Customer.Name = request.FullName.Trim();
        pair.Value.Customer.MarketingConsent = request.MarketingConsent;
        AddAudit("customer.profile.updated", new { customerId, marketingConsent = request.MarketingConsent });
        await db.SaveChangesAsync(ct);
        return CustomerPortalResult<CustomerProfileResponse>.Success(Profile(pair.Value.Customer, pair.Value.Account));
    }

    public async Task<CustomerPortalResult<CustomerProfileResponse>> VerifyContactAsync(Guid customerId, string kind,
        CustomerContactVerificationRequest request, CancellationToken ct)
    {
        var pair = await OwnedMembershipAsync(customerId, ct);
        if (pair is null) return Fail<CustomerProfileResponse>("CUSTOMER_NOT_FOUND", "Customer membership not found.");
        var isEmail = string.Equals(kind, "email", StringComparison.OrdinalIgnoreCase);
        if (!isEmail && !string.Equals(kind, "phone", StringComparison.OrdinalIgnoreCase))
            return Fail<CustomerProfileResponse>("INVALID_CONTACT_KIND", "Contact kind must be email or phone.");
        var account = pair.Value.Account;
        if (string.IsNullOrWhiteSpace(request.Code))
        {
            if (string.IsNullOrWhiteSpace(request.Value)) return Fail<CustomerProfileResponse>("CONTACT_REQUIRED", "Provide the new contact to verify.");
            var normalized = NormalizeContact(request.Value, isEmail);
            if (isEmail && !request.Value.Contains('@')) return Fail<CustomerProfileResponse>("INVALID_EMAIL", "Enter a valid email address.");
            if (!isEmail && (normalized.Length is < 9 or > 15 || normalized[0] != '+' || !normalized[1..].All(char.IsDigit)))
                return Fail<CustomerProfileResponse>("INVALID_PHONE", "Enter the phone number in E.164 format, including its country code.");
            var occupied = await db.CustomerAccounts.AnyAsync(x => x.Id != account.Id &&
                ((isEmail && (x.NormalizedEmail == normalized || x.NormalizedPendingEmail == normalized)) ||
                 (!isEmail && (x.NormalizedPhone == normalized || x.NormalizedPendingPhone == normalized))), ct);
            if (occupied) return Fail<CustomerProfileResponse>("CONTACT_IN_USE", "That contact is already linked to another account.");
            var current = isEmail ? account.NormalizedEmail : account.NormalizedPhone;
            if (current == normalized) return CustomerPortalResult<CustomerProfileResponse>.Success(Profile(pair.Value.Customer, account));
            var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
            if (isEmail) { account.PendingEmail = request.Value.Trim(); account.NormalizedPendingEmail = normalized; }
            else { account.PendingPhone = normalized; account.NormalizedPendingPhone = normalized; }
            var requestedOtp = new CustomerOtp { CustomerAccountId = account.Id, Destination = normalized,
                Purpose = isEmail ? "profile-email" : "profile-phone", CodeHash = Hash(code), ExpiresAt = DateTime.UtcNow.AddMinutes(10) };
            db.CustomerOtps.Add(requestedOtp);
            if (isEmail && notifications is not null)
                await notifications.QueueAsync("customer-verification", request.Value.Trim(), account.FullName,
                    new Dictionary<string, string?> { ["name"] = account.FullName, ["code"] = code, ["contact"] = "email" }, ct,
                    $"customer-verify:{requestedOtp.Id:N}");
            if (!isEmail && smsNotifications is not null)
                await smsNotifications.SendAsync(new(request.Value.Trim(), account.FullName, "Verify your phone",
                    $"Your CakeShop verification code is {code}. It expires in 10 minutes."), ct);
            await db.SaveChangesAsync(ct);
            AddAudit("customer.contact-verification.requested", new { kind, destination = normalized });
            await db.SaveChangesAsync(ct);
            return CustomerPortalResult<CustomerProfileResponse>.Success(Profile(pair.Value.Customer, account) with
            { DevelopmentCode = DevelopmentCode(code) });
        }

        var pendingNormalized = isEmail ? account.NormalizedPendingEmail : account.NormalizedPendingPhone;
        var pendingValue = isEmail ? account.PendingEmail : account.PendingPhone;
        if (pendingNormalized is null || pendingValue is null)
            return Fail<CustomerProfileResponse>("NO_PENDING_CONTACT", "Request verification for a contact first.");
        var otp = await FindOtpAsync(pendingNormalized, isEmail ? "profile-email" : "profile-phone", ct);
        if (otp is null || !FixedHashEquals(otp.CodeHash, request.Code))
        {
            if (otp is not null) { otp.FailedAttempts++; await db.SaveChangesAsync(ct); }
            return Fail<CustomerProfileResponse>("INVALID_OR_EXPIRED_CODE", "The verification code is invalid or expired.");
        }
        var duplicate = await db.CustomerAccounts.AnyAsync(x => x.Id != account.Id &&
            (isEmail ? x.NormalizedEmail == pendingNormalized : x.NormalizedPhone == pendingNormalized), ct);
        if (duplicate) return Fail<CustomerProfileResponse>("CONTACT_IN_USE", "That contact is already linked to another account.");
        otp.UsedAt = DateTime.UtcNow;
        if (isEmail)
        {
            account.Email = pendingValue; account.NormalizedEmail = pendingNormalized; account.EmailVerifiedAt = DateTime.UtcNow;
            account.PendingEmail = null; account.NormalizedPendingEmail = null; pair.Value.Customer.Email = account.Email;
        }
        else
        {
            account.Phone = pendingValue; account.NormalizedPhone = pendingNormalized; account.PhoneVerifiedAt = DateTime.UtcNow;
            account.PendingPhone = null; account.NormalizedPendingPhone = null; pair.Value.Customer.Phone = account.Phone;
        }
        account.SecurityVersion++;
        AddAudit("customer.contact.verified", new { kind });
        await db.SaveChangesAsync(ct);
        return CustomerPortalResult<CustomerProfileResponse>.Success(Profile(pair.Value.Customer, account));
    }

    public async Task<CustomerPortalResult<CustomerProfileResponse>> ChangePasswordAsync(Guid customerId,
        CustomerPasswordChangeRequest request, CancellationToken ct)
    {
        var pair = await OwnedMembershipAsync(customerId, ct);
        if (pair is null) return Fail<CustomerProfileResponse>("CUSTOMER_NOT_FOUND", "Customer membership not found.");
        var account = pair.Value.Account;
        if (string.IsNullOrWhiteSpace(request.CurrentPassword) || account.PasswordHash is null ||
            passwordHasher.VerifyHashedPassword(account, account.PasswordHash, request.CurrentPassword) == PasswordVerificationResult.Failed)
            return Fail<CustomerProfileResponse>("CURRENT_PASSWORD_INVALID", "The current password is incorrect.");
        if (string.IsNullOrWhiteSpace(request.NewPassword) || !StrongEnough(request.NewPassword))
            return Fail<CustomerProfileResponse>("WEAK_PASSWORD", "Password must be at least 12 characters and include letters and numbers.");
        account.PasswordHash = passwordHasher.HashPassword(account, request.NewPassword);
        // Global security version invalidates refresh tokens across tenants without cross-tenant writes.
        account.SecurityVersion++;
        AddAudit("customer.password.changed", new { customerId });
        await db.SaveChangesAsync(ct);
        return CustomerPortalResult<CustomerProfileResponse>.Success(Profile(pair.Value.Customer, account));
    }

    public async Task<CustomerPortalResult<CustomerProfileResponse>> RequestTwoFactorCodeAsync(Guid customerId, CancellationToken ct)
    {
        var pair = await OwnedMembershipAsync(customerId, ct);
        if (pair is null) return Fail<CustomerProfileResponse>("CUSTOMER_NOT_FOUND", "Customer membership not found.");
        var account = pair.Value.Account;
        if (account.Email is null || account.EmailVerifiedAt is null)
            return Fail<CustomerProfileResponse>("VERIFIED_EMAIL_REQUIRED", "A verified email address is required for two-step verification.");
        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        db.CustomerOtps.Add(new CustomerOtp { CustomerAccountId = account.Id, Destination = account.NormalizedEmail!,
            Purpose = "two-factor-settings", CodeHash = Hash(code), ExpiresAt = DateTime.UtcNow.AddMinutes(10) });
        if (notifications is not null)
            await notifications.QueueAsync("customer-verification", account.Email, account.FullName,
                new Dictionary<string, string?> { ["name"] = account.FullName, ["code"] = code, ["contact"] = "two-factor" }, ct);
        await db.SaveChangesAsync(ct);
        return CustomerPortalResult<CustomerProfileResponse>.Success(Profile(pair.Value.Customer, account) with
        { DevelopmentCode = DevelopmentCode(code) });
    }

    public async Task<CustomerPortalResult<CustomerProfileResponse>> SetTwoFactorAsync(Guid customerId,
        CustomerTwoFactorRequest request, CancellationToken ct)
    {
        var pair = await OwnedMembershipAsync(customerId, ct);
        if (pair is null) return Fail<CustomerProfileResponse>("CUSTOMER_NOT_FOUND", "Customer membership not found.");
        var account = pair.Value.Account;
        if (request.Enabled)
        {
            if (account.Email is null || account.EmailVerifiedAt is null || string.IsNullOrWhiteSpace(request.Code))
                return Fail<CustomerProfileResponse>("VERIFIED_EMAIL_REQUIRED", "Request and enter a code sent to your verified email address.");
            var otp = await FindOtpAsync(account.NormalizedEmail!, "two-factor-settings", ct);
            if (otp is null || !FixedHashEquals(otp.CodeHash, request.Code))
                return Fail<CustomerProfileResponse>("INVALID_OR_EXPIRED_CODE", "The verification code is invalid or expired.");
            otp.UsedAt = DateTime.UtcNow;
            account.TwoFactorEnabled = true;
        }
        else
        {
            if (account.PasswordHash is null || request.Password is null ||
                passwordHasher.VerifyHashedPassword(account, account.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
                return Fail<CustomerProfileResponse>("CURRENT_PASSWORD_INVALID", "Enter your current password to disable two-step verification.");
            account.TwoFactorEnabled = false;
        }
        account.SecurityVersion++;
        AddAudit("customer.two-factor.updated", new { enabled = account.TwoFactorEnabled });
        await db.SaveChangesAsync(ct);
        return CustomerPortalResult<CustomerProfileResponse>.Success(Profile(pair.Value.Customer, account));
    }

    public async Task<IReadOnlyList<CustomerAddressResponse>> GetAddressesAsync(Guid customerId, CancellationToken ct) =>
        !await OwnsMembershipAsync(customerId, ct) ? [] :
        await db.CustomerAddresses.AsNoTracking().Where(x => x.CustomerId == customerId).OrderByDescending(x => x.IsDefault)
            .ThenBy(x => x.CreatedAt).Select(x => ToAddress(x)).ToListAsync(ct);

    public async Task<CustomerPortalResult<CustomerAddressResponse>> CreateAddressAsync(Guid customerId, CustomerAddressRequest request, CancellationToken ct)
    {
        if (!await OwnsMembershipAsync(customerId, ct)) return Fail<CustomerAddressResponse>("CUSTOMER_NOT_FOUND", "Customer membership not found.");
        if (request.DeliveryZoneId.HasValue && !await db.DeliveryZones.AnyAsync(x => x.Id == request.DeliveryZoneId, ct))
            return Fail<CustomerAddressResponse>("DELIVERY_ZONE_NOT_FOUND", "Delivery zone not found.");
        var item = new CustomerAddress { CustomerId = customerId };
        ApplyAddress(item, request);
        db.CustomerAddresses.Add(item);
        if (item.IsDefault) await ClearDefaultAddressesAsync(customerId, null, ct);
        await db.SaveChangesAsync(ct);
        return CustomerPortalResult<CustomerAddressResponse>.Success(ToAddress(item));
    }

    public async Task<CustomerPortalResult<CustomerAddressResponse>> UpdateAddressAsync(Guid customerId, Guid addressId,
        CustomerAddressRequest request, CancellationToken ct)
    {
        if (!await OwnsMembershipAsync(customerId, ct)) return Fail<CustomerAddressResponse>("CUSTOMER_NOT_FOUND", "Customer membership not found.");
        var item = await db.CustomerAddresses.SingleOrDefaultAsync(x => x.Id == addressId && x.CustomerId == customerId, ct);
        if (item is null) return Fail<CustomerAddressResponse>("ADDRESS_NOT_FOUND", "Address not found.");
        if (request.DeliveryZoneId.HasValue && !await db.DeliveryZones.AnyAsync(x => x.Id == request.DeliveryZoneId, ct))
            return Fail<CustomerAddressResponse>("DELIVERY_ZONE_NOT_FOUND", "Delivery zone not found.");
        ApplyAddress(item, request);
        if (item.IsDefault) await ClearDefaultAddressesAsync(customerId, item.Id, ct);
        await db.SaveChangesAsync(ct);
        return CustomerPortalResult<CustomerAddressResponse>.Success(ToAddress(item));
    }

    public async Task<bool> DeleteAddressAsync(Guid customerId, Guid addressId, CancellationToken ct)
    {
        if (!await OwnsMembershipAsync(customerId, ct)) return false;
        var item = await db.CustomerAddresses.SingleOrDefaultAsync(x => x.Id == addressId && x.CustomerId == customerId, ct);
        if (item is null) return false;
        item.IsDeleted = true; item.DeletedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<CustomerSpecialDateResponse>> GetSpecialDatesAsync(Guid customerId, CancellationToken ct) =>
        !await OwnsMembershipAsync(customerId, ct) ? [] :
        await db.CustomerSpecialDates.AsNoTracking().Where(x => x.CustomerId == customerId).OrderBy(x => x.Date)
            .Select(x => ToSpecialDate(x)).ToListAsync(ct);

    public async Task<CustomerPortalResult<CustomerSpecialDateResponse>> CreateSpecialDateAsync(Guid customerId,
        CustomerSpecialDateRequest request, CancellationToken ct)
    {
        if (!await OwnsMembershipAsync(customerId, ct)) return Fail<CustomerSpecialDateResponse>("CUSTOMER_NOT_FOUND", "Customer membership not found.");
        var item = new CustomerSpecialDate { CustomerId = customerId, Label = request.Label.Trim(), Date = request.Date,
            IsAnnual = request.IsAnnual, ReminderDaysBefore = request.ReminderDaysBefore };
        db.CustomerSpecialDates.Add(item); await db.SaveChangesAsync(ct);
        return CustomerPortalResult<CustomerSpecialDateResponse>.Success(ToSpecialDate(item));
    }

    public async Task<CustomerPortalResult<CustomerSpecialDateResponse>> UpdateSpecialDateAsync(Guid customerId, Guid id,
        CustomerSpecialDateRequest request, CancellationToken ct)
    {
        if (!await OwnsMembershipAsync(customerId, ct)) return Fail<CustomerSpecialDateResponse>("CUSTOMER_NOT_FOUND", "Customer membership not found.");
        var item = await db.CustomerSpecialDates.SingleOrDefaultAsync(x => x.Id == id && x.CustomerId == customerId, ct);
        if (item is null) return Fail<CustomerSpecialDateResponse>("SPECIAL_DATE_NOT_FOUND", "Special date not found.");
        item.Label = request.Label.Trim(); item.Date = request.Date; item.IsAnnual = request.IsAnnual;
        item.ReminderDaysBefore = request.ReminderDaysBefore; item.LastReminderYear = null;
        await db.SaveChangesAsync(ct);
        return CustomerPortalResult<CustomerSpecialDateResponse>.Success(ToSpecialDate(item));
    }

    public async Task<bool> DeleteSpecialDateAsync(Guid customerId, Guid id, CancellationToken ct)
    {
        if (!await OwnsMembershipAsync(customerId, ct)) return false;
        var item = await db.CustomerSpecialDates.SingleOrDefaultAsync(x => x.Id == id && x.CustomerId == customerId, ct);
        if (item is null) return false;
        item.IsDeleted = true; item.DeletedAt = DateTime.UtcNow; await db.SaveChangesAsync(ct); return true;
    }

    public async Task<CustomerNotificationPreferencesResponse> GetPreferencesAsync(Guid customerId, CancellationToken ct)
    {
        if (!await OwnsMembershipAsync(customerId, ct)) return new(false, false, false, false, false);
        var row = await db.CustomerNotificationPreferences.AsNoTracking().SingleOrDefaultAsync(x => x.CustomerId == customerId, ct);
        if (row is not null) return ToPreferences(row);
        var marketing = await db.Customers.Where(x => x.Id == customerId).Select(x => x.MarketingConsent).SingleOrDefaultAsync(ct);
        return new(true, false, false, true, marketing);
    }

    public async Task<CustomerPortalResult<CustomerNotificationPreferencesResponse>> UpdatePreferencesAsync(Guid customerId,
        CustomerNotificationPreferencesRequest request, CancellationToken ct)
    {
        if (!await OwnsMembershipAsync(customerId, ct)) return Fail<CustomerNotificationPreferencesResponse>("CUSTOMER_NOT_FOUND", "Customer membership not found.");
        var customer = await db.Customers.SingleOrDefaultAsync(x => x.Id == customerId, ct);
        if (customer is null) return Fail<CustomerNotificationPreferencesResponse>("CUSTOMER_NOT_FOUND", "Customer membership not found.");
        var row = await db.CustomerNotificationPreferences.SingleOrDefaultAsync(x => x.CustomerId == customerId, ct);
        if (row is null) { row = new CustomerNotificationPreference { CustomerId = customerId }; db.CustomerNotificationPreferences.Add(row); }
        var smsAvailable = await db.TenantSettings.Where(x => x.Key == "Notifications.Sms.Enabled").Select(x => x.Value).FirstOrDefaultAsync(ct) is "true" or "True" or "1";
        var whatsAppAvailable = await db.TenantSettings.Where(x => x.Key == "Notifications.WhatsApp.Enabled").Select(x => x.Value).FirstOrDefaultAsync(ct) is "true" or "True" or "1";
        var channels = CakeShop.Application.Notifications.NotificationPreferenceRules.RequiredChannels(request.EmailEnabled, request.SmsEnabled,
            request.WhatsAppEnabled, smsAvailable, whatsAppAvailable);
        row.EmailEnabled = channels.Email; row.SmsEnabled = channels.Sms; row.WhatsAppEnabled = channels.WhatsApp;
        row.InAppEnabled = true; row.MarketingEnabled = request.MarketingEnabled;
        customer.MarketingConsent = request.MarketingEnabled;
        await db.SaveChangesAsync(ct);
        return CustomerPortalResult<CustomerNotificationPreferencesResponse>.Success(ToPreferences(row));
    }

    public async Task<IReadOnlyList<CustomerReviewResponse>> GetReviewsAsync(Guid customerId, CancellationToken ct) =>
        !await OwnsMembershipAsync(customerId, ct) ? [] :
        await db.CustomerReviews.AsNoTracking().Where(x => x.CustomerId == customerId).OrderByDescending(x => x.CreatedAt)
            .Select(x => ToReview(x)).ToListAsync(ct);

    public async Task<CustomerPortalResult<CustomerReviewResponse>> CreateReviewAsync(Guid customerId, CustomerReviewRequest request, CancellationToken ct)
    {
        if (db.CurrentTenantId is Guid tenantId && featureFlags is not null && !await featureFlags.IsEnabledAsync(tenantId, "reviews", ct))
            return Fail<CustomerReviewResponse>("FEATURE_NOT_AVAILABLE", "Customer reviews are not included in this tenant's plan.");
        if (!await OwnsMembershipAsync(customerId, ct)) return Fail<CustomerReviewResponse>("CUSTOMER_NOT_FOUND", "Customer membership not found.");
        var order = await db.Orders.SingleOrDefaultAsync(x => x.Id == request.OrderId && x.CustomerId == customerId, ct);
        if (order is null) return Fail<CustomerReviewResponse>("ORDER_NOT_FOUND", "Order not found.");
        if (order.Status != OrderStatus.Completed) return Fail<CustomerReviewResponse>("REVIEW_NOT_ELIGIBLE", "Only completed orders can be reviewed.");
        if (!await db.OrderItems.AnyAsync(x => x.OrderId == order.Id && x.ProductId == request.ProductId, ct))
            return Fail<CustomerReviewResponse>("PRODUCT_NOT_PURCHASED", "Reviews are limited to products included in this completed order.");
        if (await db.CustomerReviews.AnyAsync(x => x.OrderId == order.Id && x.ProductId == request.ProductId && x.CustomerId == customerId, ct))
            return Fail<CustomerReviewResponse>("REVIEW_ALREADY_EXISTS", "A review has already been submitted for this product in this order.");
        var review = new CustomerReview { CustomerId = customerId, OrderId = order.Id, ProductId = request.ProductId, Rating = request.Rating,
            Title = request.Title?.Trim(), Comment = request.Comment.Trim(), Status = "Pending" };
        db.CustomerReviews.Add(review); await db.SaveChangesAsync(ct);
        return CustomerPortalResult<CustomerReviewResponse>.Success(ToReview(review));
    }

    public async Task<StoreProductReviewSummary> GetProductReviewSummaryAsync(Guid productId, CancellationToken ct)
    {
        var count = await db.CustomerReviews.AsNoTracking().Where(review => review.ProductId == productId && review.Status == "Approved").CountAsync(ct);
        var average = count == 0 ? 0m : (decimal)Math.Round(await db.CustomerReviews.AsNoTracking()
            .Where(review => review.ProductId == productId && review.Status == "Approved")
            .AverageAsync(review => (double)review.Rating, ct), 2);
        var reviews = await (from review in db.CustomerReviews.AsNoTracking()
                             join customer in db.Customers.AsNoTracking() on review.CustomerId equals customer.Id
                             where review.ProductId == productId && review.Status == "Approved"
                             orderby review.CreatedAt descending
                             select new StoreProductReview(review.Rating, review.Title, review.Comment, customer.Name, review.CreatedAt))
            .Take(100).ToListAsync(ct);
        return new(average, count, reviews);
    }

    public async Task<CustomerPortalResult<CustomerSupportTicketResponse>> CreateIssueReportAsync(Guid customerId, Guid orderId,
        CustomerIssueReportRequest request, CancellationToken ct)
    {
        if (!await OwnsMembershipAsync(customerId, ct)) return Fail<CustomerSupportTicketResponse>("CUSTOMER_NOT_FOUND", "Customer membership not found.");
        var order = await db.Orders.SingleOrDefaultAsync(x => x.Id == orderId && x.CustomerId == customerId, ct);
        if (order is null) return Fail<CustomerSupportTicketResponse>("ORDER_NOT_FOUND", "Order not found.");
        if (order.Status is not (OrderStatus.Delivered or OrderStatus.Collected or OrderStatus.Completed))
            return Fail<CustomerSupportTicketResponse>("ISSUE_NOT_ELIGIBLE", "A delivery or collection must be completed before reporting an issue.");
        var photos = request.Photos ?? [];
        if (photos.Count > 8 || db.CurrentTenantId is not Guid tenantId ||
            photos.Any(photo => string.IsNullOrWhiteSpace(photo) || !photo.StartsWith(
                $"/uploads/tenants/{tenantId:N}/customer-issue-reports/{order.Id:N}/", StringComparison.OrdinalIgnoreCase)))
            return Fail<CustomerSupportTicketResponse>("INVALID_ISSUE_PHOTOS", "Issue photos must be uploaded to this tenant and order first.");
        if (order.HasOpenIssue || await db.OrderIssueReports.AnyAsync(x => x.OrderId == order.Id && x.Status == "Open", ct))
            return Fail<CustomerSupportTicketResponse>("ISSUE_ALREADY_OPEN", "An issue is already open for this order.");

        var now = DateTime.UtcNow;
        var ticketId = Guid.NewGuid();
        var ticket = new CustomerSupportTicket
        {
            Id = ticketId, CustomerId = customerId, OrderId = order.Id,
            TicketNumber = $"CARE-{now:yyyyMMdd}-{ticketId.ToString("N")[..8].ToUpperInvariant()}",
            Subject = $"Order issue: {request.Type}", Status = "Open", Priority = request.Type is "Wrong" or "Damaged" ? "High" : "Normal",
            SlaDueAtUtc = now.AddHours(await GetSupportSlaHoursAsync(ct))
        };
        var issue = new OrderIssueReport
        {
            OrderId = order.Id, CustomerId = customerId, SupportTicketId = ticket.Id, Type = request.Type,
            Description = request.Description.Trim(), PhotosJson = JsonSerializer.Serialize(photos), Status = "Open"
        };
        db.CustomerSupportTickets.Add(ticket);
        db.CustomerSupportMessages.Add(new CustomerSupportMessage { TicketId = ticket.Id, CustomerId = customerId,
            Body = request.Description.Trim(), IsStaffMessage = false });
        db.OrderIssueReports.Add(issue);
        order.HasOpenIssue = true;
        AddAudit("customer.issue-reported", new { orderId = order.Id, ticketId = ticket.Id, issue.Type });
        await db.SaveChangesAsync(ct);
        await AddInAppAsync(customerId, "issue-received", "We received your report", $"Your report for order {order.OrderNumber} is with our care team.",
            $"/account/support", $"issue-received:{issue.Id:N}", ct);
        await QueueCustomerEventAsync("issue-received", customerId, ticket, request.Description.Trim(), ct);
        return CustomerPortalResult<CustomerSupportTicketResponse>.Success((await MapTicketsAsync([ticket], ct)).Single());
    }

    public async Task<CustomerPortalResult<IssuePhotoUploadResponse>> UploadIssuePhotosAsync(Guid customerId, Guid orderId,
        IReadOnlyList<(Stream Content, string FileName)> files, CancellationToken ct)
    {
        if (fileStorage is null) return CustomerPortalResult<IssuePhotoUploadResponse>.Failure("UPLOAD_UNAVAILABLE", "Issue photo uploads are not configured.");
        if (db.CurrentTenantId is not Guid tenantId) return CustomerPortalResult<IssuePhotoUploadResponse>.Failure("TENANT_REQUIRED", "Tenant context is unavailable.");
        var order = await db.Orders.AsNoTracking().SingleOrDefaultAsync(x => x.Id == orderId && x.CustomerId == customerId, ct);
        if (order is null) return CustomerPortalResult<IssuePhotoUploadResponse>.Failure("ORDER_NOT_FOUND", "Order not found.");
        if (order.Status is not (OrderStatus.Delivered or OrderStatus.Collected or OrderStatus.Completed))
            return CustomerPortalResult<IssuePhotoUploadResponse>.Failure("ISSUE_NOT_ELIGIBLE", "A delivered or collected order is required.");
        if (files.Count is < 1 or > 8) return CustomerPortalResult<IssuePhotoUploadResponse>.Failure("INVALID_PHOTO_COUNT", "Upload between one and eight photos.");
        var urls = new List<string>(files.Count);
        foreach (var file in files)
        {
            var stored = await fileStorage.StoreImageAsync(tenantId, "customer-issue-reports", orderId,
                file.Content, file.FileName, ct);
            urls.Add(stored.LargeUrl);
        }
        return CustomerPortalResult<IssuePhotoUploadResponse>.Success(new(urls));
    }

    public async Task<IReadOnlyList<CustomerSupportTicketResponse>> GetSupportTicketsAsync(Guid customerId, CancellationToken ct)
    {
        if (!await OwnsMembershipAsync(customerId, ct)) return [];
        var tickets = await db.CustomerSupportTickets.AsNoTracking().Where(x => x.CustomerId == customerId)
            .OrderByDescending(x => x.CreatedAt).ToListAsync(ct);
        return await MapTicketsAsync(tickets, ct);
    }

    public async Task<CustomerPortalResult<CustomerSupportTicketResponse>> CreateSupportTicketAsync(Guid customerId,
        CustomerSupportTicketRequest request, CancellationToken ct)
    {
        if (!await OwnsMembershipAsync(customerId, ct)) return Fail<CustomerSupportTicketResponse>("CUSTOMER_NOT_FOUND", "Customer membership not found.");
        if (request.OrderId.HasValue && !await db.Orders.AnyAsync(x => x.Id == request.OrderId && x.CustomerId == customerId, ct))
            return Fail<CustomerSupportTicketResponse>("ORDER_NOT_FOUND", "Order not found.");
        var id = Guid.NewGuid();
        var ticket = new CustomerSupportTicket { Id = id, CustomerId = customerId, OrderId = request.OrderId,
            TicketNumber = $"SUP-{DateTime.UtcNow:yyyyMMdd}-{id.ToString("N")[..8].ToUpperInvariant()}", Subject = request.Subject.Trim(),
            SlaDueAtUtc = DateTime.UtcNow.AddHours(await GetSupportSlaHoursAsync(ct)) };
        db.CustomerSupportTickets.Add(ticket);
        db.CustomerSupportMessages.Add(new CustomerSupportMessage { TicketId = ticket.Id, CustomerId = customerId,
            Body = request.Message.Trim(), IsStaffMessage = false });
        await db.SaveChangesAsync(ct);
        return CustomerPortalResult<CustomerSupportTicketResponse>.Success((await MapTicketsAsync([ticket], ct)).Single());
    }

    public async Task<CustomerPortalResult<CustomerSupportTicketResponse>> AddSupportMessageAsync(Guid customerId,
        Guid ticketId, string message, CancellationToken ct)
    {
        if (!await OwnsMembershipAsync(customerId, ct)) return Fail<CustomerSupportTicketResponse>("CUSTOMER_NOT_FOUND", "Customer membership not found.");
        var ticket = await db.CustomerSupportTickets.SingleOrDefaultAsync(x => x.Id == ticketId && x.CustomerId == customerId, ct);
        if (ticket is null) return Fail<CustomerSupportTicketResponse>("TICKET_NOT_FOUND", "Support ticket not found.");
        if (ticket.Status == "Closed") return Fail<CustomerSupportTicketResponse>("TICKET_CLOSED", "This support ticket is closed.");
        db.CustomerSupportMessages.Add(new CustomerSupportMessage { TicketId = ticket.Id, CustomerId = customerId,
            Body = message.Trim(), IsStaffMessage = false });
        ticket.Status = "Open";
        await db.SaveChangesAsync(ct);
        return CustomerPortalResult<CustomerSupportTicketResponse>.Success((await MapTicketsAsync([ticket], ct)).Single());
    }

    public async Task<IReadOnlyList<CustomerInAppNotificationResponse>> GetNotificationsAsync(Guid customerId, int page, int pageSize, CancellationToken ct) =>
        !await OwnsMembershipAsync(customerId, ct) ? [] : await db.CustomerInAppNotifications.AsNoTracking().Where(x => x.CustomerId == customerId)
            .OrderByDescending(x => x.CreatedAt).Skip((Math.Clamp(page, 1, 5000) - 1) * Math.Clamp(pageSize, 1, 100))
            .Take(Math.Clamp(pageSize, 1, 100)).Select(x => ToNotification(x)).ToListAsync(ct);

    public async Task<bool> MarkNotificationReadAsync(Guid customerId, Guid notificationId, CancellationToken ct)
    {
        if (!await OwnsMembershipAsync(customerId, ct)) return false;
        var item = await db.CustomerInAppNotifications.SingleOrDefaultAsync(x => x.Id == notificationId && x.CustomerId == customerId, ct);
        if (item is null) return false;
        item.ReadAtUtc ??= DateTime.UtcNow; await db.SaveChangesAsync(ct); return true;
    }

    public async Task<CustomerPortalResult<CustomerDataExportResponse>> ExportAsync(Guid customerId, CancellationToken ct)
    {
        var pair = await OwnedMembershipAsync(customerId, ct);
        if (pair is null) return Fail<CustomerDataExportResponse>("CUSTOMER_NOT_FOUND", "Customer membership not found.");
        var addresses = await GetAddressesAsync(customerId, ct);
        var dates = await GetSpecialDatesAsync(customerId, ct);
        var preferences = await GetPreferencesAsync(customerId, ct);
        var orders = await db.Orders.AsNoTracking().Where(x => x.CustomerId == customerId).OrderBy(x => x.CreatedAt).ToListAsync(ct);
        var orderIds = orders.Select(x => x.Id).ToArray();
        var items = await db.OrderItems.AsNoTracking().Where(x => orderIds.Contains(x.OrderId)).ToListAsync(ct);
        var itemIds = items.Select(x => x.Id).ToArray();
        var options = await db.OrderItemOptions.AsNoTracking().Where(x => itemIds.Contains(x.OrderItemId)).ToListAsync(ct);
        var addOns = await db.OrderItemAddOns.AsNoTracking().Where(x => itemIds.Contains(x.OrderItemId)).ToListAsync(ct);
        var histories = await db.OrderStatusHistory.AsNoTracking().Where(x => orderIds.Contains(x.OrderId)).OrderBy(x => x.ChangedAtUtc).ToListAsync(ct);
        var notes = await db.OrderNotes.AsNoTracking().Where(x => orderIds.Contains(x.OrderId) && x.IsCustomerVisible).ToListAsync(ct);
        var attachments = await db.OrderAttachments.AsNoTracking().Where(x => orderIds.Contains(x.OrderId)).ToListAsync(ct);
        var deliveries = await db.Deliveries.AsNoTracking().Where(x => orderIds.Contains(x.OrderId)).ToListAsync(ct);
        var payments = await db.Payments.AsNoTracking().Where(x => x.CustomerId == customerId).ToListAsync(ct);
        var refunds = await db.RefundRecords.AsNoTracking().Where(x => orderIds.Contains(x.OrderId)).ToListAsync(ct);
        var currency = await db.Tenants.AsNoTracking().Where(x => x.Id == db.CurrentTenantId).Select(x => x.Currency).SingleAsync(ct);
        var wallet = await (from entry in db.WalletTransactions.AsNoTracking()
                            join account in db.WalletAccounts.AsNoTracking() on entry.WalletAccountId equals account.Id
                            where entry.CustomerId == customerId
                            select new WalletTransactionResponse(entry.Id, entry.Type, entry.Reason, entry.Amount,
                                entry.BalanceAfter, entry.Reference, entry.OrderId, entry.CreatedAt)).ToListAsync(ct);
        var transactions = payments.Select(p => new CustomerTransactionResponse(p.Id, "payment", p.Status.ToString(),
                p.Reference, p.Amount, p.Currency, p.CreatedAt, p.OrderId, orders.FirstOrDefault(o => o.Id == p.OrderId)?.OrderNumber, p.Method.ToString()))
            .Concat(refunds.Select(r => new CustomerTransactionResponse(r.Id, "refund", r.Status.ToString(), "REFUND-" + r.Id,
                r.Amount, currency, r.UpdatedAt ?? r.CreatedAt, r.OrderId,
                orders.FirstOrDefault(o => o.Id == r.OrderId)?.OrderNumber, r.Destination)))
            .Concat(wallet.Select(w => new CustomerTransactionResponse(w.Id, "wallet", "Successful", w.Reference, w.Amount,
                currency, w.CreatedAtUtc, w.OrderId, orders.FirstOrDefault(o => o.Id == w.OrderId)?.OrderNumber, w.Type + ": " + w.Reason)))
            .ToArray();
        var orderRows = orders.Select(order => new CustomerPrivacyOrder(order.Id, order.OrderNumber, order.Status.ToString(),
            order.PaymentStatus.ToString(), order.GrandTotal, order.AmountPaid, order.BalanceDue, order.CreatedAt,
            order.BranchId, order.FulfilmentType, order.RequestedDate, order.DeliveryAddressSnapshot,
            items.Where(i => i.OrderId == order.Id).Select(i => new CustomerPrivacyOrderItem(i.Id, i.ProductNameSnapshot,
                i.Quantity, i.UnitPriceSnapshot, i.LineTotalSnapshot, i.MessageOnCake, i.DesignNotes,
                options.Where(o => o.OrderItemId == i.Id).Select(o => new CustomerPrivacyOrderOption(o.GroupNameSnapshot,
                    o.ValueNameSnapshot, o.KindSnapshot, o.PriceAdjustmentSnapshot)).ToArray(),
                addOns.Where(a => a.OrderItemId == i.Id).Select(a => new CustomerPrivacyOrderAddOn(a.NameSnapshot, a.UnitPriceSnapshot)).ToArray())).ToArray(),
            transactions.Where(t => t.OrderId == order.Id).ToArray(),
            histories.Where(h => h.OrderId == order.Id).Select(h => new CustomerPrivacyOrderStatus(h.PreviousStatus?.ToString(), h.NewStatus.ToString(), h.ChangedAtUtc)).ToArray(),
            notes.Where(n => n.OrderId == order.Id).Select(n => new CustomerPrivacyOrderNote(true, n.Body, n.CreatedAt)).ToArray(),
            attachments.Where(a => a.OrderId == order.Id).Select(a => new CustomerPrivacyAttachment(a.OrderItemId, a.Url, a.Kind, a.FileName)).ToArray(),
            deliveries.Where(d => d.OrderId == order.Id).OrderByDescending(d => d.ScheduledAtUtc).Select(d =>
                new CustomerPrivacyDelivery(d.Status.ToString(), d.ScheduledAtUtc, d.EtaAtUtc, d.DeliveredAtUtc, d.FailureReason)).FirstOrDefault())).ToArray();
        var reviews = await GetReviewsAsync(customerId, ct);
        var tickets = await GetSupportTicketsAsync(customerId, ct);
        var inApp = await db.CustomerInAppNotifications.AsNoTracking().Where(x => x.CustomerId == customerId)
            .OrderBy(x => x.CreatedAt).Select(x => ToNotification(x)).ToListAsync(ct);
        return CustomerPortalResult<CustomerDataExportResponse>.Success(new(db.CurrentTenantId!.Value, DateTime.UtcNow,
            Profile(pair.Value.Customer, pair.Value.Account), addresses, dates, preferences, orderRows, reviews, tickets, inApp, wallet));
    }

    public async Task<CustomerPortalResult<CustomerLeaveResponse>> LeaveAsync(Guid customerId, CancellationToken ct)
    {
        var customer = await db.Customers.SingleOrDefaultAsync(x => x.Id == customerId, ct);
        if (customer is null) return Fail<CustomerLeaveResponse>("CUSTOMER_NOT_FOUND", "Customer membership not found.");
        var setting = await db.TenantSettings.AsNoTracking().Where(x => x.Key == "CustomerLeaveDataPolicy").Select(x => x.Value).SingleOrDefaultAsync(ct);
        var policy = string.Equals(setting, "anonymize", StringComparison.OrdinalIgnoreCase) ? "anonymize" : "retain-hidden";
        customer.Status = "Left"; customer.MarketingConsent = false;
        var sessions = await db.CustomerRefreshTokens.Where(x => x.CustomerId == customerId && x.RevokedAt == null).ToListAsync(ct);
        foreach (var session in sessions) session.RevokedAt = DateTime.UtcNow;
        if (policy == "anonymize")
        {
            customer.Name = "Former customer"; customer.Email = null; customer.Phone = null; customer.Notes = null; customer.Tags = null;
            customer.CustomerAccountId = null;
            await SoftDeleteCustomerDataAsync(customerId, ct);
        }
        AddAudit("customer.membership.left", new { customerId, policy });
        await db.SaveChangesAsync(ct);
        return CustomerPortalResult<CustomerLeaveResponse>.Success(new(customer.Status, policy));
    }

    public async Task<IReadOnlyList<AdminReviewResponse>> ListReviewsForModerationAsync(string? status, int page, int pageSize, CancellationToken ct)
    {
        var scopedOrders = branchScope?.IsAssignedBranchOnly == true
            ? branchScope.ForUserBranches(db.Orders.AsNoTracking()) : db.Orders.AsNoTracking();
        var query = from review in db.CustomerReviews.AsNoTracking()
                    join customer in db.Customers.AsNoTracking() on review.CustomerId equals customer.Id
                    join order in scopedOrders on review.OrderId equals order.Id
                    join product in db.Products.AsNoTracking() on review.ProductId equals product.Id into products
                    from product in products.DefaultIfEmpty()
                    where string.IsNullOrWhiteSpace(status) || review.Status == status
                    orderby review.CreatedAt descending
                    select new AdminReviewResponse(review.Id, review.CustomerId, review.OrderId, order.OrderNumber,
                        review.ProductId, product == null ? "Deleted product" : product.Name, customer.Name, review.Rating,
                        review.Title, review.Comment, review.Status, review.StaffResponse, review.CreatedAt);
        return await query.Skip((Math.Clamp(page, 1, 5000) - 1) * Math.Clamp(pageSize, 1, 100)).Take(Math.Clamp(pageSize, 1, 100)).ToListAsync(ct);
    }

    public async Task<CustomerPortalResult<AdminReviewResponse>> ModerateReviewAsync(Guid reviewId, string decision,
        string? response, Guid staffUserId, CancellationToken ct)
    {
        var review = await db.CustomerReviews.SingleOrDefaultAsync(x => x.Id == reviewId, ct);
        if (review is null) return Fail<AdminReviewResponse>("REVIEW_NOT_FOUND", "Review not found.");
        var scopedOrder = await db.Orders.AsNoTracking().SingleOrDefaultAsync(x => x.Id == review.OrderId, ct);
        if (scopedOrder is null || branchScope is { IsAssignedBranchOnly: true } scope && !await scope.CanAccessAsync(scopedOrder.BranchId, ct))
            return Fail<AdminReviewResponse>("REVIEW_NOT_FOUND", "Review not found.");
        if (decision is not ("approve" or "reject" or "reply")) return Fail<AdminReviewResponse>("INVALID_DECISION", "Decision must be approve, reject, or reply.");
        if (decision == "reply" && string.IsNullOrWhiteSpace(response))
            return Fail<AdminReviewResponse>("RESPONSE_REQUIRED", "A public response is required.");
        if (decision != "reply") review.Status = decision == "approve" ? "Approved" : "Rejected";
        review.StaffResponse = response?.Trim(); review.ModeratedByUserId = staffUserId; review.ModeratedAtUtc = DateTime.UtcNow;
        AddAudit("customer-review.moderated", new { review.Id, decision, staffUserId });
        await db.SaveChangesAsync(ct);
        var result = await (from current in db.CustomerReviews.AsNoTracking()
                            join customer in db.Customers.AsNoTracking() on current.CustomerId equals customer.Id
                            join order in db.Orders.AsNoTracking() on current.OrderId equals order.Id
                            join product in db.Products.AsNoTracking() on current.ProductId equals product.Id into products
                            from product in products.DefaultIfEmpty()
                            where current.Id == review.Id
                            select new AdminReviewResponse(current.Id, current.CustomerId, current.OrderId, order.OrderNumber,
                                current.ProductId, product == null ? "Deleted product" : product.Name, customer.Name, current.Rating,
                                current.Title, current.Comment, current.Status, current.StaffResponse, current.CreatedAt)).SingleAsync(ct);
        await AddInAppAsync(review.CustomerId, "review-moderated", "Review update",
            decision == "reply" ? "The shop replied to your review." : $"Your review for order {result.OrderNumber} was {review.Status.ToLowerInvariant()}.",
            "/account/reviews", $"review-moderated:{review.Id:N}:{review.Status}:{review.ModeratedAtUtc:O}", ct);
        return CustomerPortalResult<AdminReviewResponse>.Success(result);
    }

    public async Task<IReadOnlyList<CustomerSupportQueueItem>> ListSupportQueueAsync(string? status, int page, int pageSize, CancellationToken ct)
    {
        var query = db.CustomerSupportTickets.AsNoTracking().Where(x => string.IsNullOrWhiteSpace(status) || x.Status == status);
        if (branchScope?.IsAssignedBranchOnly == true)
        {
            var visibleOrderIds = branchScope.ForUserBranches(db.Orders.AsNoTracking()).Select(x => x.Id);
            query = query.Where(x => x.OrderId.HasValue && visibleOrderIds.Contains(x.OrderId.Value));
        }
        var now = DateTime.UtcNow;
        var rows = await query.OrderByDescending(x => x.CreatedAt)
            .Skip((Math.Clamp(page, 1, 5000) - 1) * Math.Clamp(pageSize, 1, 100)).Take(Math.Clamp(pageSize, 1, 100))
            .Select(x => new
            {
                x.Id, x.TicketNumber, x.CustomerId, x.OrderId, x.Subject, x.Status, x.Priority, x.AssignedToUserId,
                CustomerName = db.Customers.Where(c => c.Id == x.CustomerId).Select(c => c.Name).FirstOrDefault(),
                AssignedToName = x.AssignedToUserId.HasValue ? db.Users.Where(u => u.Id == x.AssignedToUserId.Value).Select(u => u.FullName).FirstOrDefault() : null,
                x.CreatedAt, x.SlaDueAtUtc, x.ResolutionType, x.ResolutionNote,
                IssueType = db.OrderIssueReports.Where(i => i.SupportTicketId == x.Id).Select(i => i.Type).FirstOrDefault(),
                IssueDescription = db.OrderIssueReports.Where(i => i.SupportTicketId == x.Id).Select(i => i.Description).FirstOrDefault()
            }).ToListAsync(ct);
        return rows.Select(x => new CustomerSupportQueueItem(x.Id, x.TicketNumber, x.CustomerId, x.OrderId, x.Subject,
            x.Status, x.Priority, x.AssignedToUserId, x.AssignedToName, x.CustomerName, x.CreatedAt, x.SlaDueAtUtc,
            x.SlaDueAtUtc.HasValue && x.SlaDueAtUtc.Value < now && x.Status is not ("Resolved" or "Closed"),
            x.IssueType, x.IssueDescription, x.ResolutionType, x.ResolutionNote)).ToArray();
    }

    public async Task<IReadOnlyList<CustomerSupportAssignee>> ListSupportAssigneesAsync(CancellationToken ct)
    {
        var users = db.Users.AsNoTracking().Where(x => x.IsActive && x.UserType == UserType.Staff);
        if (branchScope?.IsAssignedBranchOnly == true)
        {
            var visibleBranchIds = branchScope.Apply(db.Branches.AsNoTracking()).Select(x => x.Id);
            users = users.Where(user => db.UserBranches.Any(assignment => assignment.UserId == user.Id && visibleBranchIds.Contains(assignment.BranchId)));
        }
        return await users.OrderBy(x => x.FullName).Select(x => new CustomerSupportAssignee(x.Id, x.FullName, x.Email)).ToListAsync(ct);
    }

    public async Task<CustomerPortalResult<CustomerSupportTicketResponse>> GetSupportTicketForStaffAsync(Guid ticketId, CancellationToken ct)
    {
        var ticket = await db.CustomerSupportTickets.SingleOrDefaultAsync(x => x.Id == ticketId, ct);
        if (ticket is null || !await StaffCanAccessTicketAsync(ticket, ct)) return Fail<CustomerSupportTicketResponse>("TICKET_NOT_FOUND", "Support ticket not found.");
        return CustomerPortalResult<CustomerSupportTicketResponse>.Success((await MapTicketsAsync([ticket], ct, includeInternal: true)).Single());
    }

    public async Task<CustomerPortalResult<CustomerSupportTicketResponse>> StaffReplyAsync(Guid ticketId,
        string message, Guid staffUserId, bool isInternal, CancellationToken ct)
    {
        var ticket = await db.CustomerSupportTickets.SingleOrDefaultAsync(x => x.Id == ticketId, ct);
        if (ticket is null || !await StaffCanAccessTicketAsync(ticket, ct)) return Fail<CustomerSupportTicketResponse>("TICKET_NOT_FOUND", "Support ticket not found.");
        db.CustomerSupportMessages.Add(new CustomerSupportMessage { TicketId = ticket.Id, StaffUserId = staffUserId,
            IsStaffMessage = true, IsInternal = isInternal, Body = message.Trim() });
        if (!isInternal) ticket.Status = "WaitingForCustomer";
        AddAudit(isInternal ? "customer-care.internal-note" : "customer-care.reply", new { ticket.Id, staffUserId });
        await db.SaveChangesAsync(ct);
        if (!isInternal)
        {
            await AddInAppAsync(ticket.CustomerId, "support-reply", "Support replied", $"There is a new reply to ticket {ticket.TicketNumber}.",
                "/account/support", $"support-reply:{ticket.Id:N}:{ticket.UpdatedAt:O}", ct);
            await QueueCustomerEventAsync("support-reply", ticket.CustomerId, ticket, message.Trim(), ct);
        }
        return CustomerPortalResult<CustomerSupportTicketResponse>.Success((await MapTicketsAsync([ticket], ct, includeInternal: true)).Single());
    }

    public async Task<CustomerPortalResult<CustomerSupportTicketResponse>> UpdateSupportTicketAsync(Guid ticketId,
        CustomerSupportTicketUpdateRequest request, Guid staffUserId, CancellationToken ct)
    {
        var ticket = await db.CustomerSupportTickets.SingleOrDefaultAsync(x => x.Id == ticketId, ct);
        if (ticket is null || !await StaffCanAccessTicketAsync(ticket, ct)) return Fail<CustomerSupportTicketResponse>("TICKET_NOT_FOUND", "Support ticket not found.");
        var status = string.IsNullOrWhiteSpace(request.Status) ? ticket.Status : request.Status.Trim();
        var priority = string.IsNullOrWhiteSpace(request.Priority) ? ticket.Priority : request.Priority.Trim();
        if (status is not ("Open" or "InProgress" or "WaitingForCustomer" or "Resolved" or "Closed"))
            return Fail<CustomerSupportTicketResponse>("INVALID_STATUS", "Ticket status is not supported.");
        if (priority is not ("Low" or "Normal" or "High" or "Urgent"))
            return Fail<CustomerSupportTicketResponse>("INVALID_PRIORITY", "Ticket priority is not supported.");
        if (request.AssignedToUserId.HasValue)
        {
            var validAssignee = await db.Users.AnyAsync(x => x.Id == request.AssignedToUserId.Value && x.IsActive && x.UserType == UserType.Staff, ct);
            if (validAssignee && ticket.OrderId.HasValue)
            {
                var branchId = await db.Orders.Where(x => x.Id == ticket.OrderId.Value).Select(x => x.BranchId).SingleAsync(ct);
                validAssignee = await db.UserBranches.AnyAsync(x => x.UserId == request.AssignedToUserId.Value && x.BranchId == branchId, ct);
            }
            if (!validAssignee) return Fail<CustomerSupportTicketResponse>("INVALID_ASSIGNEE", "Assignee must be active staff assigned to the order branch.");
        }
        ticket.Status = status; ticket.Priority = priority; ticket.AssignedToUserId = request.AssignedToUserId;
        if (status == "Closed") ticket.ClosedAtUtc = DateTime.UtcNow;
        if (status == "Resolved") ticket.ResolvedAtUtc ??= DateTime.UtcNow;
        AddAudit("customer-care.ticket.updated", new { ticket.Id, ticket.Status, ticket.Priority, ticket.AssignedToUserId, staffUserId });
        await db.SaveChangesAsync(ct);
        return CustomerPortalResult<CustomerSupportTicketResponse>.Success((await MapTicketsAsync([ticket], ct, includeInternal: true)).Single());
    }

    public async Task<CustomerPortalResult<CustomerSupportTicketResponse>> ResolveSupportTicketAsync(Guid ticketId,
        CustomerSupportResolutionRequest request, string idempotencyKey, Guid staffUserId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > 128)
            return Fail<CustomerSupportTicketResponse>("IDEMPOTENCY_KEY_REQUIRED", "Provide a valid Idempotency-Key.");
        if (string.IsNullOrWhiteSpace(request.Note) || request.Note.Trim().Length > 2000)
            return Fail<CustomerSupportTicketResponse>("RESOLUTION_NOTE_REQUIRED", "A resolution note of at most 2000 characters is required.");
        var ticket = await db.CustomerSupportTickets.SingleOrDefaultAsync(x => x.Id == ticketId, ct);
        if (ticket is null || !await StaffCanAccessTicketAsync(ticket, ct)) return Fail<CustomerSupportTicketResponse>("TICKET_NOT_FOUND", "Support ticket not found.");
        if (ticket.ResolvedAtUtc.HasValue)
            return ticket.ResolutionIdempotencyKey == idempotencyKey
                ? CustomerPortalResult<CustomerSupportTicketResponse>.Success((await MapTicketsAsync([ticket], ct, includeInternal: true)).Single())
                : Fail<CustomerSupportTicketResponse>("TICKET_ALREADY_RESOLVED", "This ticket has already been resolved.");

        var type = request.Type.Trim().ToLowerInvariant();
        switch (type)
        {
            case "refund":
                if (!ticket.OrderId.HasValue || !request.Amount.HasValue || refunds is null)
                    return Fail<CustomerSupportTicketResponse>("REFUND_RESOLUTION_INVALID", "A linked order, amount, and refund service are required.");
                var refundResult = await refunds.RequestAsync(new RefundRequest(ticket.OrderId.Value, request.PaymentId,
                    request.Amount.Value, request.Note.Trim(), request.Destination ?? "OriginalPaymentMethod", "care:" + idempotencyKey), staffUserId, ct);
                if (!refundResult.IsSuccess) return Fail<CustomerSupportTicketResponse>(refundResult.ErrorCode ?? "REFUND_FAILED", refundResult.ErrorMessage ?? "Refund request failed.");
                break;
            case "goodwill-credit":
                if (!request.Amount.HasValue || payments is null)
                    return Fail<CustomerSupportTicketResponse>("CREDIT_RESOLUTION_INVALID", "An amount and payment service are required.");
                var credit = await payments.CreditGoodwillAsync(ticket.CustomerId, request.Amount.Value, request.Note.Trim(), "care:" + idempotencyKey, staffUserId, ct);
                if (!credit.IsSuccess) return Fail<CustomerSupportTicketResponse>(credit.ErrorCode ?? "CREDIT_FAILED", credit.ErrorMessage ?? "Store credit failed.");
                break;
            case "remake":
                if (!ticket.OrderId.HasValue || production is null)
                    return Fail<CustomerSupportTicketResponse>("REMAKE_RESOLUTION_INVALID", "A linked order and production service are required.");
                var productionTicket = await db.ProductionTickets.Where(x => x.OrderId == ticket.OrderId.Value && x.Status != ProductionStatus.Remake)
                    .OrderBy(x => x.CreatedAt).Select(x => (Guid?)x.Id).FirstOrDefaultAsync(ct);
                if (!productionTicket.HasValue) return Fail<CustomerSupportTicketResponse>("PRODUCTION_TICKET_NOT_FOUND", "No production ticket is available to remake.");
                var remake = await production.ChangeStatusAsync(productionTicket.Value,
                    new ProductionStatusRequest(ProductionStatus.Remake, request.Note.Trim()), staffUserId, ct);
                if (!remake.IsSuccess) return Fail<CustomerSupportTicketResponse>(remake.ErrorCode ?? "REMAKE_FAILED", "The remake could not be scheduled.");
                break;
            default:
                return Fail<CustomerSupportTicketResponse>("INVALID_RESOLUTION", "Resolution type must be refund, goodwill-credit, or remake.");
        }

        ticket.Status = "Resolved"; ticket.ResolvedAtUtc = DateTime.UtcNow; ticket.ClosedAtUtc = null;
        ticket.ResolutionType = type; ticket.ResolutionNote = request.Note.Trim(); ticket.ResolutionIdempotencyKey = idempotencyKey;
        var issues = await db.OrderIssueReports.Where(x => x.SupportTicketId == ticket.Id && x.Status == "Open").ToListAsync(ct);
        foreach (var issue in issues)
        {
            issue.Status = "Resolved"; issue.ResolvedByUserId = staffUserId; issue.ResolvedAtUtc = DateTime.UtcNow; issue.Resolution = request.Note.Trim();
        }
        if (ticket.OrderId.HasValue)
        {
            var order = await db.Orders.SingleOrDefaultAsync(x => x.Id == ticket.OrderId.Value, ct);
            if (order is not null) order.HasOpenIssue = await db.OrderIssueReports.AnyAsync(x => x.OrderId == order.Id && x.Status == "Open" && x.SupportTicketId != ticket.Id, ct);
        }
        AddAudit("customer-care.ticket.resolved", new { ticket.Id, type, idempotencyKey, staffUserId });
        await db.SaveChangesAsync(ct);
        await AddInAppAsync(ticket.CustomerId, "issue-resolved", "Your support case is resolved", request.Note.Trim(),
            "/account/support", $"issue-resolved:{ticket.Id:N}", ct);
        await QueueCustomerEventAsync("issue-resolved", ticket.CustomerId, ticket, request.Note.Trim(), ct);
        return CustomerPortalResult<CustomerSupportTicketResponse>.Success((await MapTicketsAsync([ticket], ct, includeInternal: true)).Single());
    }

    public async Task AddInAppAsync(Guid customerId, string eventKey, string title, string body, string? link,
        string dedupeKey, CancellationToken ct)
    {
        if (!await OwnsMembershipAsync(customerId, ct)) return;
        var enabled = await db.CustomerNotificationPreferences.Where(x => x.CustomerId == customerId)
            .Select(x => (bool?)x.InAppEnabled).SingleOrDefaultAsync(ct) ?? true;
        if (!enabled || await db.CustomerInAppNotifications.AnyAsync(x => x.DeduplicationKey == dedupeKey, ct)) return;
        db.CustomerInAppNotifications.Add(new CustomerInAppNotification { CustomerId = customerId, EventKey = eventKey,
            Title = title, Body = body, LinkUrl = link, DeduplicationKey = dedupeKey });
        await db.SaveChangesAsync(ct);
    }

    private async Task<(Customer Customer, CustomerAccount Account)?> OwnedMembershipAsync(Guid customerId, CancellationToken ct)
    {
        var customer = await db.Customers.SingleOrDefaultAsync(x => x.Id == customerId && x.Status == "Active", ct);
        if (customer?.CustomerAccountId is not Guid accountId) return null;
        var account = await db.CustomerAccounts.SingleOrDefaultAsync(x => x.Id == accountId && x.Status == "Active", ct);
        return account is null ? null : (customer, account);
    }

    private Task<bool> OwnsMembershipAsync(Guid customerId, CancellationToken ct) =>
        db.Customers.AnyAsync(x => x.Id == customerId && x.Status == "Active", ct);

    private async Task ClearDefaultAddressesAsync(Guid customerId, Guid? except, CancellationToken ct)
    {
        var defaults = await db.CustomerAddresses.Where(x => x.CustomerId == customerId && x.IsDefault && x.Id != except).ToListAsync(ct);
        foreach (var address in defaults) address.IsDefault = false;
    }

    private async Task<List<CustomerSupportTicketResponse>> MapTicketsAsync(IReadOnlyList<CustomerSupportTicket> tickets, CancellationToken ct)
        => await MapTicketsAsync(tickets, ct, includeInternal: false);

    private async Task<List<CustomerSupportTicketResponse>> MapTicketsAsync(IReadOnlyList<CustomerSupportTicket> tickets,
        CancellationToken ct, bool includeInternal)
    {
        var ids = tickets.Select(x => x.Id).ToArray();
        var messages = await db.CustomerSupportMessages.AsNoTracking().Where(x => ids.Contains(x.TicketId))
            .Where(x => includeInternal || !x.IsInternal)
            .OrderBy(x => x.CreatedAt).ToListAsync(ct);
        var issues = await db.OrderIssueReports.AsNoTracking().Where(x => x.SupportTicketId.HasValue && ids.Contains(x.SupportTicketId.Value))
            .ToListAsync(ct);
        var customerIds = tickets.Select(x => x.CustomerId).Distinct().ToArray();
        var customerNames = await db.Customers.AsNoTracking().Where(x => customerIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.Name, ct);
        var orderIds = tickets.Where(x => x.OrderId.HasValue).Select(x => x.OrderId!.Value).Distinct().ToArray();
        var orderNumbers = await db.Orders.AsNoTracking().Where(x => orderIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.OrderNumber, ct);
        return tickets.Select(ticket => new CustomerSupportTicketResponse(ticket.Id, ticket.TicketNumber, ticket.OrderId,
            ticket.Subject, customerNames.GetValueOrDefault(ticket.CustomerId), ticket.OrderId.HasValue ? orderNumbers.GetValueOrDefault(ticket.OrderId.Value) : null,
            ticket.Status, ticket.Priority, ticket.CreatedAt, ticket.SlaDueAtUtc, ticket.AssignedToUserId,
            ticket.ResolvedAtUtc, ticket.ResolutionType, ticket.ResolutionNote,
            issues.FirstOrDefault(x => x.SupportTicketId == ticket.Id)?.Type,
            issues.FirstOrDefault(x => x.SupportTicketId == ticket.Id)?.Description,
            ParsePhotos(issues.FirstOrDefault(x => x.SupportTicketId == ticket.Id)?.PhotosJson),
            messages.Where(x => x.TicketId == ticket.Id).Select(x => new CustomerSupportMessageResponse(x.Id,
                x.IsStaffMessage, x.IsInternal, x.Body, x.AttachmentUrl, x.CreatedAt)).ToArray())).ToList();
    }

    private async Task<int> GetSupportSlaHoursAsync(CancellationToken ct)
    {
        var value = await db.TenantSettings.AsNoTracking().Where(x => x.Key == "CustomerCareSlaHours")
            .Select(x => x.Value).SingleOrDefaultAsync(ct);
        return int.TryParse(value, out var hours) ? Math.Clamp(hours, 1, 168) : 24;
    }

    private async Task<bool> StaffCanAccessTicketAsync(CustomerSupportTicket ticket, CancellationToken ct)
    {
        if (branchScope is null || !branchScope.IsAssignedBranchOnly) return true;
        if (!ticket.OrderId.HasValue) return false;
        var visibleOrderIds = branchScope.ForUserBranches(db.Orders.AsNoTracking()).Select(x => x.Id);
        return await visibleOrderIds.AnyAsync(id => id == ticket.OrderId.Value, ct);
    }

    private async Task QueueCustomerEventAsync(string eventKey, Guid customerId, CustomerSupportTicket ticket,
        string note, CancellationToken ct)
    {
        if (notifications is null) return;
        var recipient = await db.Customers.AsNoTracking().Where(x => x.Id == customerId)
            .Select(x => new { x.Name, x.Email }).SingleOrDefaultAsync(ct);
        if (recipient is null || string.IsNullOrWhiteSpace(recipient.Email)) return;
        await notifications.QueueAsync(eventKey, recipient.Email, recipient.Name, new Dictionary<string, string?>
        {
            ["name"] = recipient.Name, ["ticketNumber"] = ticket.TicketNumber, ["subject"] = ticket.Subject,
            ["message"] = note, ["orderUrl"] = ticket.OrderId.HasValue && configuration is not null
                ? await NotificationLinkBuilder.OrderUrlAsync(db, ticket.OrderId.Value, configuration, ct)
                : ticket.OrderId.HasValue ? $"/account/orders/{ticket.OrderId.Value}" : "/account/support"
        }, ct, $"customer-care:{ticket.Id:N}:{eventKey}:{ticket.UpdatedAt:O}");
    }

    private static IReadOnlyList<string> ParsePhotos(string? photosJson)
    {
        if (string.IsNullOrWhiteSpace(photosJson)) return [];
        try { return JsonSerializer.Deserialize<string[]>(photosJson) ?? []; }
        catch (JsonException) { return []; }
    }

    private async Task SoftDeleteCustomerDataAsync(Guid customerId, CancellationToken ct)
    {
        foreach (var item in await db.CustomerAddresses.Where(x => x.CustomerId == customerId).ToListAsync(ct)) { item.IsDeleted = true; item.DeletedAt = DateTime.UtcNow; }
        foreach (var item in await db.CustomerSpecialDates.Where(x => x.CustomerId == customerId).ToListAsync(ct)) { item.IsDeleted = true; item.DeletedAt = DateTime.UtcNow; }
        foreach (var item in await db.CustomerNotificationPreferences.Where(x => x.CustomerId == customerId).ToListAsync(ct)) { item.IsDeleted = true; item.DeletedAt = DateTime.UtcNow; }
        foreach (var item in await db.CustomerReviews.Where(x => x.CustomerId == customerId).ToListAsync(ct))
        { item.Title = null; item.Comment = "Review text removed under the tenant's data retention policy."; item.StaffResponse = null; }
        foreach (var ticket in await db.CustomerSupportTickets.Where(x => x.CustomerId == customerId).ToListAsync(ct))
        { ticket.Subject = "Former customer support request"; ticket.OrderId = null; ticket.Status = "Closed"; ticket.ClosedAtUtc = DateTime.UtcNow; }
        foreach (var message in await db.CustomerSupportMessages.Where(x => x.CustomerId == customerId).ToListAsync(ct))
        { message.Body = "Message content removed under the tenant's data retention policy."; message.AttachmentUrl = null; message.CustomerId = null; }
        foreach (var item in await db.CustomerInAppNotifications.Where(x => x.CustomerId == customerId).ToListAsync(ct))
        { item.IsDeleted = true; item.DeletedAt = DateTime.UtcNow; item.Title = "Notification removed"; item.Body = ""; item.LinkUrl = null; }
    }

    private static void ApplyAddress(CustomerAddress item, CustomerAddressRequest request)
    {
        item.Label = request.Label.Trim(); item.RecipientName = request.RecipientName.Trim(); item.Phone = request.Phone.Trim();
        item.AddressLine = request.AddressLine.Trim(); item.Locality = request.Locality?.Trim(); item.City = request.City.Trim();
        item.State = request.State?.Trim(); item.PostalCode = request.PostalCode?.Trim();
        item.DeliveryInstructions = request.DeliveryInstructions?.Trim(); item.DeliveryZoneId = request.DeliveryZoneId; item.IsDefault = request.IsDefault;
    }

    private static CustomerProfileResponse Profile(Customer customer, CustomerAccount account) => new(customer.Id,
        account.FullName, account.Email, account.Phone, account.EmailVerifiedAt is not null, account.PhoneVerifiedAt is not null,
        account.PendingEmail, account.PendingPhone, customer.MarketingConsent, account.TwoFactorEnabled);
    private static CustomerAddressResponse ToAddress(CustomerAddress x) => new(x.Id, x.Label, x.RecipientName, x.Phone,
        x.AddressLine, x.Locality, x.City, x.State, x.PostalCode, x.DeliveryInstructions, x.DeliveryZoneId, x.IsDefault);
    private static CustomerSpecialDateResponse ToSpecialDate(CustomerSpecialDate x) => new(x.Id, x.Label, x.Date, x.IsAnnual, x.ReminderDaysBefore);
    private static CustomerNotificationPreferencesResponse ToPreferences(CustomerNotificationPreference x) =>
        new(x.EmailEnabled, x.SmsEnabled, x.WhatsAppEnabled, x.InAppEnabled, x.MarketingEnabled);
    private static CustomerReviewResponse ToReview(CustomerReview x) => new(x.Id, x.OrderId, x.ProductId, x.Rating, x.Title, x.Comment, x.Status, x.StaffResponse, x.CreatedAt);
    private static CustomerInAppNotificationResponse ToNotification(CustomerInAppNotification x) =>
        new(x.Id, x.EventKey, x.Title, x.Body, x.LinkUrl, x.CreatedAt, x.ReadAtUtc);
    private async Task<CustomerOtp?> FindOtpAsync(string destination, string purpose, CancellationToken ct) =>
        await db.CustomerOtps.Where(x => x.Destination == destination && x.Purpose == purpose && x.UsedAt == null &&
            x.ExpiresAt > DateTime.UtcNow && x.FailedAttempts < 5).OrderByDescending(x => x.CreatedAt).FirstOrDefaultAsync(ct);
    private static string NormalizeContact(string value, bool email) => email ? value.Trim().ToUpperInvariant() : value.Trim().Replace(" ", "").Replace("-", "");
    private string? DevelopmentCode(string code) => configuration?.GetValue<bool>("CustomerAuth:ExposeOtpInDevelopment") == true &&
        string.Equals(configuration["ASPNETCORE_ENVIRONMENT"], "Development", StringComparison.OrdinalIgnoreCase) ? code : null;
    private void AddAudit(string action, object detail) => db.AuditLogs.Add(new AuditLog { TenantId = db.CurrentTenantId,
        Action = action, Entity = "Customer", AfterJson = JsonSerializer.Serialize(detail), At = DateTime.UtcNow });
    private static bool StrongEnough(string value) => value.Length >= 12 && value.Any(char.IsLetter) && value.Any(char.IsDigit);
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static bool FixedHashEquals(string expected, string supplied) => CryptographicOperations.FixedTimeEquals(
        Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(Hash(supplied)));
    private static CustomerPortalResult<T> Fail<T>(string code, string message) where T : class => CustomerPortalResult<T>.Failure(code, message);
}
