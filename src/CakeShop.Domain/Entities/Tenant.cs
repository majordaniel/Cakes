using CakeShop.Domain.Common;

namespace CakeShop.Domain.Entities;

public sealed class Tenant : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Status { get; set; } = "Active";
    public string TimeZone { get; set; } = "Africa/Lagos";
    public string Currency { get; set; } = "NGN";
    public bool IsMaster { get; set; }
}

public sealed class TenantDomain : TenantEntity
{
    public string Host { get; set; } = string.Empty;
    public bool IsPrimary { get; set; }
    public bool IsVerified { get; set; }
    public string SslStatus { get; set; } = "Pending";
    public string VerificationToken { get; set; } = string.Empty;
    public string VerificationMethod { get; set; } = "HttpChallenge";
    public DateTime? VerifiedAt { get; set; }
}

public sealed class TenantSetting : TenantEntity
{
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}

public sealed class TenantTheme : TenantEntity
{
    public string? LogoUrl { get; set; }
    public string? FaviconUrl { get; set; }
    public string PrimaryColor { get; set; } = "#7B263A";
    public string SecondaryColor { get; set; } = "#F5E9E3";
    public string? HeadingFont { get; set; }
    public string? BodyFont { get; set; }
    public string? SeoTitle { get; set; }
    public string? SeoDescription { get; set; }
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    public string? SocialLinksJson { get; set; }
}
