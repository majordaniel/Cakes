using CakeShop.Domain.Enums;
using FluentValidation;

namespace CakeShop.Application.Catalog;

public sealed class OptionGroupRequestValidator : AbstractValidator<OptionGroupRequest>
{
    public OptionGroupRequestValidator()
    {
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.SelectionType).IsInEnum();
        RuleFor(x => x.DisplayStyle).IsInEnum();
        RuleFor(x => x).Must(x => x.DisplayStyle != OptionDisplayStyle.Swatch || x.Kind == OptionGroupKind.Colour)
            .WithMessage("Swatch display is only valid for colour option groups.");
        RuleFor(x => x.SortOrder).GreaterThanOrEqualTo(0);
    }
}

public sealed class OptionValueRequestValidator : AbstractValidator<OptionValueRequest>
{
    public OptionValueRequestValidator()
    {
        RuleFor(x => x.Label).NotEmpty().MaximumLength(160);
        RuleFor(x => x.ColourHex).Matches("^#[0-9A-Fa-f]{6}$").When(x => !string.IsNullOrWhiteSpace(x.ColourHex));
        RuleFor(x => x.SwatchImageUrl).MaximumLength(2048);
        RuleFor(x => x).Must(x => !(x.PriceDelta.HasValue && x.AbsolutePrice.HasValue))
            .WithMessage("Set either PriceDelta or AbsolutePrice, not both.");
        RuleFor(x => x.PriceDelta).GreaterThanOrEqualTo(0).When(x => x.PriceDelta.HasValue);
        RuleFor(x => x.AbsolutePrice).GreaterThanOrEqualTo(0).When(x => x.AbsolutePrice.HasValue);
        RuleFor(x => x.SortOrder).GreaterThanOrEqualTo(0);
        RuleFor(x => x.AllowedBranchIds).Cascade(CascadeMode.Stop).NotNull()
            .Must(ids => ids.Distinct().Count() == ids.Count).WithMessage("Branch ids must be unique.");
    }
}

public sealed class AddOnRequestValidator : AbstractValidator<AddOnRequest>
{
    public AddOnRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0);
    }
}

public sealed class ProductAddOnRequestValidator : AbstractValidator<ProductAddOnRequest>
{
    public ProductAddOnRequestValidator()
    {
        RuleFor(x => x.AddOnId).NotEmpty();
        RuleFor(x => x.PriceOverride).GreaterThanOrEqualTo(0).When(x => x.PriceOverride.HasValue);
        RuleFor(x => x.SortOrder).GreaterThanOrEqualTo(0);
    }
}

public sealed class BranchProductRequestValidator : AbstractValidator<BranchProductRequest>
{
    public BranchProductRequestValidator() => RuleFor(x => x.PriceOverride).GreaterThanOrEqualTo(0).When(x => x.PriceOverride.HasValue);
}

public sealed class PricingPreviewRequestValidator : AbstractValidator<PricingPreviewRequest>
{
    public PricingPreviewRequestValidator()
    {
        RuleFor(x => x.BranchId).NotEmpty();
        RuleFor(x => x.OptionValueIds).Cascade(CascadeMode.Stop).NotNull()
            .Must(ids => ids.Distinct().Count() == ids.Count).WithMessage("Option value ids must be unique.");
        RuleFor(x => x.AddOnIds).Cascade(CascadeMode.Stop).NotNull()
            .Must(ids => ids.Distinct().Count() == ids.Count).WithMessage("Add-on ids must be unique.");
    }
}
