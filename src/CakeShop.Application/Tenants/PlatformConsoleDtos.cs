using System.ComponentModel.DataAnnotations;

namespace CakeShop.Application.Tenants;

/// <summary>Platform-wide tenant counts and basic API/database health.</summary>
public sealed record PlatformDashboardResponse(int ActiveTenants, int SuspendedTenants, bool DatabaseReachable, string ApiVersion);

/// <summary>Tenant summary returned in the platform console.</summary>
public sealed record PlatformTenantResponse(Guid Id, string Name, string Slug, string Status, string TimeZone, string Currency, string? PrimaryHost);

/// <summary>Fields that can be edited for an existing tenant.</summary>
public sealed record UpdatePlatformTenantRequest
{
    [Required, StringLength(200)]
    public required string Name { get; init; }

    [Required, StringLength(100)]
    public required string TimeZone { get; init; }

    [Required, StringLength(3, MinimumLength = 3)]
    public required string Currency { get; init; }
}

/// <summary>Requested activation state for a tenant.</summary>
public sealed record SetPlatformTenantStatusRequest
{
    public bool Suspended { get; init; }
}

/// <summary>Domain and owning tenant information shown in the platform console.</summary>
public sealed record PlatformDomainResponse(
    Guid Id, Guid TenantId, string TenantName, string Host, bool IsPrimary, bool IsVerified, string SslStatus,
    string VerificationMethod, string? VerificationToken, DateTime? VerifiedAt);

/// <summary>Request to attach a host name to an existing tenant.</summary>
public sealed record AttachPlatformDomainRequest
{
    [Required, StringLength(253)]
    public required string Host { get; init; }

    public bool IsPrimary { get; init; }
}

public sealed record VerifyPlatformDomainRequest
{
    [Required, StringLength(128, MinimumLength = 16)]
    public required string VerificationToken { get; init; }
}
