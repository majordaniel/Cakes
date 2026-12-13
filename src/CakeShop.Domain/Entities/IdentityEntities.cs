using CakeShop.Domain.Common;
using CakeShop.Domain.Enums;

namespace CakeShop.Domain.Entities;

public sealed class User : BaseEntity, IOptionalTenantEntity
{
    public Guid? TenantId { get; set; }
    public string Email { get; set; } = string.Empty;
    public string NormalizedEmail { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? NormalizedPhone { get; set; }
    public string PasswordHash { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public UserType UserType { get; set; } = UserType.Staff;
    public string? PlatformRole { get; set; }
    public int AccessFailedCount { get; set; }
    public DateTime? LockoutEnd { get; set; }
    public DateTime? LastLoginAt { get; set; }
}

public sealed class Role : TenantEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsSystem { get; set; }
}

public sealed class Permission : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Module { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

public sealed class RolePermission : TenantEntity
{
    public Guid RoleId { get; set; }
    public Guid PermissionId { get; set; }
}

public sealed class UserRole : TenantEntity
{
    public Guid UserId { get; set; }
    public Guid RoleId { get; set; }
}

public sealed class UserBranch : TenantEntity
{
    public Guid UserId { get; set; }
    public Guid BranchId { get; set; }
}

public sealed class RefreshToken : BaseEntity, IOptionalTenantEntity
{
    public Guid UserId { get; set; }
    public Guid? TenantId { get; set; }
    public Guid FamilyId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public string? ReplacedByTokenHash { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
}

public sealed class LoginAttempt : BaseEntity, IOptionalTenantEntity
{
    public Guid? TenantId { get; set; }
    public Guid? UserId { get; set; }
    public string NormalizedEmail { get; set; } = string.Empty;
    public string? IpAddress { get; set; }
    public bool Succeeded { get; set; }
    public DateTime AttemptedAt { get; set; } = DateTime.UtcNow;
}

public sealed class AuditLog : BaseEntity, IOptionalTenantEntity
{
    public Guid? TenantId { get; set; }
    public Guid? UserId { get; set; }
    public Guid? ActorUserId { get; set; }
    public Guid? ImpersonatedUserId { get; set; }
    public Guid? ImpersonationSessionId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string Entity { get; set; } = string.Empty;
    public Guid? EntityId { get; set; }
    public string? BeforeJson { get; set; }
    public string? AfterJson { get; set; }
    public string? IpAddress { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
}

public sealed class ImpersonationSession : BaseEntity
{
    public Guid RealUserId { get; set; }
    public Guid ImpersonatedUserId { get; set; }
    public Guid TenantId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
    public DateTime? EndedAt { get; set; }
}

public sealed class PlatformUserInvite : BaseEntity
{
    public string Email { get; set; } = string.Empty;
    public string NormalizedEmail { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string PlatformRole { get; set; } = "Support";
    public string InviteTokenHash { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public DateTime? AcceptedAt { get; set; }
}
