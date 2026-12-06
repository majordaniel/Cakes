using FluentValidation;

namespace CakeShop.Application.Finance;

public sealed class ExpenseCategoryRequestValidator : AbstractValidator<ExpenseCategoryRequest>
{
    public ExpenseCategoryRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(40).Matches("^[A-Za-z0-9][A-Za-z0-9_-]*$");
        RuleFor(x => x.Description).MaximumLength(500);
    }
}

public sealed class ExpenseRequestValidator : AbstractValidator<ExpenseRequest>
{
    public ExpenseRequestValidator()
    {
        RuleFor(x => x.BranchId).NotEmpty();
        RuleFor(x => x.ExpenseCategoryId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0).PrecisionScale(18, 2, true);
        RuleFor(x => x.Vendor).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.PaidFrom).Must(x => x is "Cash" or "Bank").WithMessage("PaidFrom must be Cash or Bank.");
    }
}

public sealed class ExpenseApprovalLimitValidator : AbstractValidator<ExpenseApprovalLimitRequest>
{
    public ExpenseApprovalLimitValidator() => RuleFor(x => x.Amount).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, true);
}

public sealed class CashUpRequestValidator : AbstractValidator<CashUpRequest>
{
    public CashUpRequestValidator()
    {
        RuleFor(x => x.BranchId).NotEmpty();
        RuleFor(x => x.CountedAmount).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, true);
    }
}

public sealed class CashUpVarianceThresholdValidator : AbstractValidator<CashUpVarianceThresholdRequest>
{
    public CashUpVarianceThresholdValidator() => RuleFor(x => x.Amount).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, true);
}
