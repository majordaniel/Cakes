namespace CakeShop.Application.Store;

public sealed record StoreConfigDto(
    Guid TenantId,
    string TenantName,
    string Currency,
    string TimeZone,
    StoreThemeDto Theme,
    IReadOnlyDictionary<string, string> Settings);

public sealed record StoreThemeDto(
    string? LogoUrl,
    string? FaviconUrl,
    string PrimaryColor,
    string SecondaryColor,
    string? HeadingFont,
    string? BodyFont,
    string? SeoTitle,
    string? SeoDescription,
    string? ContactEmail,
    string? ContactPhone,
    string? SocialLinksJson);
