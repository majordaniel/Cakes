using FluentValidation;

namespace CakeShop.Application.Storefront;

public sealed class AssistedOrderRequestValidator : AbstractValidator<AssistedOrderRequest>
{
    private static readonly string[] Channels = ["Phone", "WhatsApp", "Instagram", "WalkIn"];
    private static readonly string[] FulfilmentTypes = ["pickup", "delivery"];
    private static readonly string[] PaymentMethods = ["Cash", "Pos", "BankTransfer", "Gateway"];

    public AssistedOrderRequestValidator()
    {
        RuleFor(x => x.Customer).NotNull().SetValidator(new AssistedCustomerRequestValidator());
        RuleFor(x => x.BranchId).NotEmpty();
        RuleFor(x => x.FulfilmentType).NotEmpty().Must(x => FulfilmentTypes.Contains(x, StringComparer.OrdinalIgnoreCase));
        RuleFor(x => x.DeliveryZoneId).NotEmpty().When(x => string.Equals(x.FulfilmentType, "delivery", StringComparison.OrdinalIgnoreCase));
        RuleFor(x => x.DeliveryAddress).NotEmpty().MaximumLength(1000).When(x => string.Equals(x.FulfilmentType, "delivery", StringComparison.OrdinalIgnoreCase));
        RuleFor(x => x.RequestedDate).GreaterThanOrEqualTo(DateOnly.FromDateTime(DateTime.UtcNow.Date));
        RuleFor(x => x.TimeSlotId).NotEmpty();
        RuleFor(x => x.Channel).Must(x => Channels.Contains(x, StringComparer.OrdinalIgnoreCase));
        RuleFor(x => x.Items).NotEmpty().Must(items => items is not null && items.Count <= 50);
        RuleForEach(x => x.Items).ChildRules(line =>
        {
            line.RuleFor(x => x.ProductId).NotEmpty();
            line.RuleFor(x => x.Quantity).InclusiveBetween(1, 99);
            line.RuleFor(x => x.OptionValueIds).NotNull();
            line.RuleFor(x => x.AddOnIds).NotNull();
            line.RuleFor(x => x.MessageOnCake).MaximumLength(500);
            line.RuleFor(x => x.DesignNotes).MaximumLength(2000);
            line.RuleFor(x => x.ReferenceImageUrl).MaximumLength(2048);
        });
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.Payment!.Method).Must(method => PaymentMethods.Contains(method, StringComparer.OrdinalIgnoreCase))
            .When(x => x.Payment is not null);
        RuleFor(x => x.Payment!.Amount).GreaterThan(0).When(x => x.Payment?.Amount is not null);
        RuleFor(x => x.Payment!.Reference).MaximumLength(160).When(x => x.Payment is not null);
    }
}

public sealed class AdminOrderQueryValidator : AbstractValidator<AdminOrderQuery>
{
    public AdminOrderQueryValidator()
    {
        RuleFor(x => x.Status).Must(value => string.IsNullOrWhiteSpace(value) || Enum.TryParse<CakeShop.Domain.Enums.OrderStatus>(value, true, out _));
        RuleFor(x => x).Must(x => !x.From.HasValue || !x.To.HasValue || x.From.Value <= x.To.Value);
        RuleFor(x => x.Page).GreaterThan(0);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Channel).Must(value => string.IsNullOrWhiteSpace(value) || new[] { "Web", "Phone", "WhatsApp", "Instagram", "WalkIn" }.Contains(value, StringComparer.OrdinalIgnoreCase));
        RuleFor(x => x.FulfilmentType).Must(value => string.IsNullOrWhiteSpace(value) || new[] { "pickup", "delivery" }.Contains(value, StringComparer.OrdinalIgnoreCase));
    }
}

public sealed class AssistedCustomerRequestValidator : AbstractValidator<AssistedCustomerRequest>
{
    public AssistedCustomerRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Phone).MaximumLength(40);
        RuleFor(x => x.Email).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email)).MaximumLength(254);
        RuleFor(x => x).Must(x => x.CustomerId.HasValue || !string.IsNullOrWhiteSpace(x.Phone) || !string.IsNullOrWhiteSpace(x.Email))
            .WithMessage("An existing customer ID, phone number, or email is required.");
    }
}

public sealed class TransitionOrderRequestValidator : AbstractValidator<TransitionOrderRequest>
{
    public TransitionOrderRequestValidator() => RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
}

public sealed class AddOrderNoteRequestValidator : AbstractValidator<AddOrderNoteRequest>
{
    public AddOrderNoteRequestValidator() => RuleFor(x => x.Body).NotEmpty().MaximumLength(2000);
}

public sealed class AddOrderAttachmentRequestValidator : AbstractValidator<AddOrderAttachmentRequest>
{
    public AddOrderAttachmentRequestValidator()
    {
        RuleFor(x => x.Url).NotEmpty().MaximumLength(2048);
        RuleFor(x => x.Kind).NotEmpty().MaximumLength(32);
        RuleFor(x => x.FileName).MaximumLength(255);
    }
}

public sealed class EditOrderRequestValidator : AbstractValidator<EditOrderRequest>
{
    public EditOrderRequestValidator()
    {
        RuleFor(x => x.RecipientName).MaximumLength(200);
        RuleFor(x => x.RecipientPhone).MaximumLength(40);
        RuleFor(x => x.DeliveryAddress).MaximumLength(1000);
        RuleFor(x => x.GiftMessage).MaximumLength(500);
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.OverrideReason).NotEmpty().MaximumLength(1000).When(x => x.ManagerOverride);
        RuleForEach(x => x.Items).ChildRules(line =>
        {
            line.RuleFor(x => x.MessageOnCake).MaximumLength(500);
            line.RuleFor(x => x.DesignNotes).MaximumLength(2000);
        });
    }
}

public sealed class ReassignOrderBranchRequestValidator : AbstractValidator<ReassignOrderBranchRequest>
{
    public ReassignOrderBranchRequestValidator()
    {
        RuleFor(x => x.BranchId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
    }
}

public sealed class CancelOrderRequestValidator : AbstractValidator<CancelOrderRequest>
{
    public CancelOrderRequestValidator() => RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
}

public sealed class ReviewRefundRequestValidator : AbstractValidator<ReviewRefundRequest>
{
    public ReviewRefundRequestValidator()
    {
        RuleFor(x => x.Decision).Must(value => value is not null && (value.Equals("paid", StringComparison.OrdinalIgnoreCase) || value.Equals("rejected", StringComparison.OrdinalIgnoreCase)));
        RuleFor(x => x.Note).MaximumLength(1000);
    }
}
