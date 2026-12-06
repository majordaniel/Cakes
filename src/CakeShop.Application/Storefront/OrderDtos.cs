namespace CakeShop.Application.Storefront;

public sealed record CheckoutRequest(DateOnly RequestedDate, Guid TimeSlotId, string? RecipientName = null,
    string? RecipientPhone = null, string? GiftMessage = null, string? Notes = null);

public sealed record OrderCreationResponse(Guid Id, string OrderNumber, string Status, string PaymentStatus,
    Guid BranchId, string FulfilmentType, Guid? DeliveryZoneId, DateOnly RequestedDate, Guid TimeSlotId,
    decimal Subtotal, decimal DiscountTotal, decimal DeliveryFee, decimal TaxTotal, decimal GrandTotal,
    decimal AmountPaid, decimal BalanceDue, DateTime? PaymentExpiresAtUtc, IReadOnlyList<OrderItemSnapshotResponse> Items,
    decimal MinimumDepositAmount = 0m);

public sealed record OrderItemSnapshotResponse(Guid Id, Guid ProductId, string ProductName, int Quantity,
    decimal UnitPrice, decimal LineTotal, string? MessageOnCake, IReadOnlyList<OrderOptionSnapshotResponse> Options,
    IReadOnlyList<OrderAddOnSnapshotResponse> AddOns);
public sealed record OrderOptionSnapshotResponse(string GroupName, string ValueName, string Kind, decimal PriceAdjustment);
public sealed record OrderAddOnSnapshotResponse(string Name, decimal UnitPrice);

public sealed record OrderServiceResult<T>(T? Value, string? ErrorCode = null, string? ErrorMessage = null)
    where T : class
{
    public bool IsSuccess => Value is not null && ErrorCode is null;
    public static OrderServiceResult<T> Success(T value) => new(value);
    public static OrderServiceResult<T> Failure(string code, string message) => new(null, code, message);
}
