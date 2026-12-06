namespace CakeShop.Application.Tenants;

public sealed record CreateTenantWithOwnerRequest(
    string TenantName,
    string Slug,
    string PrimaryHost,
    string OwnerFullName,
    string OwnerEmail,
    string OwnerPassword,
    string? OwnerPhone,
    string TimeZone = "Africa/Lagos",
    string Currency = "NGN");

public sealed record CreatedTenantResponse(Guid TenantId, string TenantName, string Slug, string PrimaryHost, Guid OwnerUserId);
