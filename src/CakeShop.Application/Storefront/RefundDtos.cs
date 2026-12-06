namespace CakeShop.Application.Storefront;

public sealed record RefundRequest(Guid OrderId, Guid? PaymentId, decimal Amount, string Reason,
    string Destination, string IdempotencyKey);
public sealed record RefundDecisionRequest(string? Note);
public sealed record RefundExecutionRequest(string Method, string? Reference = null);
public sealed record RefundThresholdRequest(decimal Amount);
public sealed record RefundThresholdResponse(decimal Amount);
public sealed record RefundResponse(Guid Id, Guid OrderId, Guid? PaymentId, decimal Amount, string Currency,
    string Reason, string Destination, string Status, Guid? RequestedByUserId, Guid? ApprovedByUserId,
    DateTime CreatedAt, DateTime? ApprovedAtUtc, DateTime? ProcessedAtUtc, string? ExecutionMethod,
    string? ExecutionReference, string? FailureReason, string? ReviewNote);
public sealed record RefundPage(IReadOnlyList<RefundResponse> Items, int Page, int PageSize, int TotalCount, int TotalPages);

public sealed class RefundOperationResult<T> where T : class
{
    private RefundOperationResult(T? value, string? errorCode, string? errorMessage)
    { Value = value; ErrorCode = errorCode; ErrorMessage = errorMessage; }
    public T? Value { get; }
    public string? ErrorCode { get; }
    public string? ErrorMessage { get; }
    public bool IsSuccess => Value is not null && ErrorCode is null;
    public static RefundOperationResult<T> Success(T value) => new(value, null, null);
    public static RefundOperationResult<T> Failure(string code, string message) => new(null, code, message);
}
