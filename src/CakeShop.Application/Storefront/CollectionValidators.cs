using CakeShop.Domain.Enums;
using FluentValidation;

namespace CakeShop.Application.Storefront;

public sealed class CollectionQueueQueryValidator : AbstractValidator<CollectionQueueQuery>
{
    public CollectionQueueQueryValidator()
    {
        RuleFor(x => x.Page).InclusiveBetween(1, 100000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}

public sealed class CollectionCheckValidator : AbstractValidator<CollectionCheckRequest>
{
    public CollectionCheckValidator()
    {
        RuleFor(x => x.CheckedItems).NotNull();
        RuleFor(x => x.Reason).MaximumLength(1000);
        RuleFor(x => x.Reason).NotEmpty().When(x => !x.Passed);
        RuleFor(x => x.FailureDisposition).Must(x => x is ProductionStatus.OnHold or ProductionStatus.Remake)
            .When(x => !x.Passed).WithMessage("A failed collection check must return tickets as OnHold or Remake.");
        RuleFor(x => x.FailureDisposition).Null().When(x => x.Passed);
    }
}

public sealed class PickupReleaseValidator : AbstractValidator<PickupReleaseRequest>
{
    public PickupReleaseValidator()
    {
        RuleFor(x => x.VerificationValue).NotEmpty().MaximumLength(80);
    }
}
