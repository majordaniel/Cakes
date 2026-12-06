using CakeShop.Domain.Enums;

namespace CakeShop.Application.Storefront;

public sealed record CollectionQueueQuery(Guid? BranchId = null, DateOnly? Date = null, int Page = 1, int PageSize = 50);
public sealed record CollectionQueueItem(Guid OrderId, string OrderNumber, string? CustomerName, string? CustomerPhone,
    Guid BranchId, string BranchName, string FulfilmentType, DateOnly RequestedDate, TimeOnly DueTime, int ItemCount,
    decimal BalanceDue, DateTime CreatedAt);
public sealed record CollectionChecklistItem(string Key, string Category, string Label, string ExpectedValue,
    bool IsChecked, bool CanPass);
public sealed record CollectionChecklistResponse(Guid OrderId, string OrderNumber, string? CustomerName,
    IReadOnlyList<CollectionChecklistItem> Items, decimal BalanceDue, bool BalanceCleared);
public sealed record CollectionCheckRequest(bool Passed, IReadOnlyDictionary<string, bool> CheckedItems,
    string? Reason, ProductionStatus? FailureDisposition);
public sealed record CollectionCheckResponse(Guid CollectionRecordId, Guid OrderId, CollectionCheckOutcome Outcome,
    string? Reason, DateTime CheckedAtUtc, OrderStatus OrderStatus);
public sealed record CollectionSlipItem(string ProductName, int Quantity, string Size, string Variety, string Colour,
    string? MessageOnCake, string? DesignNotes, string? Allergens, IReadOnlyList<string> AddOns);
public sealed record CollectionSlipData(Guid PrintLogId, string OrderNumber, string? CustomerName, string? CustomerPhone,
    IReadOnlyList<CollectionSlipItem> Items, string FulfilmentLine, string QrBarcodeValue, decimal GrandTotal,
    decimal AmountPaid, decimal BalanceDue, DateTime PrintedAtUtc);
public sealed record CollectionSignOutResponse(Guid OrderId, string OrderNumber, string PickupCode,
    Guid SignedOutByUserId, DateTime SignedOutAtUtc, OrderStatus Status);
public sealed record PickupReleaseRequest(string VerificationValue);
public sealed record PickupReleaseResponse(Guid OrderId, string OrderNumber, Guid ReleasedByUserId,
    DateTime ReleasedAtUtc, OrderStatus Status);

public sealed record CollectionOperationResult<T>(bool IsSuccess, T? Value, string? ErrorCode, string? ErrorMessage)
{
    public static CollectionOperationResult<T> Success(T value) => new(true, value, null, null);
    public static CollectionOperationResult<T> Failure(string code, string message) => new(false, default, code, message);
}
