using CakeShop.Application.Catalog;

namespace CakeShop.UnitTests.Catalog;

public sealed class CatalogValidatorTests
{
    [Fact]
    public void CategorySlugAndSortOrderAreValidated()
    {
        var validator = new CategoryRequestValidator();
        Assert.False(validator.Validate(new CategoryRequest(null, "Cakes", "Cakes & More", -1, true, null, null)).IsValid);
        Assert.True(validator.Validate(new CategoryRequest(null, "Cakes", "cakes-and-more", 0, true, "Cakes", null)).IsValid);
    }

    [Fact]
    public void ProductMustHaveAtLeastOneCategoryAndValidPriceAndMessageOptions()
    {
        var validator = new ProductRequestValidator();
        var emptyCategories = MakeProduct([]);
        var negativePrice = MakeProduct([Guid.NewGuid()]) with { BasePrice = -0.01m };
        var invalidMessage = MakeProduct([Guid.NewGuid()]) with { AllowCustomMessage = false, MaxMessageLength = 100 };
        var valid = MakeProduct([Guid.NewGuid(), Guid.NewGuid()]);

        Assert.False(validator.Validate(emptyCategories).IsValid);
        Assert.False(validator.Validate(negativePrice).IsValid);
        Assert.False(validator.Validate(invalidMessage).IsValid);
        Assert.True(validator.Validate(valid).IsValid);
    }

    [Fact]
    public void DuplicateCategoryIdsAreRejectedForProductsAndBulkMapping()
    {
        var id = Guid.NewGuid();
        Assert.False(new ProductRequestValidator().Validate(MakeProduct([id, id])).IsValid);
        Assert.False(new BulkCategoryMappingRequestValidator().Validate(new BulkCategoryMappingRequest([id, id])).IsValid);
        Assert.False(new ReorderCategoriesRequestValidator().Validate(new ReorderCategoriesRequest(null, [id, id])).IsValid);
    }

    private static ProductRequest MakeProduct(IReadOnlyList<Guid> categories) => new(categories,
        "Celebration Cake", "celebration-cake", "A cake", "Description", 20000m, null, 24, 1,
        true, false, true, 200, true, null, null, null, null);
}
