using FluentValidation;

namespace CakeShop.Application.BusinessSetup;

public sealed class BranchRequestValidator : AbstractValidator<BranchRequest>
{
    public BranchRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(40).Matches("^[A-Za-z0-9][A-Za-z0-9_-]*$");
        RuleFor(x => x.Address).MaximumLength(500);
        RuleFor(x => x.Latitude).InclusiveBetween(-90m, 90m).When(x => x.Latitude.HasValue);
        RuleFor(x => x.Longitude).InclusiveBetween(-180m, 180m).When(x => x.Longitude.HasValue);
        RuleFor(x => x.Email).EmailAddress().MaximumLength(320).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x).Must(x => x.AcceptsPickup || x.AcceptsDelivery).WithMessage("A branch must support pickup, delivery, or both.");
    }
}

public sealed class OpeningHoursRequestValidator : AbstractValidator<OpeningHoursRequest>
{
    public OpeningHoursRequestValidator()
    {
        RuleFor(x => x.DayOfWeek).IsInEnum();
        RuleFor(x => x).Must(x => x.IsClosed || (x.OpensAt.HasValue && x.ClosesAt.HasValue && x.OpensAt < x.ClosesAt))
            .WithMessage("Open days need an opening and closing time in increasing order.");
    }
}

public sealed class BranchHolidayRequestValidator : AbstractValidator<BranchHolidayRequest>
{
    public BranchHolidayRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.EndsOn).GreaterThanOrEqualTo(x => x.StartsOn);
        RuleFor(x => x.Note).MaximumLength(1000);
    }
}

public sealed class BranchCapacityRequestValidator : AbstractValidator<BranchCapacityRequest>
{
    public BranchCapacityRequestValidator()
    {
        RuleFor(x => x).Must(x => x.CapacityDate.HasValue ^ x.DefaultDayOfWeek.HasValue)
            .WithMessage("Set either a specific date or a weekday default.");
        RuleFor(x => x.DefaultDayOfWeek).IsInEnum().When(x => x.DefaultDayOfWeek.HasValue);
        RuleFor(x => x.CapacityUnits).GreaterThanOrEqualTo(0);
    }
}

public sealed class TimeSlotRequestValidator : AbstractValidator<TimeSlotRequest>
{
    public TimeSlotRequestValidator()
    {
        RuleFor(x => x.DayOfWeek).IsInEnum().When(x => x.DayOfWeek.HasValue);
        RuleFor(x => x.EndsAt).Must((request, end) => end > request.StartsAt).WithMessage("The end time must be after the start time.");
        RuleFor(x => x.MaxOrders).GreaterThan(0);
    }
}

public sealed class DeliveryZoneRequestValidator : AbstractValidator<DeliveryZoneRequest>
{
    public DeliveryZoneRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(40).Matches("^[A-Za-z0-9][A-Za-z0-9_-]*$");
        RuleFor(x => x.Fee).GreaterThanOrEqualTo(0);
        RuleFor(x => x.FreeAbove).GreaterThanOrEqualTo(0).When(x => x.FreeAbove.HasValue);
        RuleFor(x => x.MinOrder).GreaterThanOrEqualTo(0).When(x => x.MinOrder.HasValue);
        RuleFor(x => x.AreasJson).Must(BeValidJson).When(x => !string.IsNullOrWhiteSpace(x.AreasJson)).WithMessage("Areas must be valid JSON.");
    }
    private static bool BeValidJson(string? json)
    {
        try { System.Text.Json.JsonDocument.Parse(json!); return true; }
        catch (System.Text.Json.JsonException) { return false; }
    }
}

public sealed class BrandRequestValidator : AbstractValidator<BrandRequest>
{
    public BrandRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Slug).NotEmpty().MaximumLength(180).Matches("^[a-z0-9]+(?:-[a-z0-9]+)*$");
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.LogoUrl).MaximumLength(2048);
    }
}
