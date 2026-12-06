using CakeShop.Domain.Common;

namespace CakeShop.Domain.Entities;

public sealed class Coupon : TenantEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = "Percentage";
    public decimal Value { get; set; }
    public decimal? MaximumDiscount { get; set; }
    public decimal MinimumOrder { get; set; }
    public DateTime StartsAtUtc { get; set; }
    public DateTime EndsAtUtc { get; set; }
    public int? GlobalUsageLimit { get; set; }
    public int? PerCustomerUsageLimit { get; set; }
    public int GlobalRedemptionCount { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsAutoApply { get; set; }
    public string? BannerText { get; set; }
}

public sealed class CouponScope : TenantEntity
{
    public Guid CouponId { get; set; }
    public string ScopeType { get; set; } = "Product";
    public Guid ScopeId { get; set; }
}

public sealed class CouponRedemption : TenantEntity
{
    public Guid CouponId { get; set; }
    public Guid OrderId { get; set; }
    public Guid? CustomerId { get; set; }
    public string CodeSnapshot { get; set; } = string.Empty;
    public decimal DiscountAmount { get; set; }
    public DateTime RedeemedAtUtc { get; set; } = DateTime.UtcNow;
}
