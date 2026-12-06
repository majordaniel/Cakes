using CakeShop.Domain.Common;
using CakeShop.Domain.Enums;

namespace CakeShop.Domain.Entities;

public sealed class OptionGroup : TenantEntity
{
    public Guid ProductId { get; set; }
    public OptionGroupKind Kind { get; set; }
    public string Name { get; set; } = string.Empty;
    public OptionSelectionType SelectionType { get; set; }
    public OptionDisplayStyle DisplayStyle { get; set; }
    public bool IsRequired { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class OptionValue : TenantEntity
{
    public Guid OptionGroupId { get; set; }
    public string Label { get; set; } = string.Empty;
    public string? ColourHex { get; set; }
    public string? SwatchImageUrl { get; set; }
    public decimal? PriceDelta { get; set; }
    public decimal? AbsolutePrice { get; set; }
    public int ProductionUnitsDelta { get; set; }
    public Guid? ProductImageId { get; set; }
    public int SortOrder { get; set; }
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class OptionValueBranch : TenantEntity, IBranchScoped
{
    public Guid OptionValueId { get; set; }
    public Guid BranchId { get; set; }
}

public sealed class AddOn : TenantEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class ProductAddOn : TenantEntity
{
    public Guid ProductId { get; set; }
    public Guid AddOnId { get; set; }
    public decimal? PriceOverride { get; set; }
    public bool IsAvailable { get; set; } = true;
    public int SortOrder { get; set; }
}

public sealed class BranchProduct : TenantEntity, IBranchScoped
{
    public Guid BranchId { get; set; }
    public Guid ProductId { get; set; }
    public bool IsAvailable { get; set; }
    public decimal? PriceOverride { get; set; }
}
