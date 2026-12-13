using System.ComponentModel.DataAnnotations;

namespace CakeShop.Application.Tenants;

/// <summary>Request to start a time-limited tenant impersonation session.</summary>
public sealed record StartImpersonationRequest
{
    [Required, StringLength(1000, MinimumLength = 10)]
    public required string Reason { get; init; }

    [Range(1, 120)]
    public int DurationMinutes { get; init; } = 30;
}

/// <summary>Short-lived credentials and metadata for an impersonation session.</summary>
public sealed record ImpersonationResponse(string AccessToken, Guid SessionId, Guid TenantId, Guid ImpersonatedUserId,
    string ImpersonatedUserName, DateTimeOffset ExpiresAt);

/// <summary>Platform user summary visible to platform administrators.</summary>
public sealed record PlatformUserResponse(Guid Id, string Email, string FullName, string PlatformRole, bool IsActive, DateTime? LastLoginAt);
public sealed record TenantAdminResponse(Guid Id, string Email, string FullName);

/// <summary>Request to invite a new platform user.</summary>
public sealed record InvitePlatformUserRequest
{
    [Required, EmailAddress, StringLength(320)]
    public required string Email { get; init; }

    [Required, StringLength(200)]
    public required string FullName { get; init; }

    [Required, RegularExpression("^(SuperAdmin|Support)$")]
    public required string PlatformRole { get; init; }
}

/// <summary>Request to accept a platform invitation.</summary>
public sealed record AcceptPlatformInviteRequest
{
    [Required, StringLength(128)]
    public required string InviteToken { get; init; }

    [Required, StringLength(200, MinimumLength = 16)]
    public required string Password { get; init; }
}

/// <summary>Request to change a platform user's active state or role.</summary>
public sealed record UpdatePlatformUserRequest
{
    [Required, RegularExpression("^(SuperAdmin|Support)$")]
    public required string PlatformRole { get; init; }
    public bool IsActive { get; init; }
}

/// <summary>Audit log query filters for the platform console.</summary>
public sealed record AuditLogQuery
{
    public Guid? TenantId { get; init; }
    public Guid? ActorUserId { get; init; }
    public string? Action { get; init; }
    public DateTimeOffset? From { get; init; }
    public DateTimeOffset? To { get; init; }
    [Range(1, 1000)] public int PageSize { get; init; } = 100;
    [Range(1, int.MaxValue)] public int Page { get; init; } = 1;
}

/// <summary>Non-sensitive audit log row.</summary>
public sealed record AuditLogResponse(Guid Id, Guid? TenantId, Guid? ActorUserId, Guid? ImpersonatedUserId,
    string Action, string Entity, Guid? EntityId, DateTimeOffset At);

/// <summary>Paginated audit log result.</summary>
public sealed record AuditLogPage(IReadOnlyList<AuditLogResponse> Items, int Page, int PageSize, int TotalCount);
