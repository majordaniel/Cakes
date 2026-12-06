namespace CakeShop.Application.Storefront;

public sealed record InitiatePaymentRequest(Guid OrderId, string Provider, decimal? Amount = null, string? CustomerEmail = null);
public sealed record PaymentInitiationResponse(Guid PaymentId, string Reference, string Provider, decimal Amount,
    string Currency, string Status, string? PaymentUrl, string? AccessCode, DateTime? ExpiresAtUtc);
public sealed record BankTransferInstructions(Guid OrderId, string OrderNumber, decimal AmountDue,
    decimal MinimumPayment, string Currency, IReadOnlyList<BankAccountInfo> Accounts);
public sealed record BankAccountInfo(Guid Id, string BankName, string AccountName, string AccountNumber,
    string? BankCode, string Currency, string? Instructions);
public sealed record BankTransferProofRequest(Guid OrderId, decimal Amount, string? Reference);
public sealed record BankAccountRequest(string BankName, string AccountName, string AccountNumber,
    string? BankCode, string Currency, string? Instructions, int SortOrder, bool IsActive);
public sealed record BankAccountResponse(Guid Id, string BankName, string AccountName, string AccountNumber,
    string? BankCode, string Currency, string? Instructions, int SortOrder, bool IsActive);
public sealed record PaymentReviewRequest(string? Note);
public sealed record PaymentSettingsResponse(decimal? DefaultDepositPercent);
public sealed record PaymentSettingsRequest(decimal? DefaultDepositPercent);
public sealed record CustomerPayRequest(string Method, string? Provider = null, decimal? Amount = null);
public sealed record CustomerPayResponse(string Method, PaymentInitiationResponse? Gateway,
    PaymentResponse? Payment, BankTransferInstructions? BankTransfer, WalletBalanceResponse? Wallet);
public sealed record WalletBalanceResponse(Guid CustomerId, decimal Balance, string Currency, bool Enabled);
public sealed record WalletSettingsResponse(bool Enabled);
public sealed record WalletTransactionResponse(Guid Id, string Type, string Reason, decimal Amount,
    decimal BalanceAfter, string Reference, Guid? OrderId, DateTime CreatedAtUtc);
public sealed record WalletTopUpRequest(string Provider, decimal Amount);
public sealed record WalletTopUpResponse(PaymentInitiationResponse Payment);
public sealed record GoodwillWalletCreditRequest(decimal Amount, string Reason);
public sealed record CustomerTransactionQuery(string? Type, string? Status, DateTime? FromUtc,
    DateTime? ToUtc, Guid? OrderId, int Page = 1, int PageSize = 20);
public sealed record CustomerTransactionListResponse(IReadOnlyList<CustomerTransactionResponse> Items,
    int Page, int PageSize, int TotalCount, int TotalPages);
public sealed record CustomerTransactionResponse(Guid Id, string Type, string Status, string Reference,
    decimal Amount, string Currency, DateTime AtUtc, Guid? OrderId, string? OrderNumber, string Description);
public sealed record CustomerTransactionDetailResponse(CustomerTransactionResponse Transaction,
    string? PaymentMethod, string? Provider, string? ProofUrl, string? ReceiptNumber);
public sealed record PaymentResponse(Guid Id, Guid? OrderId, decimal Amount, string Currency, string Method,
    string Provider, string Reference, string Status, string? ProofUrl, DateTime InitiatedAtUtc, DateTime? ConfirmedAtUtc);
public sealed record PaymentReceiptResponse(string ReceiptNumber, string OrderNumber, string CustomerName,
    decimal Amount, string Currency, string Method, string Reference, DateTime IssuedAtUtc);
public sealed record PaymentOperationResult<T>(T? Value, string? ErrorCode = null, string? ErrorMessage = null)
    where T : class
{
    public bool IsSuccess => Value is not null && ErrorCode is null;
    public static PaymentOperationResult<T> Success(T value) => new(value);
    public static PaymentOperationResult<T> Failure(string code, string message) => new(null, code, message);
}
