using FluentValidation;

namespace CakeShop.Application.Storefront;

public sealed class CustomerOrderActionRequestValidator : AbstractValidator<CustomerOrderActionRequest>
{
    public CustomerOrderActionRequestValidator() => RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
}

public sealed class CustomerOrderChangeRequestValidator : AbstractValidator<CustomerOrderChangeRequest>
{
    public CustomerOrderChangeRequestValidator() => RuleFor(x => x.Details).NotEmpty().MaximumLength(3000);
}

public sealed class CustomerOrderRequestDecisionValidator : AbstractValidator<CustomerOrderRequestDecision>
{
    public CustomerOrderRequestDecisionValidator()
    {
        RuleFor(x => x.Decision).Must(x => x.Equals("Approve", StringComparison.OrdinalIgnoreCase) || x.Equals("Reject", StringComparison.OrdinalIgnoreCase));
        RuleFor(x => x.Note).MaximumLength(1000);
    }
}

public sealed class TenantCancellationSettingsRequestValidator : AbstractValidator<TenantCancellationSettingsRequest>
{
    public TenantCancellationSettingsRequestValidator()
    {
        RuleFor(x => x.CancellationCutoffHours).InclusiveBetween(0, 720);
        RuleFor(x => x.RefundPolicy).Must(x => x is "Full" or "FeePercentage" or "DepositNonRefundable" or "StoreCreditOnly");
        RuleFor(x => x.CancellationFeePercentage).InclusiveBetween(0m, 100m);
    }
}
