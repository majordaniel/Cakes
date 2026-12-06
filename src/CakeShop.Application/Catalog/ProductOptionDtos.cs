using CakeShop.Domain.Enums;

namespace CakeShop.Application.Catalog;

public sealed record ReorderOptionGroupsRequest(IReadOnlyList<Guid> Ids);
public sealed record ReorderOptionValuesRequest(IReadOnlyList<Guid> Ids);

public sealed record OptionGroupRequest(OptionGroupKind Kind, string Name, OptionSelectionType SelectionType,
    OptionDisplayStyle DisplayStyle, bool IsRequired, int SortOrder, bool IsActive);
public sealed record OptionGroupResponse(Guid Id, Guid ProductId, OptionGroupKind Kind, string Name,
    OptionSelectionType SelectionType, OptionDisplayStyle DisplayStyle, bool IsRequired, int SortOrder, bool IsActive);
public sealed record OptionValueRequest(string Label, string? ColourHex, string? SwatchImageUrl,
    decimal? PriceDelta, decimal? AbsolutePrice, int ProductionUnitsDelta, Guid? ProductImageId,
    int SortOrder, bool IsDefault, bool IsActive, IReadOnlyList<Guid> AllowedBranchIds);
public sealed record OptionValueResponse(Guid Id, Guid OptionGroupId, string Label, string? ColourHex,
    string? SwatchImageUrl, decimal? PriceDelta, decimal? AbsolutePrice, int ProductionUnitsDelta,
    Guid? ProductImageId, int SortOrder, bool IsDefault, bool IsActive, IReadOnlyList<Guid> AllowedBranchIds);
public sealed record AddOnRequest(string Name, string? Description, decimal Price, bool IsActive);
public sealed record AddOnResponse(Guid Id, string Name, string? Description, decimal Price, bool IsActive);
public sealed record ProductAddOnRequest(Guid AddOnId, decimal? PriceOverride, bool IsAvailable, int SortOrder);
public sealed record ProductAddOnResponse(Guid Id, Guid ProductId, Guid AddOnId, string AddOnName,
    decimal Price, decimal? PriceOverride, bool IsAvailable, int SortOrder);
public sealed record BranchProductRequest(bool IsAvailable, decimal? PriceOverride);
public sealed record BranchProductResponse(Guid Id, Guid BranchId, Guid ProductId, string ProductName,
    string ProductSlug, decimal BasePrice, decimal? PriceOverride, bool IsAvailable);
public sealed record PricingPreviewRequest(Guid BranchId, IReadOnlyList<Guid> OptionValueIds,
    IReadOnlyList<Guid> AddOnIds);
public sealed record PricingComponent(Guid Id, string Name, decimal Amount);
public sealed record PricingQuote(Guid ProductId, Guid BranchId, decimal BasePrice, decimal OptionTotal,
    decimal AddOnTotal, decimal TotalPrice, int ProductionUnits, IReadOnlyList<PricingComponent> Options,
    IReadOnlyList<PricingComponent> AddOns);
