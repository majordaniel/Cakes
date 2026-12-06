using CakeShop.Domain.Common;

namespace CakeShop.Domain.Entities;

public sealed class CustomerAccount : BaseEntity
{
    public string? Email { get; set; }
    public string? NormalizedEmail { get; set; }
    public string? PendingEmail { get; set; }
    public string? NormalizedPendingEmail { get; set; }
    public string? Phone { get; set; }
    public string? NormalizedPhone { get; set; }
    public string? PendingPhone { get; set; }
    public string? NormalizedPendingPhone { get; set; }
    public string? PasswordHash { get; set; }
    public string FullName { get; set; } = string.Empty;
    public DateTime? EmailVerifiedAt { get; set; }
    public DateTime? PhoneVerifiedAt { get; set; }
    public bool TwoFactorEnabled { get; set; }
    public int SecurityVersion { get; set; }
    public string Status { get; set; } = "Active";
    public DateTime? LastLoginAt { get; set; }
}

public sealed class Customer : TenantEntity
{
    public Guid? CustomerAccountId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public DateOnly? Birthday { get; set; }
    public bool MarketingConsent { get; set; }
    public DateTime? TermsAcceptedAtUtc { get; set; }
    public string? TermsVersion { get; set; }
    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;
    public string Status { get; set; } = "Active";
    public string? Notes { get; set; }
    public string? Tags { get; set; }
}

public sealed class CustomerLogin : BaseEntity
{
    public Guid CustomerAccountId { get; set; }
    public string Provider { get; set; } = string.Empty;
    public string ProviderKey { get; set; } = string.Empty;
}

public sealed class CustomerRefreshToken : TenantEntity
{
    public Guid CustomerAccountId { get; set; }
    public Guid CustomerId { get; set; }
    public Guid FamilyId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public string? ReplacedByTokenHash { get; set; }
    public string? DeviceInfo { get; set; }
    public int SecurityVersionSnapshot { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
}

public sealed class CustomerOtp : BaseEntity
{
    public Guid? CustomerAccountId { get; set; }
    public string Destination { get; set; } = string.Empty;
    public string Purpose { get; set; } = string.Empty;
    public string CodeHash { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }
    public int FailedAttempts { get; set; }
}

public sealed class HubSsoCode : BaseEntity
{
    public Guid CustomerAccountId { get; set; }
    public Guid TargetTenantId { get; set; }
    public string CodeHash { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }
}
