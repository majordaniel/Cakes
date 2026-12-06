namespace CakeShop.Domain.Common;

public interface ITenantEntity
{
    Guid TenantId { get; set; }
}
