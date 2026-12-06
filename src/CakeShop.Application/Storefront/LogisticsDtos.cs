using CakeShop.Domain.Enums;

namespace CakeShop.Application.Storefront;

public sealed record LogisticsOrdersQuery(Guid? BranchId = null, DateOnly? Date = null, string? FulfilmentType = null,
    int Page = 1, int PageSize = 50);
public sealed record DeliveryAssignmentRequest(Guid OrderId, Guid RiderUserId);
public sealed record DeliveryBatchAssignmentRequest(Guid BranchId, Guid ZoneId, DateOnly Date, Guid RiderUserId);
public sealed record DeliveryRescheduleRequest(DateTime EtaAtUtc, string Reason);
public sealed record DeliveryFailureRequest(string Reason);
public sealed record DeliveryProofRequest(string? Otp, string? PhotoUrl);
public sealed record DeliveryProofPhotoResponse(string PhotoUrl);
public sealed record RiderDto(Guid Id, string FullName, string? Phone, string Email);
public sealed record LogisticsOrderDto(Guid OrderId, string OrderNumber, Guid? DeliveryId, Guid BranchId, string BranchName,
    string FulfilmentType, DateOnly RequestedDate, string OrderStatus, string? DeliveryStatus, Guid? RiderUserId,
    string? CustomerName, string? CustomerPhone, string? DeliveryAddress, DateTime? EtaAtUtc, decimal BalanceDue);
public sealed record LogisticsOrdersPage(IReadOnlyList<LogisticsOrderDto> Items, int Page, int PageSize, long TotalCount);
public sealed record RiderDeliveryItem(Guid DeliveryId, Guid OrderId, string OrderNumber, Guid BranchId, string BranchName,
    string? ZoneName, DeliveryStatus DeliveryStatus, string OrderStatus, DateTime ScheduledAtUtc, DateTime EtaAtUtc,
    string? CustomerName, string? CustomerPhone, string? DeliveryAddress, string? Notes,
    IReadOnlyList<string> Items);
public sealed record RiderDeliveryPage(IReadOnlyList<RiderDeliveryItem> Items, int Page, int PageSize, long TotalCount);
public sealed record DeliveryStatusCheck(Guid OrderId, string OrderNumber, string FulfilmentType, string OrderStatus,
    string? DeliveryStatus, bool PassedCollectionSignOut, string? CustomerName, string? DeliveryAddress,
    DateTime? EtaAtUtc, string? RiderName);
public sealed record DeliveryAssignmentResponse(Guid DeliveryId, Guid OrderId, Guid RiderUserId,
    DeliveryStatus Status, DateTime ScheduledAtUtc, DateTime EtaAtUtc);
public sealed record DeliveryActionResponse(Guid DeliveryId, Guid OrderId, DeliveryStatus DeliveryStatus,
    string OrderStatus, DateTime? EtaAtUtc, DateTime? ChangedAtUtc);
public sealed record DeliveryOperationResult<T>(bool IsSuccess, T? Value, string? ErrorCode, string? ErrorMessage)
{
    public static DeliveryOperationResult<T> Success(T value) => new(true, value, null, null);
    public static DeliveryOperationResult<T> Failure(string code, string message) => new(false, default, code, message);
}
