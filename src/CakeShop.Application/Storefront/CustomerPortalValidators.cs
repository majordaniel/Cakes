using FluentValidation;

namespace CakeShop.Application.Storefront;

public sealed class CustomerProfileUpdateValidator : AbstractValidator<CustomerProfileUpdateRequest>
{
    public CustomerProfileUpdateValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200);
    }
}

public sealed class CustomerAddressValidator : AbstractValidator<CustomerAddressRequest>
{
    public CustomerAddressValidator()
    {
        RuleFor(x => x.Label).NotEmpty().MaximumLength(80);
        RuleFor(x => x.RecipientName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Phone).NotEmpty().MaximumLength(20);
        RuleFor(x => x.AddressLine).NotEmpty().MaximumLength(500);
        RuleFor(x => x.Locality).MaximumLength(120);
        RuleFor(x => x.City).NotEmpty().MaximumLength(120);
        RuleFor(x => x.State).MaximumLength(120);
        RuleFor(x => x.PostalCode).MaximumLength(24);
        RuleFor(x => x.DeliveryInstructions).MaximumLength(500);
    }
}

public sealed class CustomerSpecialDateValidator : AbstractValidator<CustomerSpecialDateRequest>
{
    public CustomerSpecialDateValidator()
    {
        RuleFor(x => x.Label).NotEmpty().MaximumLength(100);
        RuleFor(x => x.ReminderDaysBefore).InclusiveBetween(0, 90);
    }
}

public sealed class CustomerReviewValidator : AbstractValidator<CustomerReviewRequest>
{
    public CustomerReviewValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.Rating).InclusiveBetween(1, 5);
        RuleFor(x => x.Title).MaximumLength(160);
        RuleFor(x => x.Comment).NotEmpty().MaximumLength(4000);
    }
}

public sealed class CustomerIssueReportValidator : AbstractValidator<CustomerIssueReportRequest>
{
    public CustomerIssueReportValidator()
    {
        RuleFor(x => x.Type).Must(x => x is "Wrong" or "Damaged" or "Late" or "Other");
        RuleFor(x => x.Description).NotEmpty().MaximumLength(3000);
        RuleFor(x => x.Photos).Must(x => x is null || x.Count <= 8).WithMessage("At most 8 photos may be attached.");
        RuleForEach(x => x.Photos).MaximumLength(1000);
    }
}

public sealed class CustomerSupportTicketValidator : AbstractValidator<CustomerSupportTicketRequest>
{
    public CustomerSupportTicketValidator()
    {
        RuleFor(x => x.Subject).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Message).NotEmpty().MaximumLength(8000);
    }
}

public sealed class CustomerSupportMessageValidator : AbstractValidator<CustomerSupportMessageRequest>
{
    public CustomerSupportMessageValidator() => RuleFor(x => x.Message).NotEmpty().MaximumLength(8000);
}
