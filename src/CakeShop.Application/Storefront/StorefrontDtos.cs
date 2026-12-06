using CakeShop.Application.Common;

namespace CakeShop.Application.Storefront;

public sealed record StoreCategory(Guid Id, Guid? ParentCategoryId, string Name, string Slug, int SortOrder,
    string? ImageUrl, IReadOnlyList<StoreCategory> Children);
public sealed record StoreProductQuery(string? Categories = null, decimal? MinPrice = null, decimal? MaxPrice = null,
    string? Sort = null, string? Search = null, int Page = 1, int PageSize = 20, Guid? BranchId = null, Guid? BrandId = null)
{
    public int SafePage => Math.Max(Page, 1);
    public int SafePageSize => Math.Clamp(PageSize, 1, 100);
}
public sealed record StoreProductCard(Guid Id, string Name, string Slug, string? ShortDescription, decimal Price,
    string? PrimaryImageUrl, IReadOnlyList<Guid> CategoryIds, bool IsFeatured);
public sealed record StoreProductDetail(Guid Id, string Name, string Slug, string? ShortDescription, string? Description,
    decimal BasePrice, int LeadTimeHours, bool AllowCustomMessage, int MaxMessageLength, bool AllowReferenceImage,
    string? AllergenInfo, string? SeoTitle, string? SeoDescription, IReadOnlyList<StoreProductImage> Images,
    IReadOnlyList<StoreOptionGroup> OptionGroups, IReadOnlyList<StoreAddOn> AddOns,
    StoreProductReviewSummary? ReviewSummary = null);
public sealed record StoreProductImage(string ThumbUrl, string MediumUrl, string LargeUrl, string? AltText, bool IsPrimary);
public sealed record StoreOptionGroup(Guid Id, string Name, string Kind, string SelectionType, string DisplayStyle,
    bool IsRequired, IReadOnlyList<StoreOptionValue> Values);
public sealed record StoreOptionValue(Guid Id, string Label, string? ColourHex, string? SwatchImageUrl, decimal? PriceDelta,
    decimal? AbsolutePrice, int ProductionUnitsDelta, string? ImageUrl);
public sealed record StoreAddOn(Guid Id, string Name, string? Description, decimal Price);
public sealed record StorePriceQuoteRequest(Guid? BranchId, IReadOnlyList<Guid> OptionValueIds, IReadOnlyList<Guid> AddOnIds);
public sealed record StorePriceQuote(Guid ProductId, Guid? BranchId, decimal BasePrice, decimal OptionsTotal,
    decimal AddOnsTotal, decimal Total, int ProductionUnits);
public sealed record StoreBranchOptionsQuery(string FulfilmentType, string? ProductIds = null, Guid? ZoneId = null,
    decimal? Latitude = null, decimal? Longitude = null, string? Address = null);
public sealed record StoreBranchOption(Guid Id, string Name, string? Address, string? Phone, string? MapUrl,
    IReadOnlyList<StoreOpeningHour> OpeningHours, DateOnly NextAvailableDate);
public sealed record StoreOpeningHour(DayOfWeek DayOfWeek, TimeOnly? OpensAt, TimeOnly? ClosesAt, bool IsClosed);
public sealed record StoreDeliveryQuoteRequest(string Address, string? Locality, Guid? ZoneId,
    IReadOnlyList<Guid> ProductIds, decimal Subtotal = 0m);
public sealed record StoreDeliveryQuote(Guid ZoneId, string ZoneName, decimal Fee, decimal? MinOrder,
    bool MeetsMinimumOrder, IReadOnlyList<StoreBranchOption> EligibleBranches);
