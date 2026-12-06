using System.Globalization;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CakeShop.Application.Abstractions;

namespace CakeShop.Infrastructure;

public sealed class PaystackPaymentGateway(HttpClient http) : IPaymentGateway
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Provider => "paystack";
    public bool IsConfigured => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PAYSTACK_SECRET_KEY"));

    public async Task<GatewayInitiationResult> InitiateAsync(GatewayInitiationRequest request, CancellationToken cancellationToken)
    {
        var secret = ReadSecret("PAYSTACK_SECRET_KEY");
        using var message = new HttpRequestMessage(HttpMethod.Post, "transaction/initialize");
        message.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", secret);
        message.Content = JsonContent.Create(new { email = request.CustomerEmail, amount = ToMinor(request.Amount), currency = request.Currency,
            reference = request.Reference, callback_url = request.CallbackUrl, metadata = request.Metadata }, options: JsonOptions);
        using var response = await http.SendAsync(message, cancellationToken);
        var payload = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode) return new(false, null, null, null, "GATEWAY_ERROR", "Paystack could not initialize this payment.");
        using var json = JsonDocument.Parse(payload); var data = json.RootElement.GetProperty("data");
        return new(json.RootElement.GetProperty("status").GetBoolean(), data.TryGetProperty("authorization_url", out var url) ? url.GetString() : null,
            data.TryGetProperty("access_code", out var code) ? code.GetString() : null,
            data.TryGetProperty("reference", out var reference) ? reference.GetString() : request.Reference);
    }

    public async Task<GatewayVerificationResult> VerifyAsync(string reference, string? providerTransactionId, CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(HttpMethod.Get, $"transaction/verify/{Uri.EscapeDataString(reference)}");
        message.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", ReadSecret("PAYSTACK_SECRET_KEY"));
        using var response = await http.SendAsync(message, cancellationToken);
        if (!response.IsSuccessStatusCode) return new(false, "verification_failed", reference, 0, "", null, "GATEWAY_VERIFY_FAILED");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var data = json.RootElement.GetProperty("data");
        return new(true, GetString(data, "status"), GetString(data, "reference"), GetDecimal(data, "amount") / 100m,
            GetString(data, "currency"), data.TryGetProperty("id", out var id) ? id.ToString() : providerTransactionId);
    }

    public async Task<GatewayRefundResult> RefundAsync(string reference, string? providerTransactionId, decimal amount,
        string currency, string idempotencyKey, CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, "refund");
        message.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", ReadSecret("PAYSTACK_SECRET_KEY"));
        message.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
        message.Content = JsonContent.Create(new
        {
            transaction = string.IsNullOrWhiteSpace(providerTransactionId) ? reference : providerTransactionId,
            amount = ToMinor(amount), currency, merchant_note = "CakeShop customer refund"
        }, options: JsonOptions);
        using var response = await http.SendAsync(message, cancellationToken);
        var payload = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode) return new(false, null, "GATEWAY_REFUND_FAILED", "Paystack could not process the refund.");
        try
        {
            using var json = JsonDocument.Parse(payload);
            var success = json.RootElement.TryGetProperty("status", out var status) && status.GetBoolean();
            var data = json.RootElement.TryGetProperty("data", out var parsed) ? parsed : default;
            var refundReference = data.ValueKind == JsonValueKind.Object && data.TryGetProperty("id", out var id) ? id.ToString() : null;
            return success ? new(true, refundReference ?? reference) : new(false, refundReference, "GATEWAY_REFUND_FAILED", "Paystack rejected the refund.");
        }
        catch (JsonException) { return new(false, null, "GATEWAY_RESPONSE_INVALID", "Paystack returned an invalid refund response."); }
    }

    public bool VerifyWebhookSignature(string rawBody, string? signature)
    {
        if (string.IsNullOrWhiteSpace(signature) || !IsConfigured) return false;
        var digest = HMACSHA512.HashData(Encoding.UTF8.GetBytes(Environment.GetEnvironmentVariable("PAYSTACK_SECRET_KEY")!), Encoding.UTF8.GetBytes(rawBody));
        try { return CryptographicOperations.FixedTimeEquals(Convert.FromHexString(signature), digest); }
        catch (FormatException) { return false; }
    }

    public GatewayWebhookEvent? ParseWebhook(string rawBody)
    {
        try
        {
            using var json = JsonDocument.Parse(rawBody); var root = json.RootElement; var data = root.GetProperty("data");
            var reference = GetString(data, "reference"); var eventType = GetString(root, "event");
            if (string.IsNullOrWhiteSpace(reference)) return null;
            var id = data.TryGetProperty("id", out var transactionId) ? transactionId.ToString() : reference;
            return new($"{eventType}:{id}", eventType, reference, id, GetDecimal(data, "amount") / 100m,
                GetString(data, "currency"), GetString(data, "status"), rawBody);
        }
        catch (JsonException) { return null; }
    }

    private static string ReadSecret(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } value
        ? value : throw new InvalidOperationException($"Environment variable {name} is required for Paystack.");
    private static long ToMinor(decimal amount) => checked((long)decimal.Round(amount * 100m, 0, MidpointRounding.AwayFromZero));
    private static string GetString(JsonElement element, string property) => element.TryGetProperty(property, out var value) ? value.ToString() : string.Empty;
    private static decimal GetDecimal(JsonElement element, string property) => element.TryGetProperty(property, out var value) && decimal.TryParse(value.ToString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) ? amount : 0m;
}

public sealed class FlutterwavePaymentGateway(HttpClient http) : IPaymentGateway
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public string Provider => "flutterwave";
    public bool IsConfigured => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("FLUTTERWAVE_SECRET_KEY")) &&
        !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("FLUTTERWAVE_WEBHOOK_HASH"));

    public async Task<GatewayInitiationResult> InitiateAsync(GatewayInitiationRequest request, CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, "payments");
        message.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", ReadSecret("FLUTTERWAVE_SECRET_KEY"));
        message.Content = JsonContent.Create(new { tx_ref = request.Reference, amount = request.Amount, currency = request.Currency,
            redirect_url = request.CallbackUrl, customer = new { email = request.CustomerEmail }, meta = request.Metadata }, options: JsonOptions);
        using var response = await http.SendAsync(message, cancellationToken);
        if (!response.IsSuccessStatusCode) return new(false, null, null, null, "GATEWAY_ERROR", "Flutterwave could not initialize this payment.");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken)); var data = json.RootElement.GetProperty("data");
        return new(string.Equals(GetString(json.RootElement, "status"), "success", StringComparison.OrdinalIgnoreCase),
            GetString(data, "link"), null, request.Reference);
    }

    public async Task<GatewayVerificationResult> VerifyAsync(string reference, string? providerTransactionId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(providerTransactionId) || !long.TryParse(providerTransactionId, out var id))
            return new(false, "verification_failed", reference, 0, "", null, "GATEWAY_VERIFY_FAILED");
        using var message = new HttpRequestMessage(HttpMethod.Get, $"transactions/{id}/verify");
        message.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", ReadSecret("FLUTTERWAVE_SECRET_KEY"));
        using var response = await http.SendAsync(message, cancellationToken);
        if (!response.IsSuccessStatusCode) return new(false, "verification_failed", reference, 0, "", null, "GATEWAY_VERIFY_FAILED");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken)); var data = json.RootElement.GetProperty("data");
        return new(true, GetString(data, "status"), GetString(data, "tx_ref"), GetDecimal(data, "amount"),
            GetString(data, "currency"), GetString(data, "id"));
    }

    public async Task<GatewayRefundResult> RefundAsync(string reference, string? providerTransactionId, decimal amount,
        string currency, string idempotencyKey, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(providerTransactionId) || !long.TryParse(providerTransactionId, out var transactionId))
            return new(false, null, "GATEWAY_TRANSACTION_ID_MISSING", "Flutterwave requires the provider transaction id to refund this payment.");
        using var message = new HttpRequestMessage(HttpMethod.Post, $"transactions/{transactionId}/refund");
        message.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", ReadSecret("FLUTTERWAVE_SECRET_KEY"));
        message.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
        message.Content = JsonContent.Create(new { amount, comments = "CakeShop customer refund" }, options: JsonOptions);
        using var response = await http.SendAsync(message, cancellationToken);
        var payload = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode) return new(false, null, "GATEWAY_REFUND_FAILED", "Flutterwave could not process the refund.");
        try
        {
            using var json = JsonDocument.Parse(payload);
            var status = GetString(json.RootElement, "status");
            var data = json.RootElement.TryGetProperty("data", out var parsed) ? parsed : default;
            var refundReference = data.ValueKind == JsonValueKind.Object ? GetString(data, "id") : null;
            var succeeded = status.Equals("success", StringComparison.OrdinalIgnoreCase) || status.Equals("successful", StringComparison.OrdinalIgnoreCase);
            return succeeded ? new(true, string.IsNullOrWhiteSpace(refundReference) ? reference : refundReference) :
                new(false, refundReference, "GATEWAY_REFUND_FAILED", "Flutterwave rejected the refund.");
        }
        catch (JsonException) { return new(false, null, "GATEWAY_RESPONSE_INVALID", "Flutterwave returned an invalid refund response."); }
    }

    public bool VerifyWebhookSignature(string rawBody, string? signature)
    {
        var secret = Environment.GetEnvironmentVariable("FLUTTERWAVE_WEBHOOK_HASH");
        return !string.IsNullOrWhiteSpace(secret) && !string.IsNullOrWhiteSpace(signature) &&
            CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(signature));
    }

    public GatewayWebhookEvent? ParseWebhook(string rawBody)
    {
        try
        {
            using var json = JsonDocument.Parse(rawBody); var root = json.RootElement;
            var data = root.TryGetProperty("data", out var parsed) ? parsed : root;
            var reference = GetString(data, "tx_ref"); var eventType = GetString(root, "event");
            if (string.IsNullOrWhiteSpace(reference)) return null;
            var id = GetString(data, "id");
            var status = GetString(data, "status");
            return new($"{eventType}:{(!string.IsNullOrWhiteSpace(id) ? id : reference)}", eventType, reference, id,
                GetDecimal(data, "amount"), GetString(data, "currency"), status, rawBody);
        }
        catch (JsonException) { return null; }
    }

    private static string ReadSecret(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } value
        ? value : throw new InvalidOperationException($"Environment variable {name} is required for Flutterwave.");
    private static string GetString(JsonElement element, string property) => element.TryGetProperty(property, out var value) ? value.ToString() : string.Empty;
    private static decimal GetDecimal(JsonElement element, string property) => element.TryGetProperty(property, out var value) && decimal.TryParse(value.ToString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) ? amount : 0m;
}
