using CakeShop.Application.BusinessSetup;

namespace CakeShop.UnitTests.BusinessSetup;

public sealed class BusinessSetupValidatorTests
{
    [Fact]
    public void BranchRequiresAValidCodeAndAtLeastOneOrderMode()
    {
        var validator = new BranchRequestValidator();
        var invalid = new BranchRequest("", "bad code", null, 91m, null, null, null, true, false, false);
        var valid = new BranchRequest("Ikeja", "IKEJA-1", "Lagos", 6.6m, 3.3m, null, "shop@example.test", true, true, false);

        Assert.False(validator.Validate(invalid).IsValid);
        Assert.True(validator.Validate(valid).IsValid);
    }

    [Fact]
    public void CapacityRequiresExactlyOneScheduleKind()
    {
        var validator = new BranchCapacityRequestValidator();
        Assert.False(validator.Validate(new BranchCapacityRequest(null, null, 10)).IsValid);
        Assert.False(validator.Validate(new BranchCapacityRequest(new DateOnly(2026, 1, 1), DayOfWeek.Monday, 10)).IsValid);
        Assert.True(validator.Validate(new BranchCapacityRequest(null, DayOfWeek.Monday, 10)).IsValid);
    }

    [Fact]
    public void TimeSlotRequiresIncreasingTimesAndPositiveCapacity()
    {
        var validator = new TimeSlotRequestValidator();
        Assert.False(validator.Validate(new TimeSlotRequest(null, new TimeOnly(12, 0), new TimeOnly(12, 0), 0, true)).IsValid);
        Assert.True(validator.Validate(new TimeSlotRequest(DayOfWeek.Monday, new TimeOnly(9, 0), new TimeOnly(10, 0), 4, true)).IsValid);
    }

    [Fact]
    public void DeliveryAreasMustBeValidJsonAndPricesNonNegative()
    {
        var validator = new DeliveryZoneRequestValidator();
        Assert.False(validator.Validate(new DeliveryZoneRequest("Zone", "ZONE", -1m, null, null, "{", true)).IsValid);
        Assert.True(validator.Validate(new DeliveryZoneRequest("Zone", "ZONE", 0m, 100m, 0m, "[\"Ikeja\"]", true)).IsValid);
    }

    [Fact]
    public void BrandSlugUsesLowercaseHyphenatedFormat()
    {
        var validator = new BrandRequestValidator();
        Assert.False(validator.Validate(new BrandRequest(null, "Cakes", "Cake Brand", null, null, true)).IsValid);
        Assert.True(validator.Validate(new BrandRequest(null, "Cakes", "cake-brand", null, null, true)).IsValid);
    }
}
