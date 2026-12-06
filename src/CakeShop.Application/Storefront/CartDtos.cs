namespace CakeShop.Application.Storefront;

public sealed record CartItemRequest(Guid BranchId, string FulfilmentType, Guid? DeliveryZoneId, string? DeliveryAddress,
    Guid ProductId, IReadOnlyList<Guid> OptionValueIds, IReadOnlyList<Guid> AddOnIds,
    string? MessageOnCake, string? ReferenceImageUrl, int Quantity);
public sealed record CartItemUpdateRequest(IReadOnlyList<Guid> OptionValueIds, IReadOnlyList<Guid> AddOnIds,
    string? MessageOnCake, string? ReferenceImageUrl, int Quantity);
public sealed record CartContextRequest(Guid BranchId, string FulfilmentType, Guid? DeliveryZoneId, string? DeliveryAddress);
public sealed record CartMergeRequest(string? KeepCart = null);
public sealed record CartResponse(Guid Id, Guid BranchId, string FulfilmentType, Guid? DeliveryZoneId, string? DeliveryAddress,
    IReadOnlyList<CartItemResponse> Items, decimal Subtotal, IReadOnlyList<CartNotice> Notices,
    string? CouponCode = null, decimal DiscountTotal = 0m, bool FreeDelivery = false, string? CouponBannerText = null);
public sealed record CartItemResponse(Guid Id, Guid ProductId, string Name, string Slug, IReadOnlyList<Guid> OptionValueIds,
    IReadOnlyList<Guid> AddOnIds, string? MessageOnCake, string? ReferenceImageUrl, int Quantity, decimal UnitPrice,
    decimal LineTotal, bool IsAvailable);
public sealed record CartNotice(string Code, string Message, Guid? CartItemId = null, decimal? PreviousPrice = null, decimal? CurrentPrice = null);
public sealed record CartConflictResponse(string Code, string Message, IReadOnlyList<string> Choices,
    CartResponse VisitorCart, CartResponse CustomerCart);
public sealed record CartOperationResult<T>(T? Value, string? ErrorCode = null, string? ErrorMessage = null,
    CartConflictResponse? Conflict = null)
    where T : class
{
    public bool IsSuccess => Value is not null && ErrorCode is null && Conflict is null;
    public static CartOperationResult<T> Success(T value) => new(value);
    public static CartOperationResult<T> Failure(string code, string message) => new(null, code, message);
}
