using FluentValidation;

namespace CakeShop.Application.Storefront;

public sealed class LogisticsOrdersQueryValidator : AbstractValidator<LogisticsOrdersQuery>
{
    public LogisticsOrdersQueryValidator()
    {
        RuleFor(x => x.Page).InclusiveBetween(1, 100000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
        RuleFor(x => x.FulfilmentType).Must(x => x is null || x.Equals("pickup", StringComparison.OrdinalIgnoreCase) ||
            x.Equals("delivery", StringComparison.OrdinalIgnoreCase));
    }
}

public sealed class DeliveryAssignmentValidator : AbstractValidator<DeliveryAssignmentRequest>
{
    public DeliveryAssignmentValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.RiderUserId).NotEmpty();
    }
}

public sealed class DeliveryBatchAssignmentValidator : AbstractValidator<DeliveryBatchAssignmentRequest>
{
    public DeliveryBatchAssignmentValidator()
    {
        RuleFor(x => x.BranchId).NotEmpty();
        RuleFor(x => x.ZoneId).NotEmpty();
        RuleFor(x => x.RiderUserId).NotEmpty();
    }
}

public sealed class DeliveryProofValidator : AbstractValidator<DeliveryProofRequest>
{
    public DeliveryProofValidator()
    {
        RuleFor(x => x).Must(x => !string.IsNullOrWhiteSpace(x.Otp) ^ !string.IsNullOrWhiteSpace(x.PhotoUrl))
            .WithMessage("Provide either the delivery OTP or a photo proof URL.");
        RuleFor(x => x.Otp).MaximumLength(12);
        RuleFor(x => x.PhotoUrl).MaximumLength(2048).Must(x => x is null || x.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase));
    }
}

public sealed class DeliveryFailureValidator : AbstractValidator<DeliveryFailureRequest>
{
    public DeliveryFailureValidator() => RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
}

public sealed class DeliveryRescheduleValidator : AbstractValidator<DeliveryRescheduleRequest>
{
    public DeliveryRescheduleValidator()
    {
        RuleFor(x => x.EtaAtUtc).Must(x => x.Kind == DateTimeKind.Utc).WithMessage("ETA must be expressed as a UTC timestamp.");
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
    }
}
