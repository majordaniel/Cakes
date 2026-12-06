using CakeShop.Domain.Common;

namespace CakeShop.Domain.Entities;

public sealed class Cart : TenantEntity
{
    public Guid? CustomerId { get; set; }
    public string? VisitorTokenHash { get; set; }
    public Guid BranchId { get; set; }
    public string FulfilmentType { get; set; } = "pickup";
    public Guid? DeliveryZoneId { get; set; }
    public string? DeliveryAddress { get; set; }
    public Guid? CouponId { get; set; }
    public string? CouponCode { get; set; }
    public string? CouponBannerText { get; set; }
    public decimal DiscountTotal { get; set; }
    public bool FreeDelivery { get; set; }
    public bool CouponAutoApplySuppressed { get; set; }
    public DateTime? ExpiresAtUtc { get; set; }
}

public sealed class CartItem : TenantEntity
{
    public Guid CartId { get; set; }
    public Guid ProductId { get; set; }
    public string ProductNameSnapshot { get; set; } = string.Empty;
    public string ProductSlugSnapshot { get; set; } = string.Empty;
    public string OptionValueIdsJson { get; set; } = "[]";
    public string AddOnIdsJson { get; set; } = "[]";
    public string? MessageOnCake { get; set; }
    public string? ReferenceImageUrl { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal { get; set; }
    public bool IsAvailable { get; set; } = true;
}
