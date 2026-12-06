namespace CakeShop.Application.Promotions;

public sealed record CouponScopeInput(string Type, Guid Id);
public sealed record CouponRequest(string Code, string Name, string Type, decimal Value, decimal? MaximumDiscount,
    decimal MinimumOrder, DateTime StartsAtUtc, DateTime EndsAtUtc, int? GlobalUsageLimit, int? PerCustomerUsageLimit,
    bool IsActive, bool IsAutoApply, string? BannerText, IReadOnlyList<CouponScopeInput> Scopes);
public sealed record CouponResponse(Guid Id, string Code, string Name, string Type, decimal Value, decimal? MaximumDiscount,
    decimal MinimumOrder, DateTime StartsAtUtc, DateTime EndsAtUtc, int? GlobalUsageLimit, int? PerCustomerUsageLimit,
    int UsageCount, bool IsActive, bool IsAutoApply, string? BannerText, IReadOnlyList<CouponScopeInput> Scopes,
    decimal Sales, decimal EstimatedSalesUplift, decimal DiscountIssued);
public sealed record CouponValidationResponse(bool IsValid, string? Code, string? Message, decimal DiscountAmount,
    bool FreeDelivery, string? CouponName = null, string? BannerText = null);
public sealed record CouponPage(IReadOnlyList<CouponResponse> Items, int Page, int PageSize, long Total);
public sealed record CouponCartLine(Guid ProductId, decimal LineTotal);
public sealed record ApplyCouponRequest(string Code);
