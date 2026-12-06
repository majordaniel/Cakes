using FluentValidation;

namespace CakeShop.Application.Storefront;

public sealed class RefundRequestValidator : AbstractValidator<RefundRequest>
{
    public RefundRequestValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0).PrecisionScale(18, 2, false);
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.Destination).Must(x => x is "OriginalPaymentMethod" or "StoreCredit")
            .WithMessage("Destination must be OriginalPaymentMethod or StoreCredit.");
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(128);
    }
}

public sealed class RefundDecisionRequestValidator : AbstractValidator<RefundDecisionRequest>
{
    public RefundDecisionRequestValidator() => RuleFor(x => x.Note).MaximumLength(1000);
}

public sealed class RefundExecutionRequestValidator : AbstractValidator<RefundExecutionRequest>
{
    public RefundExecutionRequestValidator()
    {
        RuleFor(x => x.Method).Must(x => x is "Gateway" or "BankTransfer" or "Cash" or "StoreCredit")
            .WithMessage("Method must be Gateway, BankTransfer, Cash, or StoreCredit.");
        RuleFor(x => x.Reference).MaximumLength(160);
        RuleFor(x => x).Must(x => x.Method is "Gateway" or "StoreCredit" || !string.IsNullOrWhiteSpace(x.Reference))
            .WithMessage("A reference is required for a manual bank transfer or cash refund.");
    }
}

public sealed class RefundThresholdRequestValidator : AbstractValidator<RefundThresholdRequest>
{
    public RefundThresholdRequestValidator() => RuleFor(x => x.Amount).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, false);
}
