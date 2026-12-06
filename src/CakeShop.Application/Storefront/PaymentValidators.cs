using FluentValidation;

namespace CakeShop.Application.Storefront;

public sealed class CustomerPayRequestValidator : AbstractValidator<CustomerPayRequest>
{
    public CustomerPayRequestValidator()
    {
        RuleFor(x => x.Method).Must(x => string.Equals(x, "Gateway", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(x, "BankTransfer", StringComparison.OrdinalIgnoreCase) || string.Equals(x, "Wallet", StringComparison.OrdinalIgnoreCase));
        RuleFor(x => x.Provider).Must(x => string.IsNullOrWhiteSpace(x) || string.Equals(x, "paystack", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(x, "flutterwave", StringComparison.OrdinalIgnoreCase)).When(x => string.Equals(x.Method, "Gateway", StringComparison.OrdinalIgnoreCase));
        RuleFor(x => x.Provider).NotEmpty().When(x => string.Equals(x.Method, "Gateway", StringComparison.OrdinalIgnoreCase));
        RuleFor(x => x.Amount).GreaterThan(0m).When(x => x.Amount.HasValue);
    }
}

public sealed class WalletTopUpRequestValidator : AbstractValidator<WalletTopUpRequest>
{
    public WalletTopUpRequestValidator()
    {
        RuleFor(x => x.Provider).Must(x => x is not null && (x.Equals("paystack", StringComparison.OrdinalIgnoreCase) ||
            x.Equals("flutterwave", StringComparison.OrdinalIgnoreCase)));
        RuleFor(x => x.Amount).GreaterThan(0m).PrecisionScale(18, 2, true);
    }
}

public sealed class InitiatePaymentRequestValidator : AbstractValidator<InitiatePaymentRequest>
{
    public InitiatePaymentRequestValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Provider).Must(x => x is not null && (x.Equals("paystack", StringComparison.OrdinalIgnoreCase) || x.Equals("flutterwave", StringComparison.OrdinalIgnoreCase)));
        RuleFor(x => x.Amount).GreaterThan(0).When(x => x.Amount.HasValue);
        RuleFor(x => x.CustomerEmail).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.CustomerEmail));
    }
}

public sealed class BankAccountRequestValidator : AbstractValidator<BankAccountRequest>
{
    public BankAccountRequestValidator()
    {
        RuleFor(x => x.BankName).NotEmpty().MaximumLength(160);
        RuleFor(x => x.AccountName).NotEmpty().MaximumLength(160);
        RuleFor(x => x.AccountNumber).NotEmpty().MaximumLength(40).Matches("^[0-9]+$");
        RuleFor(x => x.BankCode).MaximumLength(40);
        RuleFor(x => x.Currency).NotEmpty().Length(3).Matches("^[A-Za-z]{3}$");
        RuleFor(x => x.Instructions).MaximumLength(1000);
        RuleFor(x => x.SortOrder).GreaterThanOrEqualTo(0);
    }
}
