using FluentValidation;
using CakeShop.Domain.Enums;

namespace CakeShop.Application.Storefront;

public sealed class ProductionTicketQueryValidator : AbstractValidator<ProductionTicketQuery>
{
    public ProductionTicketQueryValidator()
    {
        RuleFor(x => x.Page).InclusiveBetween(1, 100000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}

public sealed class ProductionAssignmentValidator : AbstractValidator<ProductionAssignmentRequest>
{
    public ProductionAssignmentValidator() => RuleFor(x => x).NotNull();
}

public sealed class ProductionStatusValidator : AbstractValidator<ProductionStatusRequest>
{
    public ProductionStatusValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Reason).MaximumLength(1000);
        RuleFor(x => x.Reason).NotEmpty().When(x => x.Status is ProductionStatus.OnHold or ProductionStatus.Remake);
    }
}
