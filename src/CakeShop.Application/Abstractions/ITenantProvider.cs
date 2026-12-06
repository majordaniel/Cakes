namespace CakeShop.Application.Abstractions;

public interface ITenantProvider
{
    Guid? TenantId { get; }
    string? Host { get; }
    bool IsPlatformContext { get; }
    bool IsCustomerHubContext { get; }
}
