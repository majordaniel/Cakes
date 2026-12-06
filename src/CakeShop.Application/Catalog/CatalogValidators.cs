using FluentValidation;

namespace CakeShop.Application.Catalog;

public sealed class CategoryRequestValidator : AbstractValidator<CategoryRequest>
{
    public CategoryRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Slug).NotEmpty().MaximumLength(180).Matches("^[a-z0-9]+(?:-[a-z0-9]+)*$");
        RuleFor(x => x.SortOrder).GreaterThanOrEqualTo(0);
        RuleFor(x => x.SeoTitle).MaximumLength(180);
        RuleFor(x => x.SeoDescription).MaximumLength(320);
    }
}

public sealed class ReorderCategoriesRequestValidator : AbstractValidator<ReorderCategoriesRequest>
{
    public ReorderCategoriesRequestValidator()
    {
        RuleFor(x => x.CategoryIds).Cascade(CascadeMode.Stop).NotNull().NotEmpty().Must(ids => ids.Distinct().Count() == ids.Count)
            .WithMessage("Category ids must be unique.");
    }
}

public sealed class ProductRequestValidator : AbstractValidator<ProductRequest>
{
    public ProductRequestValidator()
    {
        RuleFor(x => x.CategoryIds).Cascade(CascadeMode.Stop).NotNull().NotEmpty().Must(ids => ids.Distinct().Count() == ids.Count)
            .WithMessage("Choose one or more unique categories.");
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Slug).NotEmpty().MaximumLength(200).Matches("^[a-z0-9]+(?:-[a-z0-9]+)*$");
        RuleFor(x => x.ShortDescription).MaximumLength(500);
        RuleFor(x => x.BasePrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MinimumDepositPercent).InclusiveBetween(0, 100).When(x => x.MinimumDepositPercent.HasValue);
        RuleFor(x => x.Sku).MaximumLength(80);
        RuleFor(x => x.LeadTimeHours).GreaterThanOrEqualTo(0);
        RuleFor(x => x.ProductionUnits).GreaterThan(0);
        RuleFor(x => x.MaxMessageLength).InclusiveBetween(0, 2000);
        RuleFor(x => x.AllergenInfo).MaximumLength(2000);
        RuleFor(x => x.SeoTitle).MaximumLength(180);
        RuleFor(x => x.SeoDescription).MaximumLength(320);
        RuleFor(x => x).Must(product => product.AllowCustomMessage || product.MaxMessageLength == 0)
            .WithMessage("MaxMessageLength must be zero when custom messages are disabled.");
    }
}

public sealed class BulkCategoryMappingRequestValidator : AbstractValidator<BulkCategoryMappingRequest>
{
    public BulkCategoryMappingRequestValidator()
    {
        RuleFor(x => x.ProductIds).Cascade(CascadeMode.Stop).NotNull().NotEmpty().Must(ids => ids.Distinct().Count() == ids.Count)
            .WithMessage("Product ids must be unique.");
    }
}

public sealed class UpdateProductCategoriesRequestValidator : AbstractValidator<UpdateProductCategoriesRequest>
{
    public UpdateProductCategoriesRequestValidator()
    {
        RuleFor(x => x.CategoryIds).Cascade(CascadeMode.Stop).NotNull().NotEmpty().Must(ids => ids.Distinct().Count() == ids.Count)
            .WithMessage("A product needs one or more unique categories.");
    }
}
