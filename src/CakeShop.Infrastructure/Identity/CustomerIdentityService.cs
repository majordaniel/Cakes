using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Notifications;
using CakeShop.Application.Auth;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace CakeShop.Infrastructure.Identity;

public sealed class CustomerIdentityService(
    AppDbContext db,
    ITenantProvider tenantProvider,
    IPasswordHasher<CustomerAccount> passwordHasher,
    IConfiguration configuration,
    IHttpContextAccessor httpContextAccessor,
    INotificationQueue? notifications = null)
{
    private static readonly TimeSpan AccessLifetime = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan RefreshLifetime = TimeSpan.FromDays(30);
    private static readonly TimeSpan OtpLifetime = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan SsoLifetime = TimeSpan.FromSeconds(60);

    public async Task<CustomerAuthResponse?> RegisterAsync(CustomerRegisterRequest request, CancellationToken ct)
    {
        if (tenantProvider.TenantId is not Guid tenantId || !HasContact(request.Email, request.Phone) || !StrongEnough(request.Password)) return null;
        var email = NormalizeEmail(request.Email);
        var phone = NormalizePhone(request.Phone);
        if (await ContactExistsAsync(email, phone, ct)) return null;
        var account = new CustomerAccount { Email = request.Email?.Trim(), NormalizedEmail = email,
            Phone = phone, NormalizedPhone = phone, FullName = request.FullName.Trim() };
        account.PasswordHash = passwordHasher.HashPassword(account, request.Password);
        db.CustomerAccounts.Add(account);
        var customer = await EnsureMembershipAsync(account, tenantId, request.MarketingConsent, ct);
        var session = await CreateSessionAsync(account, customer, tenantId, ct);
        await db.SaveChangesAsync(ct);
        if (notifications is not null)
        {
            var tenantName = await db.Tenants.Where(x => x.Id == tenantId).Select(x => x.Name).SingleAsync(ct);
            await notifications.QueueAsync("welcome", account.Email, account.FullName,
                new Dictionary<string, string?> { ["name"] = account.FullName, ["tenantName"] = tenantName }, ct);
        }
        return session;
    }

    public async Task<CustomerAuthResponse?> LoginAsync(CustomerLoginRequest request, CancellationToken ct)
    {
        if (tenantProvider.TenantId is not Guid tenantId) return null;
        var destination = NormalizeIdentifier(request.Identifier);
        var account = await db.CustomerAccounts.SingleOrDefaultAsync(x =>
            (x.NormalizedEmail != null && x.NormalizedEmail == destination) ||
            (x.NormalizedPhone != null && x.NormalizedPhone == destination), ct);
        if (account is null || account.Status != "Active") return null;
        var valid = request.Password is not null && account.PasswordHash is not null &&
                    passwordHasher.VerifyHashedPassword(account, account.PasswordHash, request.Password) != PasswordVerificationResult.Failed;
        if (!valid && request.OtpCode is not null)
            valid = await ConsumeOtpAsync(destination, "login", request.OtpCode, ct);
        if (!valid) return null;
        if (account.TwoFactorEnabled && request.Password is not null && account.PasswordHash is not null &&
            passwordHasher.VerifyHashedPassword(account, account.PasswordHash, request.Password) != PasswordVerificationResult.Failed)
        {
            if (request.OtpCode is null || account.NormalizedEmail is null ||
                !await ConsumeOtpAsync(account.NormalizedEmail, "two-factor-login", request.OtpCode, ct)) return null;
        }
        var currentMembership = await db.Customers.SingleOrDefaultAsync(x => x.CustomerAccountId == account.Id, ct);
        if (currentMembership?.Status == "Left") return null;
        await LinkVerifiedMatchesAsync(account, tenantId, ct);
        var membership = await EnsureMembershipAsync(account, tenantId, false, ct);
        account.LastLoginAt = DateTime.UtcNow;
        var response = await CreateSessionAsync(account, membership, tenantId, ct);
        await db.SaveChangesAsync(ct);
        return response;
    }

    public async Task<CustomerIdentityResponse> RequestOtpAsync(CustomerOtpRequest request, CancellationToken ct)
    {
        if (tenantProvider.TenantId is null) return new("If the account is eligible, a code will be sent.");
        var destination = NormalizeIdentifier(request.Identifier);
        var account = await FindAccountAsync(destination, ct);
        if (request.Purpose is not ("login" or "verify-email" or "verify-phone" or "reset-password" or "two-factor-login"))
            return new("If the account is eligible, a code will be sent.");
        if (request.Purpose == "login" || request.Purpose == "reset-password")
        {
            if (account is null) return new("If the account is eligible, a code will be sent.");
        }
        if (request.Purpose == "two-factor-login" && (account is null || !account.TwoFactorEnabled ||
            account.Email is null || account.EmailVerifiedAt is null))
            return new("If the account is eligible, a code will be sent.");
        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        var otpDestination = request.Purpose == "two-factor-login" ? account!.NormalizedEmail! : destination;
        var otp = new CustomerOtp { CustomerAccountId = account?.Id,
            Destination = otpDestination, Purpose = request.Purpose, CodeHash = Hash(code), ExpiresAt = DateTime.UtcNow.Add(OtpLifetime) };
        db.CustomerOtps.Add(otp);
        await db.SaveChangesAsync(ct);
        var recipientEmail = account?.EmailVerifiedAt is not null ? account.Email : destination.Contains('@') ? destination : null;
        if (notifications is not null && recipientEmail is not null)
            await notifications.QueueAsync("customer-verification", recipientEmail, account?.FullName,
                new Dictionary<string, string?> { ["name"] = account?.FullName ?? "Customer", ["code"] = code,
                    ["contact"] = request.Purpose }, ct, $"customer-otp:{otp.Id:N}");
        return new("If the account is eligible, a code will be sent.", configuration.GetValue<bool>("CustomerAuth:ExposeOtpInDevelopment") &&
            string.Equals(configuration["ASPNETCORE_ENVIRONMENT"], "Development", StringComparison.OrdinalIgnoreCase) ? code : null);
    }

    public async Task<bool> VerifyAsync(CustomerVerifyRequest request, CancellationToken ct)
    {
        if (tenantProvider.TenantId is null) return false;
        var destination = NormalizeIdentifier(request.Identifier);
        var otp = await FindOtpAsync(destination, ["verify-email", "verify-phone"], ct);
        if (otp is null) return false;
        if (!FixedHashEquals(otp.CodeHash, request.Code))
        {
            otp.FailedAttempts++;
            await db.SaveChangesAsync(ct);
            return false;
        }
        otp.UsedAt = DateTime.UtcNow;
        var account = otp.CustomerAccountId is Guid id ? await db.CustomerAccounts.SingleOrDefaultAsync(x => x.Id == id, ct) : null;
        if (account is null) return true;
        if (otp.Purpose == "verify-email" && account.NormalizedEmail == destination) account.EmailVerifiedAt = DateTime.UtcNow;
        if (otp.Purpose == "verify-phone" && account.NormalizedPhone == destination) account.PhoneVerifiedAt = DateTime.UtcNow;
        var membership = await db.Customers.SingleOrDefaultAsync(x => x.CustomerAccountId == account.Id, ct);
        if (membership is not null)
        {
            if (account.EmailVerifiedAt is not null) membership.Email = account.Email;
            if (account.PhoneVerifiedAt is not null) membership.Phone = account.Phone;
        }
        await LinkVerifiedMatchesAsync(account, tenantProvider.TenantId.Value, ct);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> ForgotPasswordAsync(CustomerForgotPasswordRequest request, CancellationToken ct)
    {
        await RequestOtpAsync(new CustomerOtpRequest(request.Identifier, "reset-password"), ct);
        return true;
    }

    public async Task<bool> ResetPasswordAsync(CustomerResetPasswordRequest request, CancellationToken ct)
    {
        if (tenantProvider.TenantId is null || !StrongEnough(request.NewPassword)) return false;
        var destination = NormalizeIdentifier(request.Identifier);
        if (!await ConsumeOtpAsync(destination, "reset-password", request.Code, ct)) return false;
        var account = await FindAccountAsync(destination, ct);
        if (account is null) return false;
        account.PasswordHash = passwordHasher.HashPassword(account, request.NewPassword);
        account.SecurityVersion++;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<CustomerAuthResponse?> RefreshAsync(string refreshToken, CancellationToken ct)
    {
        if (tenantProvider.TenantId is not Guid tenantId) return null;
        var hash = Hash(refreshToken);
        var stored = await db.CustomerRefreshTokens.SingleOrDefaultAsync(x => x.TokenHash == hash, ct);
        if (stored is null) return null;
        if (stored.RevokedAt is not null)
        {
            var family = await db.CustomerRefreshTokens.Where(x => x.FamilyId == stored.FamilyId && x.RevokedAt == null).ToListAsync(ct);
            foreach (var item in family) item.RevokedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return null;
        }
        if (stored.ExpiresAt <= DateTime.UtcNow || stored.TenantId != tenantId) return null;
        var account = await db.CustomerAccounts.SingleOrDefaultAsync(x => x.Id == stored.CustomerAccountId && x.Status == "Active", ct);
        var customer = await db.Customers.SingleOrDefaultAsync(x => x.Id == stored.CustomerId && x.CustomerAccountId == stored.CustomerAccountId, ct);
        if (account is null || customer is null || customer.Status != "Active" ||
            stored.SecurityVersionSnapshot != account.SecurityVersion) return null;
        stored.RevokedAt = DateTime.UtcNow;
        var response = await CreateSessionAsync(account, customer, tenantId, ct, stored.FamilyId);
        stored.ReplacedByTokenHash = Hash(response.RefreshToken);
        await db.SaveChangesAsync(ct);
        return response;
    }

    public async Task<bool> LogoutAsync(string refreshToken, CancellationToken ct)
    {
        if (tenantProvider.TenantId is not Guid tenantId) return false;
        var token = await db.CustomerRefreshTokens.SingleOrDefaultAsync(x => x.TokenHash == Hash(refreshToken) && x.TenantId == tenantId, ct);
        if (token is null || token.RevokedAt is not null) return false;
        token.RevokedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<CustomerAuthResponse?> JoinAsync(CustomerJoinRequest request, CancellationToken ct)
    {
        if (tenantProvider.TenantId is not Guid tenantId || !request.AcceptTerms) return null;
        var identifier = NormalizeIdentifier(request.Identifier);
        var account = await FindAccountAsync(identifier, ct);
        if (account is null || account.Status != "Active" || account.PasswordHash is null ||
            passwordHasher.VerifyHashedPassword(account, account.PasswordHash, request.Password) == PasswordVerificationResult.Failed) return null;
        var alreadyMember = await db.Customers.AnyAsync(x => x.CustomerAccountId == account.Id && x.Status == "Active", ct);
        await LinkVerifiedMatchesAsync(account, tenantId, ct);
        var customer = await EnsureMembershipAsync(account, tenantId, request.MarketingConsent, ct, reactivate: true);
        var response = await CreateSessionAsync(account, customer, tenantId, ct);
        await db.SaveChangesAsync(ct);
        if (!alreadyMember && notifications is not null)
        {
            var tenantName = await db.Tenants.Where(x => x.Id == tenantId).Select(x => x.Name).SingleAsync(ct);
            await notifications.QueueAsync("joined-business", account.Email, account.FullName,
                new Dictionary<string, string?> { ["name"] = account.FullName, ["tenantName"] = tenantName }, ct);
        }
        return response;
    }

    public async Task<bool> IsCustomerMemberAsync(Guid accountId, CancellationToken ct) =>
        tenantProvider.TenantId is Guid && await db.Customers.AnyAsync(x => x.CustomerAccountId == accountId && x.Status == "Active", ct);

    public async Task<CustomerSsoCodeResponse?> IssueSsoCodeAsync(Guid accountId, CustomerSsoCodeRequest request, CancellationToken ct)
    {
        if ((!tenantProvider.IsPlatformContext && !tenantProvider.IsCustomerHubContext) || tenantProvider.TenantId is not null) return null;
        var accountExists = await db.CustomerAccounts.AnyAsync(x => x.Id == accountId && x.Status == "Active", ct);
        var tenantExists = await db.Tenants.AnyAsync(x => x.Id == request.TenantId && x.Status == "Active", ct);
        // The hub's sanctioned cross-tenant lookup is limited to the authenticated account only.
        if (!accountExists || !tenantExists) return null;
        var code = NewSecret();
        var expiry = DateTime.UtcNow.Add(SsoLifetime);
        db.HubSsoCodes.Add(new HubSsoCode { CustomerAccountId = accountId, TargetTenantId = request.TenantId,
            CodeHash = Hash(code), ExpiresAt = expiry });
        await db.SaveChangesAsync(ct);
        var host = await GetTenantPrimaryHostAsync(request.TenantId, ct);
        return new(code, expiry, host is null ? null : $"https://{host}/auth/customer/sso/exchange");
    }

    public async Task<CustomerAuthResponse?> ExchangeSsoAsync(string code, bool acceptTerms, bool marketingConsent, CancellationToken ct)
    {
        if (tenantProvider.TenantId is not Guid tenantId) return null;
        var stored = await db.HubSsoCodes.SingleOrDefaultAsync(x => x.CodeHash == Hash(code), ct);
        if (stored is null || stored.TargetTenantId != tenantId || stored.UsedAt is not null || stored.ExpiresAt <= DateTime.UtcNow) return null;
        var account = await db.CustomerAccounts.SingleOrDefaultAsync(x => x.Id == stored.CustomerAccountId && x.Status == "Active", ct);
        if (account is null) return null;
        var existingMembership = await db.Customers.SingleOrDefaultAsync(x => x.CustomerAccountId == account.Id, ct);
        if (existingMembership is null && !acceptTerms) return null;
        await LinkVerifiedMatchesAsync(account, tenantId, ct);
        var customer = await EnsureMembershipAsync(account, tenantId, marketingConsent, ct);
        if (existingMembership is null) { customer.TermsAcceptedAtUtc = DateTime.UtcNow; customer.TermsVersion = "current"; }
        stored.UsedAt = DateTime.UtcNow;
        var response = await CreateSessionAsync(account, customer, tenantId, ct);
        await db.SaveChangesAsync(ct);
        if (existingMembership is null && notifications is not null)
        {
            var tenantName = await db.Tenants.Where(x => x.Id == tenantId).Select(x => x.Name).SingleAsync(ct);
            await notifications.QueueAsync("joined-business", account.Email, account.FullName,
                new Dictionary<string, string?> { ["name"] = account.FullName, ["tenantName"] = tenantName }, ct);
        }
        return response;
    }

    public Task<CustomerAuthResponse?> ExchangeSsoAsync(string code, CancellationToken ct) =>
        ExchangeSsoAsync(code, false, false, ct);

    public async Task<IReadOnlyList<CustomerHubTenantResponse>> GetHubAsync(Guid accountId, CancellationToken ct)
    {
        if (!tenantProvider.IsPlatformContext && !tenantProvider.IsCustomerHubContext) return [];
        if (tenantProvider is not CakeShop.Infrastructure.Tenancy.TenantContext context) return [];
        var priorHost = context.Host; var priorTenantId = context.TenantId;
        var priorPlatform = context.IsPlatformContext; var priorHub = context.IsCustomerHubContext;
        var memberships = await ReadHubMembershipsAsync(accountId).Where(x => x.Status == "Active")
            .Select(x => new { x.Id, x.TenantId, x.JoinedAt }).ToListAsync(ct);
        var result = new List<CustomerHubTenantResponse>(memberships.Count);
        foreach (var membership in memberships)
        {
            context.Set(priorHost, membership.TenantId);
            var tenant = await db.Tenants.SingleOrDefaultAsync(x => x.Id == membership.TenantId, ct);
            if (tenant is null) continue;
            var logo = await db.TenantThemes.Where(x => x.TenantId == membership.TenantId).Select(x => x.LogoUrl).FirstOrDefaultAsync(ct);
            var host = await db.TenantDomains.Where(x => x.TenantId == membership.TenantId && x.IsPrimary).Select(x => x.Host).FirstOrDefaultAsync(ct) ?? "";
            var activeOrders = await db.Orders.CountAsync(o => o.CustomerId == membership.Id && o.Status != CakeShop.Domain.Enums.OrderStatus.Cancelled &&
                o.Status != CakeShop.Domain.Enums.OrderStatus.Completed && o.Status != CakeShop.Domain.Enums.OrderStatus.Refunded, ct);
            result.Add(new(tenant.Id, tenant.Name, logo, host, membership.JoinedAt, activeOrders));
        }
        context.Set(priorHost, priorTenantId, priorPlatform, priorHub);
        return result;
    }

    // The sole sanctioned Hub cross-tenant membership query; it is always bounded to the authenticated account.
    private IQueryable<Customer> ReadHubMembershipsAsync(Guid accountId) =>
        db.Customers.IgnoreQueryFilters().Where(x => x.CustomerAccountId == accountId && !x.IsDeleted);

    private async Task<string?> GetTenantPrimaryHostAsync(Guid tenantId, CancellationToken ct)
    {
        if (tenantProvider is not CakeShop.Infrastructure.Tenancy.TenantContext context) return null;
        var priorHost = context.Host; var priorTenantId = context.TenantId;
        var priorPlatform = context.IsPlatformContext; var priorHub = context.IsCustomerHubContext;
        context.Set(priorHost, tenantId);
        var host = await db.TenantDomains.Where(x => x.TenantId == tenantId && x.IsPrimary).Select(x => x.Host).FirstOrDefaultAsync(ct);
        context.Set(priorHost, priorTenantId, priorPlatform, priorHub);
        return host;
    }

    public async Task<HubAccountResponse?> GetHubAccountAsync(Guid accountId, CancellationToken ct)
    {
        if (!tenantProvider.IsPlatformContext && !tenantProvider.IsCustomerHubContext) return null;
        var account = await db.CustomerAccounts.SingleOrDefaultAsync(x => x.Id == accountId && x.Status == "Active", ct);
        return account is null ? null : new(account.FullName, account.Email, account.Phone,
            account.EmailVerifiedAt, account.PhoneVerifiedAt, account.TwoFactorEnabled);
    }

    public async Task<bool> UpdateHubAccountAsync(Guid accountId, HubAccountUpdateRequest request, CancellationToken ct)
    {
        if ((!tenantProvider.IsPlatformContext && !tenantProvider.IsCustomerHubContext) || string.IsNullOrWhiteSpace(request.FullName)) return false;
        var account = await db.CustomerAccounts.SingleOrDefaultAsync(x => x.Id == accountId && x.Status == "Active", ct);
        if (account is null) return false;
        account.FullName = request.FullName.Trim();
        if (request.Email is not null && NormalizeEmail(request.Email) != account.NormalizedEmail)
        {
            var normalized = NormalizeEmail(request.Email);
            if (await db.CustomerAccounts.AnyAsync(x => x.Id != accountId && (x.NormalizedEmail == normalized || x.NormalizedPendingEmail == normalized), ct)) return false;
            account.PendingEmail = request.Email.Trim(); account.NormalizedPendingEmail = normalized;
        }
        if (request.Phone is not null && NormalizePhone(request.Phone) != account.NormalizedPhone)
        {
            var normalized = NormalizePhone(request.Phone);
            if (await db.CustomerAccounts.AnyAsync(x => x.Id != accountId && (x.NormalizedPhone == normalized || x.NormalizedPendingPhone == normalized), ct)) return false;
            account.PendingPhone = request.Phone.Trim(); account.NormalizedPendingPhone = normalized;
        }
        if (request.NewPassword is not null)
        {
            if (!StrongEnough(request.NewPassword)) return false;
            account.PasswordHash = passwordHasher.HashPassword(account, request.NewPassword); account.SecurityVersion++;
        }
        if (request.TwoFactorEnabled is bool enabled) account.TwoFactorEnabled = enabled;
        await db.SaveChangesAsync(ct); return true;
    }

    public async Task<CustomerIdentityResponse> RequestHubContactCodeAsync(Guid accountId, string contactType, CancellationToken ct)
    {
        if (!tenantProvider.IsPlatformContext && !tenantProvider.IsCustomerHubContext) return new("If eligible, a code will be sent.");
        var account = await db.CustomerAccounts.SingleOrDefaultAsync(x => x.Id == accountId && x.Status == "Active", ct);
        var destination = contactType == "email" ? account?.NormalizedPendingEmail : contactType == "phone" ? account?.NormalizedPendingPhone : null;
        if (account is null || destination is null) return new("If eligible, a code will be sent.");
        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        db.CustomerOtps.Add(new CustomerOtp { CustomerAccountId = account.Id, Destination = destination,
            Purpose = $"hub-verify-{contactType}", CodeHash = Hash(code), ExpiresAt = DateTime.UtcNow.Add(OtpLifetime) });
        await db.SaveChangesAsync(ct);
        if (notifications is not null && contactType == "email") await notifications.QueueAsync("customer-verification", destination,
            account.FullName, new Dictionary<string, string?> { ["name"] = account.FullName, ["code"] = code, ["contact"] = contactType }, ct);
        var exposed = configuration.GetValue<bool>("CustomerAuth:ExposeOtpInDevelopment") &&
            string.Equals(configuration["ASPNETCORE_ENVIRONMENT"], "Development", StringComparison.OrdinalIgnoreCase) ? code : null;
        return new("If eligible, a code will be sent.", exposed);
    }

    public async Task<bool> VerifyHubContactAsync(Guid accountId, string contactType, string code, CancellationToken ct)
    {
        if ((!tenantProvider.IsPlatformContext && !tenantProvider.IsCustomerHubContext) || contactType is not ("email" or "phone")) return false;
        var account = await db.CustomerAccounts.SingleOrDefaultAsync(x => x.Id == accountId && x.Status == "Active", ct);
        if (account is null) return false;
        var destination = contactType == "email" ? account.NormalizedPendingEmail : account.NormalizedPendingPhone;
        if (destination is null) return false;
        var alreadyUsed = contactType == "email"
            ? await db.CustomerAccounts.AnyAsync(x => x.Id != accountId && x.NormalizedEmail == destination, ct)
            : await db.CustomerAccounts.AnyAsync(x => x.Id != accountId && x.NormalizedPhone == destination, ct);
        if (alreadyUsed) return false;
        var otp = await FindOtpAsync(destination, [$"hub-verify-{contactType}"], ct);
        if (otp is null || !FixedHashEquals(otp.CodeHash, code)) return false;
        otp.UsedAt = DateTime.UtcNow;
        if (contactType == "email") { account.Email = account.PendingEmail; account.NormalizedEmail = account.NormalizedPendingEmail; account.EmailVerifiedAt = DateTime.UtcNow; account.PendingEmail = null; account.NormalizedPendingEmail = null; }
        else { account.Phone = account.PendingPhone; account.NormalizedPhone = account.NormalizedPendingPhone; account.PhoneVerifiedAt = DateTime.UtcNow; account.PendingPhone = null; account.NormalizedPendingPhone = null; }
        await db.SaveChangesAsync(ct); return true;
    }

    public async Task<bool> DeleteHubAccountAsync(Guid accountId, CancellationToken ct)
    {
        if ((!tenantProvider.IsPlatformContext && !tenantProvider.IsCustomerHubContext) || tenantProvider is not CakeShop.Infrastructure.Tenancy.TenantContext context) return false;
        var account = await db.CustomerAccounts.SingleOrDefaultAsync(x => x.Id == accountId && x.Status == "Active", ct);
        if (account is null) return false;
        var memberships = await ReadHubMembershipsAsync(accountId).Select(x => new { x.Id, x.TenantId }).ToListAsync(ct);
        foreach (var membership in memberships)
        {
            context.Set(null, membership.TenantId);
            var customer = await db.Customers.SingleOrDefaultAsync(x => x.Id == membership.Id && x.CustomerAccountId == accountId, ct);
            if (customer is null) continue;
            customer.CustomerAccountId = null; customer.Name = "Deleted customer"; customer.Email = null; customer.Phone = null;
            customer.Birthday = null; customer.MarketingConsent = false; customer.Notes = null; customer.Tags = null; customer.Status = "Anonymized";
            var addresses = await db.CustomerAddresses.Where(x => x.CustomerId == customer.Id).ToListAsync(ct);
            foreach (var address in addresses) { address.RecipientName = "Deleted customer"; address.Phone = ""; address.AddressLine = ""; address.Locality = null; address.City = ""; address.State = null; address.PostalCode = null; address.DeliveryInstructions = null; address.IsDeleted = true; }
            var dates = await db.CustomerSpecialDates.Where(x => x.CustomerId == customer.Id).ToListAsync(ct); foreach (var date in dates) date.IsDeleted = true;
            var prefs = await db.CustomerNotificationPreferences.Where(x => x.CustomerId == customer.Id).ToListAsync(ct); foreach (var pref in prefs) pref.IsDeleted = true;
            var reviews = await db.CustomerReviews.Where(x => x.CustomerId == customer.Id).ToListAsync(ct); foreach (var review in reviews) { review.Comment = "[removed]"; review.Title = null; review.IsDeleted = true; }
            var tickets = await db.CustomerSupportTickets.Where(x => x.CustomerId == customer.Id).ToListAsync(ct);
            foreach (var ticket in tickets) { ticket.Subject = "[removed]"; ticket.IsDeleted = true; }
            var ticketIds = tickets.Select(x => x.Id).ToArray();
            var messages = await db.CustomerSupportMessages.Where(x => ticketIds.Contains(x.TicketId)).ToListAsync(ct);
            foreach (var message in messages) { message.Body = "[removed]"; message.AttachmentUrl = null; message.CustomerId = null; }
            var inApp = await db.CustomerInAppNotifications.Where(x => x.CustomerId == customer.Id).ToListAsync(ct);
            foreach (var notification in inApp) { notification.Title = "Account deleted"; notification.Body = ""; notification.LinkUrl = null; notification.IsDeleted = true; }
            await db.SaveChangesAsync(ct);
        }
        context.Set(null, null, true);
        account.FullName = "Deleted customer"; account.Email = null; account.NormalizedEmail = null; account.Phone = null; account.NormalizedPhone = null;
        account.PendingEmail = null; account.NormalizedPendingEmail = null; account.PendingPhone = null; account.NormalizedPendingPhone = null;
        account.PasswordHash = null; account.EmailVerifiedAt = null; account.PhoneVerifiedAt = null; account.TwoFactorEnabled = false;
        account.Status = "Anonymized"; account.SecurityVersion++;
        foreach (var login in await db.CustomerLogins.Where(x => x.CustomerAccountId == accountId).ToListAsync(ct)) login.IsDeleted = true;
        foreach (var otp in await db.CustomerOtps.Where(x => x.CustomerAccountId == accountId).ToListAsync(ct)) otp.IsDeleted = true;
        foreach (var code in await db.HubSsoCodes.Where(x => x.CustomerAccountId == accountId).ToListAsync(ct)) code.IsDeleted = true;
        await db.SaveChangesAsync(ct); return true;
    }

    private async Task<CustomerAuthResponse> CreateSessionAsync(CustomerAccount account, Customer customer, Guid tenantId,
        CancellationToken ct, Guid? familyId = null)
    {
        var now = DateTime.UtcNow;
        var expires = now.Add(AccessLifetime);
        var key = Encoding.UTF8.GetBytes(configuration["Jwt:SigningKey"] ?? throw new InvalidOperationException("Jwt:SigningKey is required."));
        if (key.Length < 32) throw new InvalidOperationException("Jwt:SigningKey must contain at least 32 bytes.");
        var claims = new[] { new Claim(JwtRegisteredClaimNames.Sub, account.Id.ToString()),
            new Claim("tenant_id", tenantId.ToString()), new Claim("customer_id", customer.Id.ToString()),
            new Claim("user_type", "customer"), new Claim(JwtRegisteredClaimNames.Email, account.Email ?? "") };
        var token = new JwtSecurityToken(configuration["Jwt:Issuer"] ?? "CakeShop", configuration["Jwt:Audience"] ?? "CakeShop",
            claims, now, expires, new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256));
        var refresh = NewSecret();
        db.CustomerRefreshTokens.Add(new CustomerRefreshToken { TenantId = tenantId, CustomerAccountId = account.Id,
            CustomerId = customer.Id, FamilyId = familyId ?? Guid.NewGuid(), TokenHash = Hash(refresh),
            DeviceInfo = httpContextAccessor.HttpContext?.Request.Headers.UserAgent.ToString(), SecurityVersionSnapshot = account.SecurityVersion,
            ExpiresAt = now.Add(RefreshLifetime) });
        return new(new JwtSecurityTokenHandler().WriteToken(token), refresh, expires, customer.Id);
    }

    private async Task<Customer> EnsureMembershipAsync(CustomerAccount account, Guid tenantId, bool marketingConsent,
        CancellationToken ct, bool reactivate = false)
    {
        var customer = await db.Customers.SingleOrDefaultAsync(x => x.CustomerAccountId == account.Id, ct);
        if (customer is not null)
        {
            if (reactivate && customer.Status != "Active") customer.Status = "Active";
            customer.MarketingConsent |= marketingConsent;
            return customer;
        }
        customer = new Customer { TenantId = tenantId, CustomerAccountId = account.Id, Name = account.FullName,
            Email = account.EmailVerifiedAt is not null ? account.Email : null,
            Phone = account.PhoneVerifiedAt is not null ? account.Phone : null, MarketingConsent = marketingConsent };
        db.Customers.Add(customer);
        return customer;
    }

    private async Task LinkVerifiedMatchesAsync(CustomerAccount account, Guid tenantId, CancellationToken ct)
    {
        var candidates = await db.Customers.Where(x => x.CustomerAccountId == null && x.TenantId == tenantId &&
            x.Status == "Active" && ((account.EmailVerifiedAt != null && account.NormalizedEmail != null && x.Email != null && x.Email.ToUpper() == account.NormalizedEmail) ||
            (account.PhoneVerifiedAt != null && account.NormalizedPhone != null && x.Phone == account.NormalizedPhone))).ToListAsync(ct);
        var match = candidates.OrderBy(x => x.Id).FirstOrDefault();
        if (match is null) return;
        match.CustomerAccountId = account.Id;
        match.Name = account.FullName;
    }

    private async Task<bool> ConsumeOtpAsync(string destination, string purpose, string code, CancellationToken ct)
    {
        var otp = await FindOtpAsync(destination, [purpose], ct);
        if (otp is null || !FixedHashEquals(otp.CodeHash, code))
        {
            if (otp is not null) { otp.FailedAttempts++; await db.SaveChangesAsync(ct); }
            return false;
        }
        otp.UsedAt = DateTime.UtcNow;
        return true;
    }
    private Task<CustomerOtp?> FindOtpAsync(string destination, string[] purposes, CancellationToken ct) =>
        db.CustomerOtps.Where(x => x.Destination == destination && purposes.Contains(x.Purpose) && x.UsedAt == null &&
            x.ExpiresAt > DateTime.UtcNow && x.FailedAttempts < 5).OrderByDescending(x => x.CreatedAt).FirstOrDefaultAsync(ct);
    private Task<CustomerAccount?> FindAccountAsync(string destination, CancellationToken ct) => db.CustomerAccounts.SingleOrDefaultAsync(x =>
        x.NormalizedEmail == destination || x.NormalizedPhone == destination, ct);
    private async Task<bool> ContactExistsAsync(string? email, string? phone, CancellationToken ct) => await db.CustomerAccounts.AnyAsync(x =>
        (email != null && x.NormalizedEmail == email) || (phone != null && x.NormalizedPhone == phone), ct);
    private static bool HasContact(string? email, string? phone) => !string.IsNullOrWhiteSpace(email) || !string.IsNullOrWhiteSpace(phone);
    private static bool StrongEnough(string value) => value.Length >= 12 && value.Any(char.IsLetter) && value.Any(char.IsDigit);
    private static string NormalizeEmail(string? value) => value?.Trim().ToUpperInvariant() ?? string.Empty;
    private static string NormalizePhone(string? value) => value is null ? string.Empty : value.Trim().Replace(" ", "").Replace("-", "");
    private static string NormalizeIdentifier(string value) => value.Contains('@') ? NormalizeEmail(value) : NormalizePhone(value);
    private static string NewSecret() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static bool FixedHashEquals(string expected, string supplied) => CryptographicOperations.FixedTimeEquals(
        Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(Hash(supplied)));
}
