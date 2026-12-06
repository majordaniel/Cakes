namespace CakeShop.Application.Abstractions;

public sealed record GatewayInitiationRequest(string Reference, decimal Amount, string Currency, string CustomerEmail,
    string CallbackUrl, IReadOnlyDictionary<string, string> Metadata);
public sealed record GatewayInitiationResult(bool IsSuccess, string? PaymentUrl, string? AccessCode,
    string? ProviderReference, string? ErrorCode = null, string? ErrorMessage = null);
public sealed record GatewayVerificationResult(bool IsSuccess, string Status, string Reference, decimal Amount,
    string Currency, string? ProviderTransactionId, string? ErrorCode = null);
public sealed record GatewayWebhookEvent(string EventId, string EventType, string Reference,
    string? ProviderTransactionId, decimal Amount, string Currency, string Status, string RawPayload);
public sealed record GatewayRefundResult(bool IsSuccess, string? ProviderReference, string? ErrorCode = null,
    string? ErrorMessage = null);

public interface IPaymentGateway
{
    string Provider { get; }
    bool IsConfigured { get; }
    Task<GatewayInitiationResult> InitiateAsync(GatewayInitiationRequest request, CancellationToken cancellationToken);
    Task<GatewayVerificationResult> VerifyAsync(string reference, string? providerTransactionId, CancellationToken cancellationToken);
    Task<GatewayRefundResult> RefundAsync(string reference, string? providerTransactionId, decimal amount,
        string currency, string idempotencyKey, CancellationToken cancellationToken);
    bool VerifyWebhookSignature(string rawBody, string? signature);
    GatewayWebhookEvent? ParseWebhook(string rawBody);
}
