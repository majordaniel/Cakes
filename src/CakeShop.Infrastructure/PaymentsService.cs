using System.Collections.Concurrent;
using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Notifications;
using CakeShop.Application.Common;
using CakeShop.Application.BusinessSetup;
using CakeShop.Application.Storefront;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Finance;
using CakeShop.Infrastructure.Storefront;
using CakeShop.Infrastructure.Plans;
using CakeShop.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CakeShop.Infrastructure;

public sealed class PaymentsService(AppDbContext db, IEnumerable<IPaymentGateway> gateways, IFileStorage files,
    OrderService orders, BranchScope branchScope, IConfiguration configuration, ICurrentUser? currentUser = null,
    INotificationQueue? notifications = null, FeatureFlagService? featureFlags = null)
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Locks = new();
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> WalletLocks = new();
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private IPaymentGateway? FindGateway(string provider) => gateways.SingleOrDefault(x =>
        string.Equals(x.Provider, provider, StringComparison.OrdinalIgnoreCase));

    public async Task<PaymentOperationResult<PaymentInitiationResponse>> InitiateAsync(Guid? customerId, string? visitorToken,
        string idempotencyKey, InitiatePaymentRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > 128)
            return PaymentOperationResult<PaymentInitiationResponse>.Failure("IDEMPOTENCY_KEY_REQUIRED", "A valid Idempotency-Key header is required.");
        var gateway = FindGateway(request.Provider);
        if (gateway is null) return PaymentOperationResult<PaymentInitiationResponse>.Failure("PROVIDER_UNAVAILABLE", "Choose Paystack or Flutterwave.");
        if (!gateway.IsConfigured) return PaymentOperationResult<PaymentInitiationResponse>.Failure("PROVIDER_UNAVAILABLE", "Payment provider credentials are not configured on this server.");
        var order = await FindOwnedOrderAsync(request.OrderId, customerId, visitorToken, ct);
        if (order is null) return PaymentOperationResult<PaymentInitiationResponse>.Failure("ORDER_NOT_FOUND", "Order not found.");
        if (order.Status is not (OrderStatus.PendingPayment or OrderStatus.PaymentReview or OrderStatus.Confirmed))
            return PaymentOperationResult<PaymentInitiationResponse>.Failure("ORDER_CLOSED", "Payment is only available for an order awaiting payment or its remaining balance.");
        var scopeHash = BuildScopeHash(customerId, visitorToken);
        if (scopeHash is null) return PaymentOperationResult<PaymentInitiationResponse>.Failure("ORDER_NOT_FOUND", "Order not found.");
        var requestHash = Hash(JsonSerializer.Serialize(new { request.OrderId, provider = gateway.Provider, request.Amount }, JsonOptions));
        var lockKey = $"{db.CurrentTenantId}:{scopeHash}:{idempotencyKey}";
        var gate = Locks.GetOrAdd(lockKey, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            await using var transaction = db.Database.IsRelational()
                ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
            var existing = await db.Payments.SingleOrDefaultAsync(x => x.IdempotencyScopeHash == scopeHash && x.IdempotencyKey == idempotencyKey, ct);
            if (existing is not null)
                return existing.RequestHash == requestHash
                    ? PaymentOperationResult<PaymentInitiationResponse>.Success(ToInitiation(existing))
                    : PaymentOperationResult<PaymentInitiationResponse>.Failure("IDEMPOTENCY_CONFLICT", "This Idempotency-Key was used for a different payment.");

            if (transaction is not null) await db.Entry(order).ReloadAsync(ct);

            var pending = await db.Payments.Where(x => x.OrderId == order.Id &&
                (x.Status == PaymentState.Pending || x.Status == PaymentState.PendingReview) &&
                (!x.ExpiresAtUtc.HasValue || x.ExpiresAtUtc > DateTime.UtcNow)).SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
            var available = decimal.Round(order.BalanceDue - pending, 2);
            var amount = request.Amount ?? available;
            var validation = ValidatePaymentAmount(order, amount, available);
            if (validation is not null) return PaymentOperationResult<PaymentInitiationResponse>.Failure(validation.Value.Code, validation.Value.Message);
            var customerEmail = order.CustomerId.HasValue
                ? await db.Customers.Where(x => x.Id == order.CustomerId.Value).Select(x => x.Email).FirstOrDefaultAsync(ct) ?? request.CustomerEmail?.Trim()
                : request.CustomerEmail?.Trim();
            if (string.IsNullOrWhiteSpace(customerEmail))
                return PaymentOperationResult<PaymentInitiationResponse>.Failure("CUSTOMER_EMAIL_REQUIRED", "A customer email is required by the selected gateway.");

            var referenceSeed = $"{db.CurrentTenantId}:{scopeHash}:{idempotencyKey}";
            var reference = "cs_" + Hash(referenceSeed)[..32].ToLowerInvariant();
            var attemptMinutes = configuration.GetValue<int?>("Payments:AttemptMinutes") ?? configuration.GetValue<int?>("Availability:ReservationMinutes") ?? 15;
            var expires = DateTime.UtcNow.AddMinutes(Math.Clamp(attemptMinutes, 1, 120));
            var payment = new Payment { OrderId = order.Id, CustomerId = order.CustomerId, Method = PaymentMethod.Gateway,
                Provider = gateway.Provider, Reference = reference, IdempotencyKey = idempotencyKey,
                IdempotencyScopeHash = scopeHash, RequestHash = requestHash, Amount = amount,
                Currency = (await db.Tenants.AsNoTracking().Where(x => x.Id == order.TenantId).Select(x => x.Currency).SingleAsync(ct)).ToUpperInvariant(),
                Status = PaymentState.Pending, InitiatedAtUtc = DateTime.UtcNow, ExpiresAtUtc = expires };
            db.Payments.Add(payment);
            await EnsureInvoiceAsync(order, payment.Currency, ct);
            var callback = await ResolveCallbackUrlAsync(ct);
            GatewayInitiationResult initiated;
            try
            {
                initiated = await gateway.InitiateAsync(new(reference, amount, payment.Currency, customerEmail, callback,
                    new Dictionary<string, string> { ["tenantId"] = order.TenantId.ToString(), ["orderId"] = order.Id.ToString(), ["paymentId"] = payment.Id.ToString() }), ct);
            }
            catch (HttpRequestException)
            {
                payment.Status = PaymentState.Failed; payment.FailureReason = "Gateway initialization failed.";
                await QueuePaymentEventAsync("payment-failed", payment, order, payment.FailureReason, ct);
                await db.SaveChangesAsync(ct);
                if (transaction is not null) await transaction.CommitAsync(ct);
                return PaymentOperationResult<PaymentInitiationResponse>.Failure("GATEWAY_ERROR", payment.FailureReason);
            }
            if (!initiated.IsSuccess || string.IsNullOrWhiteSpace(initiated.PaymentUrl))
            {
                payment.Status = PaymentState.Failed; payment.FailureReason = initiated.ErrorMessage ?? "Gateway initialization failed.";
                await QueuePaymentEventAsync("payment-failed", payment, order, payment.FailureReason, ct);
                db.PaymentTransactions.Add(new PaymentTransaction { PaymentId = payment.Id, Provider = payment.Provider,
                    IdempotencyKey = "init:" + payment.Reference, EventType = "payment.initiation.failed", RawPayload = "{}",
                    State = PaymentTransactionState.Failed, ResultCode = initiated.ErrorCode ?? "GATEWAY_ERROR", ProcessedAtUtc = DateTime.UtcNow });
                await db.SaveChangesAsync(ct);
                if (transaction is not null) await transaction.CommitAsync(ct);
                return PaymentOperationResult<PaymentInitiationResponse>.Failure(initiated.ErrorCode ?? "GATEWAY_ERROR", payment.FailureReason);
            }
            payment.PaymentUrl = initiated.PaymentUrl; payment.AccessCode = initiated.AccessCode;
            if (!string.IsNullOrWhiteSpace(initiated.ProviderReference)) payment.Reference = initiated.ProviderReference;
            db.PaymentTransactions.Add(new PaymentTransaction { PaymentId = payment.Id, Provider = payment.Provider,
                IdempotencyKey = "init:" + payment.Reference, EventType = "payment.initiated", ProviderReference = payment.Reference,
                Amount = amount, Currency = payment.Currency, RawPayload = "{}", State = PaymentTransactionState.Processed,
                ProcessedAtUtc = DateTime.UtcNow });
            AddAudit("payment.initiated", "Payment", payment.Id, null);
            await db.SaveChangesAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
            return PaymentOperationResult<PaymentInitiationResponse>.Success(ToInitiation(payment));
        }
        finally { gate.Release(); }
    }

    public async Task<PaymentOperationResult<CustomerPayResponse>> PayCustomerOrderAsync(Guid customerId, Guid orderId,
        string idempotencyKey, CustomerPayRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > 128)
            return PaymentOperationResult<CustomerPayResponse>.Failure("IDEMPOTENCY_KEY_REQUIRED", "A valid Idempotency-Key header is required.");
        var order = await FindOwnedOrderAsync(orderId, customerId, null, ct);
        if (order is null) return PaymentOperationResult<CustomerPayResponse>.Failure("ORDER_NOT_FOUND", "Order not found.");
        if (order.Status is not (OrderStatus.PendingPayment or OrderStatus.PaymentReview or OrderStatus.Confirmed))
            return PaymentOperationResult<CustomerPayResponse>.Failure("ORDER_CLOSED", "This order is not eligible for payment.");
        if (request.Method.Equals("Gateway", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(request.Provider))
                return PaymentOperationResult<CustomerPayResponse>.Failure("PROVIDER_REQUIRED", "Choose a payment gateway.");
            var initiated = await InitiateAsync(customerId, null, idempotencyKey,
                new InitiatePaymentRequest(orderId, request.Provider, request.Amount), ct);
            return initiated.IsSuccess
                ? PaymentOperationResult<CustomerPayResponse>.Success(new("Gateway", initiated.Value, null, null, null))
                : PaymentOperationResult<CustomerPayResponse>.Failure(initiated.ErrorCode!, initiated.ErrorMessage!);
        }
        if (request.Method.Equals("BankTransfer", StringComparison.OrdinalIgnoreCase))
            return await StartCustomerBankTransferAsync(customerId, order, idempotencyKey, request.Amount, ct);
        if (request.Method.Equals("Wallet", StringComparison.OrdinalIgnoreCase))
            return await PayCustomerOrderWithWalletAsync(customerId, order, idempotencyKey, request.Amount, ct);
        return PaymentOperationResult<CustomerPayResponse>.Failure("INVALID_PAYMENT_METHOD", "Method must be Gateway, BankTransfer, or Wallet.");
    }

    private async Task<PaymentOperationResult<CustomerPayResponse>> StartCustomerBankTransferAsync(Guid customerId,
        Order order, string idempotencyKey, decimal? requestedAmount, CancellationToken ct)
    {
        if (!await IsWalletOrPaymentMethodEnabledAsync("BankTransferEnabled", defaultValue: true, ct))
            return PaymentOperationResult<CustomerPayResponse>.Failure("PAYMENT_METHOD_DISABLED", "Bank transfer is unavailable for this store.");
        var accounts = await db.BankAccounts.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.SortOrder).ThenBy(x => x.BankName)
            .Select(x => new BankAccountInfo(x.Id, x.BankName, x.AccountName, x.AccountNumber, x.BankCode, x.Currency, x.Instructions)).ToListAsync(ct);
        if (accounts.Count == 0) return PaymentOperationResult<CustomerPayResponse>.Failure("BANK_ACCOUNT_UNAVAILABLE", "Bank transfer is not configured for this store.");
        var scopeHash = BuildScopeHash(customerId, null)!;
        var existing = await db.Payments.SingleOrDefaultAsync(x => x.IdempotencyScopeHash == scopeHash && x.IdempotencyKey == idempotencyKey, ct);
        if (existing is not null)
        {
            if (existing.OrderId != order.Id || existing.Method != PaymentMethod.BankTransfer ||
                (requestedAmount.HasValue && existing.Amount != requestedAmount.Value))
                return PaymentOperationResult<CustomerPayResponse>.Failure("IDEMPOTENCY_CONFLICT", "This Idempotency-Key was used for a different payment.");
            return PaymentOperationResult<CustomerPayResponse>.Success(new("BankTransfer", null, ToResponse(existing),
                new(order.Id, order.OrderNumber, existing.Amount, Math.Max(0m, order.MinimumDepositAmount - order.AmountPaid),
                    existing.Currency, accounts), null));
        }
        var pending = await db.Payments.Where(x => x.OrderId == order.Id &&
            (x.Status == PaymentState.Pending || x.Status == PaymentState.PendingReview) &&
            (!x.ExpiresAtUtc.HasValue || x.ExpiresAtUtc > DateTime.UtcNow)).SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        var amount = requestedAmount ?? Math.Max(0m, order.BalanceDue - pending);
        var validation = ValidatePaymentAmount(order, amount, order.BalanceDue - pending);
        if (validation is not null) return PaymentOperationResult<CustomerPayResponse>.Failure(validation.Value.Code, validation.Value.Message);
        var requestHash = Hash(JsonSerializer.Serialize(new { order.Id, method = "BankTransfer", amount }, JsonOptions));
        await using var transaction = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        var payment = new Payment { OrderId = order.Id, CustomerId = customerId, Method = PaymentMethod.BankTransfer,
            Provider = "bank-transfer", Reference = "bank_" + Guid.NewGuid().ToString("N"), IdempotencyKey = idempotencyKey,
            IdempotencyScopeHash = scopeHash, RequestHash = requestHash, Amount = amount,
            Currency = await CurrencyAsync(order.TenantId, ct), Status = PaymentState.Pending, InitiatedAtUtc = DateTime.UtcNow };
        db.Payments.Add(payment);
        await EnsureInvoiceAsync(order, payment.Currency, ct);
        db.PaymentTransactions.Add(new PaymentTransaction { PaymentId = payment.Id, Provider = payment.Provider,
            IdempotencyKey = "attempt:" + payment.Reference, EventType = "bank-transfer.initiated", ProviderReference = payment.Reference,
            Amount = amount, Currency = payment.Currency, RawPayload = "{}", State = PaymentTransactionState.Processed, ProcessedAtUtc = DateTime.UtcNow });
        AddAudit("payment.bank-transfer.initiated", "Payment", payment.Id, null);
        await db.SaveChangesAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return PaymentOperationResult<CustomerPayResponse>.Success(new("BankTransfer", null, ToResponse(payment),
            new(order.Id, order.OrderNumber, amount, Math.Max(0m, order.MinimumDepositAmount - order.AmountPaid), payment.Currency, accounts), null));
    }

    public async Task<PaymentOperationResult<PaymentResponse>> UploadCustomerPaymentProofAsync(Guid customerId, Guid paymentId,
        string idempotencyKey, string? payerReference, Stream content, string fileName, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > 128)
            return PaymentOperationResult<PaymentResponse>.Failure("IDEMPOTENCY_KEY_REQUIRED", "A valid Idempotency-Key header is required.");
        var payment = await db.Payments.SingleOrDefaultAsync(x => x.Id == paymentId && x.CustomerId == customerId &&
            x.Method == PaymentMethod.BankTransfer, ct);
        if (payment is null) return PaymentOperationResult<PaymentResponse>.Failure("PAYMENT_NOT_FOUND", "Payment not found.");
        var order = payment.OrderId.HasValue ? await db.Orders.SingleOrDefaultAsync(x => x.Id == payment.OrderId.Value && x.CustomerId == customerId, ct) : null;
        if (order is null) return PaymentOperationResult<PaymentResponse>.Failure("PAYMENT_NOT_FOUND", "Payment not found.");
        var bytes = await ReadProofAsync(content, ct);
        var requestHash = Hash(JsonSerializer.Serialize(new { paymentId, reference = payerReference?.Trim(), file = Hash(Convert.ToBase64String(bytes)) }, JsonOptions));
        var transactionKey = $"customer-proof:{paymentId:N}:{idempotencyKey}";
        var prior = await db.PaymentTransactions.SingleOrDefaultAsync(x => x.Provider == payment.Provider && x.IdempotencyKey == transactionKey, ct);
        if (prior is not null)
            return prior.RawPayload == requestHash ? PaymentOperationResult<PaymentResponse>.Success(ToResponse(payment)) :
                PaymentOperationResult<PaymentResponse>.Failure("IDEMPOTENCY_CONFLICT", "This Idempotency-Key was used for a different proof.");
        if (payment.Status is not (PaymentState.Pending or PaymentState.PendingReview))
            return PaymentOperationResult<PaymentResponse>.Failure("PAYMENT_NOT_REVIEWABLE", "This payment attempt cannot accept proof.");
        await using var proofStream = new MemoryStream(bytes, writable: false);
        var file = await files.StoreDocumentAsync(order.TenantId, "payment-proofs", payment.Id, proofStream, fileName, ct);
        payment.ProofUrl = file.Url;
        payment.PayerReference = string.IsNullOrWhiteSpace(payerReference) ? null : payerReference.Trim();
        payment.Status = PaymentState.PendingReview;
        db.PaymentTransactions.Add(new PaymentTransaction { PaymentId = payment.Id, Provider = payment.Provider,
            IdempotencyKey = transactionKey, EventType = "bank-transfer.proof.uploaded", ProviderReference = payment.PayerReference,
            Amount = payment.Amount, Currency = payment.Currency, RawPayload = requestHash, State = PaymentTransactionState.Processed,
            ProcessedAtUtc = DateTime.UtcNow });
        if (order.Status == OrderStatus.PendingPayment)
            await orders.TransitionAsync(order.Id, OrderStatus.PaymentReview, "Bank transfer proof uploaded", customerId, ct);
        AddAudit("payment.proof.uploaded", "Payment", payment.Id, null);
        await db.SaveChangesAsync(ct);
        await QueuePaymentEventAsync("payment-under-review", payment, order, "Bank transfer proof received and is under review.", ct);
        return PaymentOperationResult<PaymentResponse>.Success(ToResponse(payment));
    }

    private static async Task<byte[]> ReadProofAsync(Stream content, CancellationToken ct)
    {
        await using var memory = new MemoryStream();
        await content.CopyToAsync(memory, ct);
        return memory.ToArray();
    }

    public async Task<PaymentOperationResult<WalletBalanceResponse>> GetCustomerWalletAsync(Guid customerId, CancellationToken ct)
    {
        if (!await db.Customers.AnyAsync(x => x.Id == customerId, ct))
            return PaymentOperationResult<WalletBalanceResponse>.Failure("CUSTOMER_NOT_FOUND", "Customer not found.");
        var enabled = await IsWalletEnabledAsync(ct);
        var wallet = await db.WalletAccounts.AsNoTracking().SingleOrDefaultAsync(x => x.CustomerId == customerId, ct);
        return PaymentOperationResult<WalletBalanceResponse>.Success(new(customerId, wallet?.Balance ?? 0m,
            wallet?.Currency ?? await CurrencyAsync(db.CurrentTenantId!.Value, ct), enabled));
    }

    public async Task<PaymentOperationResult<CustomerPayResponse>> PayCustomerOrderWithWalletAsync(Guid customerId,
        Order order, string idempotencyKey, decimal? requestedAmount, CancellationToken ct)
    {
        if (!await IsWalletEnabledAsync(ct)) return PaymentOperationResult<CustomerPayResponse>.Failure("WALLET_DISABLED", "Store credit is not enabled for this store.");
        var scopeHash = BuildScopeHash(customerId, null)!;
        var lockKey = $"{db.CurrentTenantId}:{customerId}";
        var gate = WalletLocks.GetOrAdd(lockKey, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            await using var transaction = db.Database.IsRelational()
                ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
            var wallet = await GetOrCreateWalletAccountAsync(customerId, ct);
            var existing = await db.Payments.SingleOrDefaultAsync(x => x.IdempotencyScopeHash == scopeHash && x.IdempotencyKey == idempotencyKey, ct);
            if (existing is not null)
                return existing.OrderId == order.Id && existing.Method == PaymentMethod.Wallet &&
                    (!requestedAmount.HasValue || existing.Amount == requestedAmount.Value)
                    ? PaymentOperationResult<CustomerPayResponse>.Success(new("Wallet", null, ToResponse(existing), null,
                        new(customerId, wallet.Balance, wallet.Currency, true)))
                    : PaymentOperationResult<CustomerPayResponse>.Failure("IDEMPOTENCY_CONFLICT", "This Idempotency-Key was used for a different payment.");
            var pending = await db.Payments.Where(x => x.OrderId == order.Id &&
                (x.Status == PaymentState.Pending || x.Status == PaymentState.PendingReview) &&
                (!x.ExpiresAtUtc.HasValue || x.ExpiresAtUtc > DateTime.UtcNow)).SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
            var available = Math.Max(0m, order.BalanceDue - pending);
            var amount = requestedAmount ?? Math.Min(available, wallet.Balance);
            var requestHash = Hash(JsonSerializer.Serialize(new { order.Id, method = "Wallet", amount }, JsonOptions));
            var validation = ValidatePaymentAmount(order, amount, available);
            if (validation is not null) return PaymentOperationResult<CustomerPayResponse>.Failure(validation.Value.Code, validation.Value.Message);
            if (amount > wallet.Balance)
                return PaymentOperationResult<CustomerPayResponse>.Failure("INSUFFICIENT_WALLET_BALANCE", "Your store credit is not enough for this payment.");
            var payment = new Payment { OrderId = order.Id, CustomerId = customerId, Method = PaymentMethod.Wallet,
                Provider = "store-credit", Reference = "wallet_" + Guid.NewGuid().ToString("N"), IdempotencyKey = idempotencyKey,
                IdempotencyScopeHash = scopeHash, RequestHash = requestHash, Amount = amount, Currency = wallet.Currency,
                Status = PaymentState.Confirmed, InitiatedAtUtc = DateTime.UtcNow, ConfirmedAtUtc = DateTime.UtcNow };
            db.Payments.Add(payment);
            wallet.Balance = decimal.Round(wallet.Balance - amount, 2, MidpointRounding.AwayFromZero);
            db.WalletTransactions.Add(new WalletTransaction { WalletAccountId = wallet.Id, CustomerId = customerId,
                Type = "Debit", Reason = "OrderPayment", Amount = amount, BalanceAfter = wallet.Balance,
                Reference = payment.Reference, IdempotencyKey = "order-payment:" + idempotencyKey, RequestHash = requestHash,
                OrderId = order.Id, PaymentId = payment.Id });
            await new LedgerService(db).PostPaymentAsync(payment, ct);
            db.PaymentTransactions.Add(new PaymentTransaction { PaymentId = payment.Id, Provider = payment.Provider,
                IdempotencyKey = "wallet-payment:" + payment.Reference, EventType = "wallet.order-payment",
                Amount = amount, Currency = payment.Currency, RawPayload = "{}", State = PaymentTransactionState.Processed,
                ProcessedAtUtc = DateTime.UtcNow });
            var confirmed = (await db.Payments.Where(x => x.OrderId == order.Id && x.Status == PaymentState.Confirmed)
                .SumAsync(x => (decimal?)x.Amount, ct) ?? 0m) + amount;
            if (confirmed > order.GrandTotal) throw new InvalidOperationException("Confirmed payments cannot exceed the order total.");
            order.ApplyConfirmedPaymentTotal(confirmed);
            if (order.Status is OrderStatus.PendingPayment or OrderStatus.PaymentReview)
            {
                var transition = await orders.TransitionAsync(order.Id, OrderStatus.Confirmed, "Payment confirmed using store credit", null, ct);
                if (!transition) throw new InvalidOperationException("Payment confirmation was blocked by order transition rules.");
            }
            var holds = await db.CapacityReservations.Where(x => x.OrderId == order.Id && x.Status == CapacityReservationStatus.Active).ToListAsync(ct);
            foreach (var hold in holds) { hold.Status = CapacityReservationStatus.Confirmed; hold.ConfirmedAtUtc = DateTime.UtcNow; }
            await EnsureInvoiceAsync(order, payment.Currency, ct);
            await EnsurePaymentReceiptAsync(payment, order, ct);
            AddAudit("wallet.order-payment", "Payment", payment.Id, $"Order {order.OrderNumber}");
            await db.SaveChangesAsync(ct);
            await QueuePaymentEventAsync("payment-received", payment, order, null, ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
            return PaymentOperationResult<CustomerPayResponse>.Success(new("Wallet", null, ToResponse(payment), null,
                new(customerId, wallet.Balance, wallet.Currency, true)));
        }
        finally { gate.Release(); }
    }

    public async Task<PaymentOperationResult<WalletTopUpResponse>> InitiateWalletTopUpAsync(Guid customerId,
        string idempotencyKey, WalletTopUpRequest request, CancellationToken ct)
    {
        if (!await IsWalletEnabledAsync(ct)) return PaymentOperationResult<WalletTopUpResponse>.Failure("WALLET_DISABLED", "Store credit is not enabled for this store.");
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > 128)
            return PaymentOperationResult<WalletTopUpResponse>.Failure("IDEMPOTENCY_KEY_REQUIRED", "A valid Idempotency-Key header is required.");
        if (request.Amount <= 0m || decimal.Round(request.Amount, 2) != request.Amount)
            return PaymentOperationResult<WalletTopUpResponse>.Failure("INVALID_PAYMENT_AMOUNT", "Top-up amount must be positive and have at most two decimal places.");
        var gateway = FindGateway(request.Provider);
        if (gateway is null || !gateway.IsConfigured)
            return PaymentOperationResult<WalletTopUpResponse>.Failure("PROVIDER_UNAVAILABLE", "Choose a configured payment gateway.");
        var customer = await db.Customers.SingleOrDefaultAsync(x => x.Id == customerId, ct);
        if (customer is null) return PaymentOperationResult<WalletTopUpResponse>.Failure("CUSTOMER_NOT_FOUND", "Customer not found.");
        var scopeHash = BuildScopeHash(customerId, null)!;
        var requestHash = Hash(JsonSerializer.Serialize(new { provider = gateway.Provider, request.Amount }, JsonOptions));
        var existing = await db.Payments.SingleOrDefaultAsync(x => x.IdempotencyScopeHash == scopeHash && x.IdempotencyKey == idempotencyKey, ct);
        if (existing is not null)
            return existing.RequestHash == requestHash && existing.OrderId is null && existing.Method == PaymentMethod.Gateway
                ? PaymentOperationResult<WalletTopUpResponse>.Success(new(ToInitiation(existing)))
                : PaymentOperationResult<WalletTopUpResponse>.Failure("IDEMPOTENCY_CONFLICT", "This Idempotency-Key was used for a different payment.");
        if (string.IsNullOrWhiteSpace(customer.Email)) return PaymentOperationResult<WalletTopUpResponse>.Failure("CUSTOMER_EMAIL_REQUIRED", "A verified customer email is required for gateway checkout.");
        var currency = await CurrencyAsync(db.CurrentTenantId!.Value, ct);
        var reference = "wallet_topup_" + Hash($"{db.CurrentTenantId}:{customerId}:{idempotencyKey}")[..32].ToLowerInvariant();
        var payment = new Payment { CustomerId = customerId, Method = PaymentMethod.Gateway, Provider = gateway.Provider,
            Reference = reference, IdempotencyKey = idempotencyKey, IdempotencyScopeHash = scopeHash, RequestHash = requestHash,
            Amount = request.Amount, Currency = currency, Status = PaymentState.Pending, InitiatedAtUtc = DateTime.UtcNow,
            ExpiresAtUtc = DateTime.UtcNow.AddMinutes(Math.Clamp(configuration.GetValue<int?>("Payments:AttemptMinutes") ?? 15, 1, 120)) };
        db.Payments.Add(payment);
        GatewayInitiationResult initiated;
        try
        {
            initiated = await gateway.InitiateAsync(new(reference, request.Amount, currency, customer.Email,
                await ResolveCallbackUrlAsync(ct), new Dictionary<string, string> { ["tenantId"] = db.CurrentTenantId.Value.ToString(),
                    ["customerId"] = customerId.ToString(), ["walletTopUp"] = "true", ["paymentId"] = payment.Id.ToString() }), ct);
        }
        catch (HttpRequestException) { payment.Status = PaymentState.Failed; payment.FailureReason = "Gateway initialization failed."; await db.SaveChangesAsync(ct); return PaymentOperationResult<WalletTopUpResponse>.Failure("GATEWAY_ERROR", payment.FailureReason); }
        if (!initiated.IsSuccess || string.IsNullOrWhiteSpace(initiated.PaymentUrl))
        {
            payment.Status = PaymentState.Failed; payment.FailureReason = initiated.ErrorMessage ?? "Gateway initialization failed.";
            await db.SaveChangesAsync(ct); return PaymentOperationResult<WalletTopUpResponse>.Failure(initiated.ErrorCode ?? "GATEWAY_ERROR", payment.FailureReason);
        }
        payment.PaymentUrl = initiated.PaymentUrl; payment.AccessCode = initiated.AccessCode;
        if (!string.IsNullOrWhiteSpace(initiated.ProviderReference)) payment.Reference = initiated.ProviderReference;
        db.PaymentTransactions.Add(new PaymentTransaction { PaymentId = payment.Id, Provider = payment.Provider,
            IdempotencyKey = "init:" + payment.Reference, EventType = "wallet.topup.initiated", ProviderReference = payment.Reference,
            Amount = payment.Amount, Currency = payment.Currency, RawPayload = "{}", State = PaymentTransactionState.Processed,
            ProcessedAtUtc = DateTime.UtcNow });
        AddAudit("wallet.topup.initiated", "Payment", payment.Id, null);
        await db.SaveChangesAsync(ct);
        return PaymentOperationResult<WalletTopUpResponse>.Success(new(ToInitiation(payment)));
    }

    public async Task<PaymentOperationResult<WalletBalanceResponse>> GetWalletForStaffAsync(Guid customerId, CancellationToken ct)
    {
        if (!await db.Customers.AnyAsync(x => x.Id == customerId, ct))
            return PaymentOperationResult<WalletBalanceResponse>.Failure("CUSTOMER_NOT_FOUND", "Customer not found.");
        return await GetCustomerWalletAsync(customerId, ct);
    }

    public async Task<PaymentOperationResult<WalletTransactionResponse>> CreditGoodwillAsync(Guid customerId,
        decimal amount, string reason, string idempotencyKey, Guid staffUserId, CancellationToken ct)
    {
        if (!branchScope.HasPermission("payments.manage")) return PaymentOperationResult<WalletTransactionResponse>.Failure("FORBIDDEN", "Payment management permission is required.");
        if (!await IsWalletEnabledAsync(ct)) return PaymentOperationResult<WalletTransactionResponse>.Failure("WALLET_DISABLED", "Store credit is not enabled for this store.");
        if (amount <= 0m || decimal.Round(amount, 2) != amount) return PaymentOperationResult<WalletTransactionResponse>.Failure("INVALID_AMOUNT", "Credit amount must be positive with at most two decimal places.");
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 1000) return PaymentOperationResult<WalletTransactionResponse>.Failure("REASON_REQUIRED", "A reason of at most 1000 characters is required.");
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > 128) return PaymentOperationResult<WalletTransactionResponse>.Failure("IDEMPOTENCY_KEY_REQUIRED", "A valid Idempotency-Key header is required.");
        if (!await db.Customers.AnyAsync(x => x.Id == customerId, ct)) return PaymentOperationResult<WalletTransactionResponse>.Failure("CUSTOMER_NOT_FOUND", "Customer not found.");
        var requestHash = Hash(JsonSerializer.Serialize(new { customerId, amount, reason = reason.Trim() }, JsonOptions));
        var existing = await db.WalletTransactions.SingleOrDefaultAsync(x => x.CustomerId == customerId && x.IdempotencyKey == "goodwill:" + idempotencyKey, ct);
        if (existing is not null) return existing.RequestHash == requestHash
            ? PaymentOperationResult<WalletTransactionResponse>.Success(ToWalletTransaction(existing))
            : PaymentOperationResult<WalletTransactionResponse>.Failure("IDEMPOTENCY_CONFLICT", "This Idempotency-Key was used for a different credit.");
        var gate = WalletLocks.GetOrAdd($"{db.CurrentTenantId}:{customerId}", _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            await using var transaction = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
            var wallet = await GetOrCreateWalletAccountAsync(customerId, ct);
            var entry = AddWalletCredit(wallet, customerId, amount, "GoodwillCredit", "GOODWILL-" + Guid.NewGuid().ToString("N"),
                "goodwill:" + idempotencyKey, requestHash, null, null, null);
            await new LedgerService(db).PostWalletIssueAsync(entry, ct);
            db.AuditLogs.Add(new AuditLog { TenantId = db.CurrentTenantId, UserId = staffUserId, Action = "wallet.goodwill-credit",
                Entity = "WalletTransaction", EntityId = entry.Id, At = DateTime.UtcNow,
                AfterJson = JsonSerializer.Serialize(new { customerId, amount, reason = reason.Trim() }, JsonOptions) });
            await db.SaveChangesAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
            return PaymentOperationResult<WalletTransactionResponse>.Success(ToWalletTransaction(entry));
        }
        finally { gate.Release(); }
    }

    public async Task CreditRefundToWalletAsync(RefundRecord refund, Guid staffUserId, CancellationToken ct)
    {
        if (!string.Equals(refund.Destination, "StoreCredit", StringComparison.OrdinalIgnoreCase) || refund.Amount <= 0m) return;
        if (!await IsWalletEnabledAsync(ct)) throw new InvalidOperationException("The refund destination is store credit, but this tenant has store credit disabled.");
        var customerId = await db.Orders.Where(x => x.Id == refund.OrderId).Select(x => x.CustomerId).SingleOrDefaultAsync(ct);
        if (!customerId.HasValue) throw new InvalidOperationException("A wallet refund requires a customer membership.");
        var gate = WalletLocks.GetOrAdd($"{db.CurrentTenantId}:{customerId.Value}", _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            if (await db.WalletTransactions.AnyAsync(x => x.RefundRecordId == refund.Id, ct)) return;
            var wallet = await GetOrCreateWalletAccountAsync(customerId.Value, ct);
            var hash = Hash($"refund:{refund.Id}:{refund.Amount}");
            AddWalletCredit(wallet, customerId.Value, refund.Amount, "RefundToCredit", "REFUND-" + refund.Id.ToString("N"),
                "refund:" + refund.Id.ToString("N"), hash, refund.OrderId, refund.Id, refund.PaymentId);
            db.AuditLogs.Add(new AuditLog { TenantId = db.CurrentTenantId, UserId = staffUserId, Action = "wallet.refund-credit",
                Entity = "RefundRecord", EntityId = refund.Id, At = DateTime.UtcNow,
                AfterJson = JsonSerializer.Serialize(new { refund.Amount, customerId }, JsonOptions) });
            await db.SaveChangesAsync(ct);
        }
        finally { gate.Release(); }
    }

    public async Task<PaymentOperationResult<WebhookAcknowledgement>> HandleWebhookAsync(string provider, string rawBody,
        string? signature, CancellationToken ct)
    {
        var gateway = FindGateway(provider);
        if (gateway is null) return PaymentOperationResult<WebhookAcknowledgement>.Failure("PROVIDER_UNAVAILABLE", "Unknown payment provider.");
        if (!gateway.IsConfigured) return PaymentOperationResult<WebhookAcknowledgement>.Failure("PROVIDER_UNAVAILABLE", "Payment provider credentials are not configured on this server.");
        if (!gateway.VerifyWebhookSignature(rawBody, signature))
            return PaymentOperationResult<WebhookAcknowledgement>.Failure("INVALID_SIGNATURE", "Webhook signature verification failed.");
        var webhook = gateway.ParseWebhook(rawBody);
        if (webhook is null) return PaymentOperationResult<WebhookAcknowledgement>.Failure("INVALID_WEBHOOK", "Webhook payload is invalid.");
        var existingEvent = await db.PaymentTransactions.AnyAsync(x => x.Provider == gateway.Provider && x.IdempotencyKey == webhook.EventId, ct);
        if (existingEvent) return PaymentOperationResult<WebhookAcknowledgement>.Success(new(true, true, "DUPLICATE"));

        GatewayVerificationResult? verified = null;
        if (IsSuccessEvent(webhook))
        {
            try { verified = await gateway.VerifyAsync(webhook.Reference, webhook.ProviderTransactionId, ct); }
            catch (HttpRequestException) { return PaymentOperationResult<WebhookAcknowledgement>.Failure("GATEWAY_VERIFY_FAILED", "Could not verify the payment with the provider."); }
        }

        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        if (await db.PaymentTransactions.AnyAsync(x => x.Provider == gateway.Provider && x.IdempotencyKey == webhook.EventId, ct))
        {
            if (transaction is not null) await transaction.CommitAsync(ct);
            return PaymentOperationResult<WebhookAcknowledgement>.Success(new(true, true, "DUPLICATE"));
        }
        var payment = await db.Payments.SingleOrDefaultAsync(x => x.Provider == gateway.Provider && x.Reference == webhook.Reference, ct);
        var transactionRecord = new PaymentTransaction { PaymentId = payment?.Id, Provider = gateway.Provider,
            IdempotencyKey = webhook.EventId, EventType = webhook.EventType, ProviderReference = webhook.Reference,
            Amount = webhook.Amount, Currency = webhook.Currency, RawPayload = rawBody, State = PaymentTransactionState.Received,
            ReceivedAtUtc = DateTime.UtcNow };
        db.PaymentTransactions.Add(transactionRecord);
        if (payment is null)
        {
            transactionRecord.State = PaymentTransactionState.Failed; transactionRecord.ResultCode = "PAYMENT_NOT_FOUND";
            transactionRecord.ProcessedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct); if (transaction is not null) await transaction.CommitAsync(ct);
            return PaymentOperationResult<WebhookAcknowledgement>.Success(new(true, false, "PAYMENT_NOT_FOUND"));
        }
        if (payment.Status == PaymentState.Confirmed)
        {
            transactionRecord.State = PaymentTransactionState.Duplicate; transactionRecord.ResultCode = "PAYMENT_ALREADY_CONFIRMED";
            transactionRecord.ProcessedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct); if (transaction is not null) await transaction.CommitAsync(ct);
            return PaymentOperationResult<WebhookAcknowledgement>.Success(new(true, true, "PAYMENT_ALREADY_CONFIRMED"));
        }
        if (!IsSuccessEvent(webhook))
        {
            payment.Status = IsAbandoned(webhook) ? PaymentState.Abandoned : PaymentState.Failed;
            payment.FailureReason = webhook.Status;
            transactionRecord.State = PaymentTransactionState.Processed; transactionRecord.ResultCode = IsAbandoned(webhook) ? "ABANDONED" : "FAILED";
            transactionRecord.ProcessedAtUtc = DateTime.UtcNow;
            AddAudit("payment.failed", "Payment", payment.Id, null);
            if (payment.OrderId is Guid failedOrderId && await db.Orders.SingleOrDefaultAsync(x => x.Id == failedOrderId, ct) is { } failedOrder)
                await QueuePaymentEventAsync("payment-failed", payment, failedOrder, payment.FailureReason, ct);
            await db.SaveChangesAsync(ct); if (transaction is not null) await transaction.CommitAsync(ct);
            return PaymentOperationResult<WebhookAcknowledgement>.Success(new(true, false, transactionRecord.ResultCode));
        }
        var amountValid = verified is { IsSuccess: true } &&
            string.Equals(verified.Status, "success", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(verified.Reference, payment.Reference, StringComparison.Ordinal) &&
            Math.Round(verified.Amount, 2) == payment.Amount && Math.Round(webhook.Amount, 2) == payment.Amount &&
            string.Equals(verified.Currency, payment.Currency, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(webhook.Currency, payment.Currency, StringComparison.OrdinalIgnoreCase);
        if (!amountValid)
        {
            payment.Status = PaymentState.Failed; payment.FailureReason = "Provider amount, currency, reference, or status did not match the initiated payment.";
            transactionRecord.State = PaymentTransactionState.AmountMismatch; transactionRecord.ResultCode = "AMOUNT_MISMATCH";
            transactionRecord.ProcessedAtUtc = DateTime.UtcNow;
            AddAudit("payment.amount-mismatch", "Payment", payment.Id, payment.FailureReason);
            if (payment.OrderId is Guid mismatchOrderId && await db.Orders.SingleOrDefaultAsync(x => x.Id == mismatchOrderId, ct) is { } mismatchOrder)
                await QueuePaymentEventAsync("payment-failed", payment, mismatchOrder, payment.FailureReason, ct);
            await db.SaveChangesAsync(ct); if (transaction is not null) await transaction.CommitAsync(ct);
            return PaymentOperationResult<WebhookAcknowledgement>.Success(new(true, false, "AMOUNT_MISMATCH"));
        }
        if (payment.OrderId is null)
        {
            if (payment.CustomerId is not Guid topUpCustomerId || payment.Method != PaymentMethod.Gateway || !await IsWalletEnabledAsync(ct))
            {
                payment.Status = PaymentState.Failed; payment.FailureReason = "This gateway payment is not linked to an eligible order or wallet top-up.";
                transactionRecord.State = PaymentTransactionState.Failed; transactionRecord.ResultCode = "PAYMENT_CONTEXT_INVALID";
                transactionRecord.ProcessedAtUtc = DateTime.UtcNow;
                await db.SaveChangesAsync(ct); if (transaction is not null) await transaction.CommitAsync(ct);
                return PaymentOperationResult<WebhookAcknowledgement>.Success(new(true, false, "PAYMENT_CONTEXT_INVALID"));
            }
            payment.Status = PaymentState.Confirmed; payment.ConfirmedAtUtc = DateTime.UtcNow; payment.FailureReason = null;
            transactionRecord.State = PaymentTransactionState.Processed; transactionRecord.ResultCode = "CONFIRMED";
            transactionRecord.ProcessedAtUtc = DateTime.UtcNow;
            var walletAccount = await GetOrCreateWalletAccountAsync(topUpCustomerId, ct);
            AddWalletCredit(walletAccount, topUpCustomerId, payment.Amount, "TopUp", payment.Reference,
                "topup:" + payment.Id.ToString("N"), Hash($"topup:{payment.Id}:{payment.Amount}"), null, null, payment.Id);
            await new LedgerService(db).PostPaymentAsync(payment, ct);
            await EnsureTopUpReceiptAsync(payment, topUpCustomerId, ct);
            AddAudit("wallet.topup.confirmed", "Payment", payment.Id, null);
            await db.SaveChangesAsync(ct);
            var customerInfo = await db.Customers.Where(x => x.Id == topUpCustomerId).Select(x => new { x.Name, x.Email }).SingleOrDefaultAsync(ct);
            if (customerInfo is not null && notifications is not null)
                await notifications.QueueAsync("payment-received", customerInfo.Email, customerInfo.Name,
                    new Dictionary<string, string?> { ["name"] = customerInfo.Name, ["amount"] = payment.Amount.ToString("0.00"),
                        ["orderNumber"] = "Store credit top-up", ["message"] = "Your wallet was credited.", ["orderUrl"] = string.Empty }, ct,
                    $"wallet-topup:{payment.Id:N}");
            if (transaction is not null) await transaction.CommitAsync(ct);
            return PaymentOperationResult<WebhookAcknowledgement>.Success(new(true, false, "WALLET_TOPUP_CONFIRMED"));
        }
        var order = await db.Orders.SingleOrDefaultAsync(x => x.Id == payment.OrderId, ct);
        if (order is null || payment.Amount > order.BalanceDue)
        {
            payment.Status = PaymentState.Failed; payment.FailureReason = "Payment exceeds the remaining order balance.";
            transactionRecord.State = PaymentTransactionState.AmountMismatch; transactionRecord.ResultCode = "AMOUNT_MISMATCH";
            transactionRecord.ProcessedAtUtc = DateTime.UtcNow;
            if (order is not null) await QueuePaymentEventAsync("payment-failed", payment, order, payment.FailureReason, ct);
            await db.SaveChangesAsync(ct); if (transaction is not null) await transaction.CommitAsync(ct);
            return PaymentOperationResult<WebhookAcknowledgement>.Success(new(true, false, "AMOUNT_MISMATCH"));
        }
        await ApplyConfirmationAsync(payment, order, transactionRecord, null, ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return PaymentOperationResult<WebhookAcknowledgement>.Success(new(true, false, "PROCESSED"));
    }

    public async Task<PaymentOperationResult<BankTransferInstructions>> GetBankTransferInstructionsAsync(Guid? customerId,
        string? visitorToken, Guid orderId, CancellationToken ct)
    {
        var order = await FindOwnedOrderAsync(orderId, customerId, visitorToken, ct);
        if (order is null) return PaymentOperationResult<BankTransferInstructions>.Failure("ORDER_NOT_FOUND", "Order not found.");
        var accounts = await db.BankAccounts.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.SortOrder).ThenBy(x => x.BankName)
            .Select(x => new BankAccountInfo(x.Id, x.BankName, x.AccountName, x.AccountNumber, x.BankCode, x.Currency, x.Instructions)).ToListAsync(ct);
        return PaymentOperationResult<BankTransferInstructions>.Success(new(order.Id, order.OrderNumber, order.BalanceDue,
            Math.Max(0m, order.MinimumDepositAmount - order.AmountPaid), (await CurrencyAsync(order.TenantId, ct)), accounts));
    }

    public async Task<PaymentOperationResult<PaymentResponse>> UploadBankTransferProofAsync(Guid? customerId, string? visitorToken,
        string idempotencyKey, BankTransferProofRequest request, Stream content, string fileName, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > 128)
            return PaymentOperationResult<PaymentResponse>.Failure("IDEMPOTENCY_KEY_REQUIRED", "A valid Idempotency-Key header is required.");
        var order = await FindOwnedOrderAsync(request.OrderId, customerId, visitorToken, ct);
        if (order is null) return PaymentOperationResult<PaymentResponse>.Failure("ORDER_NOT_FOUND", "Order not found.");
        if (!await db.BankAccounts.AnyAsync(x => x.IsActive, ct)) return PaymentOperationResult<PaymentResponse>.Failure("BANK_ACCOUNT_UNAVAILABLE", "Bank transfer is not configured for this store.");
        var scopeHash = BuildScopeHash(customerId, visitorToken)!;
        var requestHash = Hash(JsonSerializer.Serialize(new { request.OrderId, request.Amount, request.Reference }, JsonOptions));
        var gate = Locks.GetOrAdd($"{db.CurrentTenantId}:{scopeHash}:{idempotencyKey}", _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        var existing = await db.Payments.SingleOrDefaultAsync(x => x.IdempotencyScopeHash == scopeHash && x.IdempotencyKey == idempotencyKey, ct);
        if (existing is not null)
            return existing.RequestHash == requestHash
                ? PaymentOperationResult<PaymentResponse>.Success(ToResponse(existing))
                : PaymentOperationResult<PaymentResponse>.Failure("IDEMPOTENCY_CONFLICT", "This Idempotency-Key was used for a different payment.");
        var pending = await db.Payments.Where(x => x.OrderId == order.Id &&
            (x.Status == PaymentState.Pending || x.Status == PaymentState.PendingReview) &&
            (!x.ExpiresAtUtc.HasValue || x.ExpiresAtUtc > DateTime.UtcNow)).SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        var validation = ValidatePaymentAmount(order, request.Amount, order.BalanceDue - pending);
        if (validation is not null) return PaymentOperationResult<PaymentResponse>.Failure(validation.Value.Code, validation.Value.Message);

        var paymentId = Guid.NewGuid();
        var reference = "bank_" + paymentId.ToString("N");
        var file = await files.StoreDocumentAsync(order.TenantId, "payment-proofs", paymentId, content, fileName, ct);
        var payment = new Payment { OrderId = order.Id, CustomerId = order.CustomerId, Method = PaymentMethod.BankTransfer,
            Id = paymentId, Provider = "bank-transfer", Reference = reference, PayerReference = request.Reference?.Trim(), IdempotencyKey = idempotencyKey,
            IdempotencyScopeHash = scopeHash, RequestHash = requestHash, Amount = request.Amount,
            Currency = await CurrencyAsync(order.TenantId, ct), Status = PaymentState.PendingReview, ProofUrl = file.Url,
            InitiatedAtUtc = DateTime.UtcNow };
        db.Payments.Add(payment);
        db.PaymentTransactions.Add(new PaymentTransaction { PaymentId = payment.Id, Provider = payment.Provider,
            IdempotencyKey = "proof:" + payment.Id.ToString("N"), EventType = "bank-transfer.proof.uploaded",
            ProviderReference = payment.PayerReference, Amount = payment.Amount, Currency = payment.Currency, RawPayload = "{}",
            State = PaymentTransactionState.Processed, ProcessedAtUtc = DateTime.UtcNow });
        var invoice = await db.Invoices.SingleOrDefaultAsync(x => x.OrderId == order.Id, ct);
        if (invoice is null) await EnsureInvoiceAsync(order, payment.Currency, ct);
        if (order.Status == OrderStatus.PendingPayment)
            await orders.TransitionAsync(order.Id, OrderStatus.PaymentReview, "Bank transfer proof uploaded", customerId, ct);
        AddAudit("payment.proof.uploaded", "Payment", payment.Id, null);
        await db.SaveChangesAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return PaymentOperationResult<PaymentResponse>.Success(ToResponse(payment));
        }
        finally { gate.Release(); }
    }

    public async Task<PaymentOperationResult<PaymentResponse>> ReviewBankTransferAsync(Guid paymentId, bool approve,
        Guid staffUserId, string? note, CancellationToken ct)
    {
        var payment = await db.Payments.SingleOrDefaultAsync(x => x.Id == paymentId && x.Method == PaymentMethod.BankTransfer, ct);
        if (payment is null) return PaymentOperationResult<PaymentResponse>.Failure("PAYMENT_NOT_FOUND", "Payment not found.");
        if (payment.Status != PaymentState.PendingReview)
            return PaymentOperationResult<PaymentResponse>.Failure("PAYMENT_NOT_REVIEWABLE", "This payment is no longer awaiting review.");
        var order = payment.OrderId.HasValue ? await db.Orders.SingleOrDefaultAsync(x => x.Id == payment.OrderId.Value, ct) : null;
        if (order is null) return PaymentOperationResult<PaymentResponse>.Failure("ORDER_NOT_FOUND", "Order not found.");
        if (!branchScope.HasPermission("payments.confirm") || !await branchScope.CanAccessAsync(order.BranchId, ct))
            return PaymentOperationResult<PaymentResponse>.Failure("FORBIDDEN", "Payment confirmation permission is required for this branch.");
        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        if (approve)
        {
            if (payment.Amount > order.BalanceDue)
                return PaymentOperationResult<PaymentResponse>.Failure("AMOUNT_MISMATCH", "Payment exceeds the remaining order balance.");
            var transactionRecord = new PaymentTransaction { PaymentId = payment.Id, Provider = payment.Provider,
                IdempotencyKey = "review-approved:" + payment.Id.ToString("N"), EventType = "bank-transfer.confirmed",
                ProviderReference = payment.PayerReference, Amount = payment.Amount, Currency = payment.Currency,
                RawPayload = JsonSerializer.Serialize(new { note }, JsonOptions), State = PaymentTransactionState.Processed,
                ProcessedAtUtc = DateTime.UtcNow };
            db.PaymentTransactions.Add(transactionRecord);
            payment.ReviewedByUserId = staffUserId; payment.ReviewedAtUtc = DateTime.UtcNow;
            await ApplyConfirmationAsync(payment, order, transactionRecord, staffUserId, ct);
        }
        else
        {
            payment.Status = PaymentState.Rejected; payment.FailureReason = string.IsNullOrWhiteSpace(note) ? "Transfer proof rejected." : note.Trim();
            payment.ReviewedByUserId = staffUserId; payment.ReviewedAtUtc = DateTime.UtcNow;
            var eventKey = "review-rejected:" + payment.Id.ToString("N");
            if (!await db.PaymentTransactions.AnyAsync(x => x.Provider == payment.Provider && x.IdempotencyKey == eventKey, ct))
                db.PaymentTransactions.Add(new PaymentTransaction { PaymentId = payment.Id, Provider = payment.Provider,
                    IdempotencyKey = eventKey, EventType = "bank-transfer.rejected", ProviderReference = payment.PayerReference,
                    Amount = payment.Amount, Currency = payment.Currency, RawPayload = JsonSerializer.Serialize(new { note }, JsonOptions),
                    State = PaymentTransactionState.Processed, ProcessedAtUtc = DateTime.UtcNow });
            if (order.Status == OrderStatus.PaymentReview)
            {
                var transition = await orders.TransitionAsStaffAsync(order.Id, OrderStatus.PendingPayment, "Bank transfer rejected", staffUserId, ct);
                if (transition != OrderTransitionResult.Success)
                    return PaymentOperationResult<PaymentResponse>.Failure("ORDER_TRANSITION_DENIED", "The order could not be returned to pending payment.");
            }
            await QueuePaymentEventAsync("payment-failed", payment, order, payment.FailureReason, ct);
            AddAudit("payment.proof.rejected", "Payment", payment.Id, payment.FailureReason, staffUserId);
            await db.SaveChangesAsync(ct);
        }
        if (transaction is not null) await transaction.CommitAsync(ct);
        return PaymentOperationResult<PaymentResponse>.Success(ToResponse(payment));
    }

    public async Task<BankAccountResponse?> SaveBankAccountAsync(Guid? id, BankAccountRequest request, CancellationToken ct)
    {
        if (currentUser?.ImpersonatedUserId is not null)
            throw new InvalidOperationException("Payment secrets cannot be changed during an impersonation session.");
        var item = id.HasValue ? await db.BankAccounts.SingleOrDefaultAsync(x => x.Id == id.Value, ct) : null;
        if (id.HasValue && item is null) return null;
        item ??= new BankAccount();
        item.BankName = request.BankName.Trim(); item.AccountName = request.AccountName.Trim(); item.AccountNumber = request.AccountNumber.Trim();
        item.BankCode = request.BankCode?.Trim(); item.Currency = request.Currency.Trim().ToUpperInvariant();
        item.Instructions = request.Instructions?.Trim(); item.SortOrder = request.SortOrder; item.IsActive = request.IsActive;
        if (!id.HasValue) db.BankAccounts.Add(item);
        AddAudit("bank-account.saved", "BankAccount", item.Id, null);
        await db.SaveChangesAsync(ct);
        return ToBankAccount(item);
    }

    public async Task<PagedResult<BankAccountResponse>> ListBankAccountsAsync(PageQuery query, CancellationToken ct)
    {
        var rows = db.BankAccounts.AsNoTracking().OrderBy(x => x.SortOrder).ThenBy(x => x.BankName);
        var total = await rows.LongCountAsync(ct);
        var data = await rows.Skip((query.SafePage - 1) * query.SafePageSize).Take(query.SafePageSize).ToListAsync(ct);
        return new(data.Select(ToBankAccount).ToArray(), query.SafePage, query.SafePageSize, total);
    }

    public async Task<PagedResult<PaymentResponse>> ListPaymentsAsync(PageQuery query, CancellationToken ct)
    {
        var allowedBranchIds = branchScope.Apply(db.Branches.AsNoTracking()).Select(x => x.Id);
        var rows = db.Payments.AsNoTracking().Where(x => x.OrderId.HasValue && db.Orders.Any(o => o.Id == x.OrderId && allowedBranchIds.Contains(o.BranchId)))
            .OrderByDescending(x => x.CreatedAt);
        var total = await rows.LongCountAsync(ct);
        var data = await rows.Skip((query.SafePage - 1) * query.SafePageSize).Take(query.SafePageSize).ToListAsync(ct);
        return new(data.Select(ToResponse).ToArray(), query.SafePage, query.SafePageSize, total);
    }

    public async Task<PagedResult<PaymentResponse>> ListPendingBankTransfersAsync(PageQuery query, CancellationToken ct)
    {
        var visibleOrderIds = branchScope.ForUserBranches(db.Orders.AsNoTracking()).Select(x => x.Id);
        var rows = db.Payments.AsNoTracking().Where(x => x.Method == PaymentMethod.BankTransfer &&
            x.Status == PaymentState.PendingReview && x.OrderId.HasValue && visibleOrderIds.Contains(x.OrderId.Value))
            .OrderBy(x => x.CreatedAt);
        var total = await rows.LongCountAsync(ct);
        var data = await rows.Skip((query.SafePage - 1) * query.SafePageSize).Take(query.SafePageSize).ToListAsync(ct);
        return new(data.Select(ToResponse).ToArray(), query.SafePage, query.SafePageSize, total);
    }

    public async Task<PaymentSettingsResponse> GetSettingsAsync(CancellationToken ct)
    {
        var value = await db.TenantSettings.Where(x => x.Key == "DefaultDepositPercent").Select(x => x.Value).FirstOrDefaultAsync(ct);
        return new(decimal.TryParse(value, System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture, out var parsed) && parsed is >= 0 and <= 100 ? parsed : null);
    }

    public async Task<PaymentSettingsResponse> SaveSettingsAsync(PaymentSettingsRequest request, CancellationToken ct)
    {
        if (request.DefaultDepositPercent is < 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(request), "Default deposit percentage must be between 0 and 100.");
        var setting = await db.TenantSettings.SingleOrDefaultAsync(x => x.Key == "DefaultDepositPercent", ct);
        if (request.DefaultDepositPercent.HasValue)
        {
            setting ??= new TenantSetting { Key = "DefaultDepositPercent" };
            setting.Value = request.DefaultDepositPercent.Value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            if (db.Entry(setting).State == EntityState.Detached) db.TenantSettings.Add(setting);
        }
        else if (setting is not null) setting.Value = string.Empty;
        AddAudit("payments.settings.updated", "TenantSetting", setting?.Id, null);
        await db.SaveChangesAsync(ct);
        return await GetSettingsAsync(ct);
    }

    public async Task<PaymentOperationResult<IReadOnlyList<PaymentResponse>>> GetCustomerPaymentsAsync(Guid? customerId,
        string? visitorToken, Guid orderId, CancellationToken ct)
    {
        if (await FindOwnedOrderAsync(orderId, customerId, visitorToken, ct) is null)
            return PaymentOperationResult<IReadOnlyList<PaymentResponse>>.Failure("ORDER_NOT_FOUND", "Order not found.");
        var rows = await db.Payments.AsNoTracking().Where(x => x.OrderId == orderId).OrderByDescending(x => x.CreatedAt).ToListAsync(ct);
        return PaymentOperationResult<IReadOnlyList<PaymentResponse>>.Success(rows.Select(ToResponse).ToArray());
    }

    public async Task<PaymentOperationResult<PaymentDocumentsResponse>> GetDocumentsAsync(Guid? customerId, string? visitorToken,
        Guid orderId, CancellationToken ct)
    {
        var order = await FindOwnedOrderAsync(orderId, customerId, visitorToken, ct);
        if (order is null) return PaymentOperationResult<PaymentDocumentsResponse>.Failure("ORDER_NOT_FOUND", "Order not found.");
        var invoice = await db.Invoices.AsNoTracking().SingleOrDefaultAsync(x => x.OrderId == order.Id, ct);
        var receipts = await db.Receipts.AsNoTracking().Where(x => x.OrderId == order.Id).OrderByDescending(x => x.IssuedAtUtc)
            .Select(x => new PaymentReceiptResponse(x.ReceiptNumber, x.OrderNumberSnapshot, x.CustomerNameSnapshot, x.Amount,
                x.Currency, x.PaymentMethodSnapshot, x.PaymentReferenceSnapshot, x.IssuedAtUtc)).ToListAsync(ct);
        return PaymentOperationResult<PaymentDocumentsResponse>.Success(new(invoice is null ? null : new PaymentInvoiceResponse(
            invoice.InvoiceNumber, invoice.OrderNumberSnapshot, invoice.Subtotal, invoice.DiscountTotal, invoice.CouponCodeSnapshot,
            invoice.DeliveryFee, invoice.TaxTotal,
            invoice.GrandTotal, invoice.Currency, invoice.IssuedAtUtc), receipts));
    }

    public async Task<PaymentOperationResult<CustomerTransactionListResponse>> ListCustomerTransactionsAsync(Guid customerId,
        CustomerTransactionQuery filter, CancellationToken ct)
    {
        var type = filter.Type?.Trim().ToLowerInvariant();
        if (type is not (null or "" or "payment" or "refund" or "wallet"))
            return PaymentOperationResult<CustomerTransactionListResponse>.Failure("INVALID_TRANSACTION_TYPE", "Type must be payment, refund, or wallet.");
        var normalizedStatus = filter.Status?.Trim().ToLowerInvariant();
        var paymentsQuery = db.Payments.AsNoTracking().Where(x => x.CustomerId == customerId);
        if (type is not (null or "" or "payment")) paymentsQuery = paymentsQuery.Where(_ => false);
        if (filter.FromUtc.HasValue) paymentsQuery = paymentsQuery.Where(x => x.CreatedAt >= filter.FromUtc.Value);
        if (filter.ToUtc.HasValue) paymentsQuery = paymentsQuery.Where(x => x.CreatedAt <= filter.ToUtc.Value);
        if (filter.OrderId.HasValue) paymentsQuery = paymentsQuery.Where(x => x.OrderId == filter.OrderId.Value);
        paymentsQuery = normalizedStatus switch
        {
            null or "" => paymentsQuery,
            "successful" or "success" => paymentsQuery.Where(x => x.Status == PaymentState.Confirmed),
            "pending" => paymentsQuery.Where(x => x.Status == PaymentState.Pending),
            "under review" or "underreview" => paymentsQuery.Where(x => x.Status == PaymentState.PendingReview),
            "failed" => paymentsQuery.Where(x => x.Status == PaymentState.Failed || x.Status == PaymentState.Abandoned || x.Status == PaymentState.Rejected),
            _ => paymentsQuery.Where(_ => false)
        };
        var paymentRows = await (from payment in paymentsQuery
                                 join order in db.Orders.AsNoTracking() on payment.OrderId equals order.Id into ordersForPayment
                                 from order in ordersForPayment.DefaultIfEmpty()
                                 select new { Payment = payment, OrderNumber = order == null ? null : order.OrderNumber }).ToListAsync(ct);

        var refundsQuery = from refund in db.RefundRecords.AsNoTracking()
                           join order in db.Orders.AsNoTracking() on refund.OrderId equals order.Id
                           where order.CustomerId == customerId
                           select new { Refund = refund, OrderNumber = order.OrderNumber };
        if (type is not (null or "" or "refund")) refundsQuery = refundsQuery.Where(_ => false);
        if (filter.FromUtc.HasValue) refundsQuery = refundsQuery.Where(x => (x.Refund.UpdatedAt ?? x.Refund.CreatedAt) >= filter.FromUtc.Value);
        if (filter.ToUtc.HasValue) refundsQuery = refundsQuery.Where(x => (x.Refund.UpdatedAt ?? x.Refund.CreatedAt) <= filter.ToUtc.Value);
        if (filter.OrderId.HasValue) refundsQuery = refundsQuery.Where(x => x.Refund.OrderId == filter.OrderId.Value);
        refundsQuery = normalizedStatus switch
        {
            null or "" => refundsQuery,
            "refunded" or "successful" or "success" => refundsQuery.Where(x => x.Refund.Status == RefundRecordStatus.Paid),
            "pending" => refundsQuery.Where(x => x.Refund.Status == RefundRecordStatus.Requested || x.Refund.Status == RefundRecordStatus.Approved || x.Refund.Status == RefundRecordStatus.Processing),
            "requested" => refundsQuery.Where(x => x.Refund.Status == RefundRecordStatus.Requested),
            "approved" => refundsQuery.Where(x => x.Refund.Status == RefundRecordStatus.Approved),
            "processing" => refundsQuery.Where(x => x.Refund.Status == RefundRecordStatus.Processing),
            "failed" => refundsQuery.Where(x => x.Refund.Status == RefundRecordStatus.Failed || x.Refund.Status == RefundRecordStatus.Rejected),
            "rejected" => refundsQuery.Where(x => x.Refund.Status == RefundRecordStatus.Rejected),
            _ => refundsQuery.Where(_ => false)
        };
        var refundRows = await refundsQuery.ToListAsync(ct);

        var walletQuery = from entry in db.WalletTransactions.AsNoTracking()
                          join account in db.WalletAccounts.AsNoTracking() on entry.WalletAccountId equals account.Id
                          join order in db.Orders.AsNoTracking() on entry.OrderId equals order.Id into ordersForWalletEntry
                          from order in ordersForWalletEntry.DefaultIfEmpty()
                          where entry.CustomerId == customerId
                          select new { Entry = entry, Currency = account.Currency, OrderNumber = order == null ? null : order.OrderNumber };
        if (type is not (null or "" or "wallet")) walletQuery = walletQuery.Where(_ => false);
        if (filter.FromUtc.HasValue) walletQuery = walletQuery.Where(x => x.Entry.CreatedAt >= filter.FromUtc.Value);
        if (filter.ToUtc.HasValue) walletQuery = walletQuery.Where(x => x.Entry.CreatedAt <= filter.ToUtc.Value);
        if (filter.OrderId.HasValue) walletQuery = walletQuery.Where(x => x.Entry.OrderId == filter.OrderId.Value);
        if (normalizedStatus is not (null or "" or "successful" or "success")) walletQuery = walletQuery.Where(_ => false);
        var walletRows = await walletQuery.ToListAsync(ct);
        var currency = await CurrencyAsync(db.CurrentTenantId!.Value, ct);

        var rows = paymentRows.Select(x => new CustomerTransactionResponse(x.Payment.Id, "payment",
                x.Payment.Status == PaymentState.Confirmed ? "Successful" : x.Payment.Status == PaymentState.PendingReview ? "Under review" :
                x.Payment.Status == PaymentState.Pending ? "Pending" : "Failed", x.Payment.Reference, x.Payment.Amount,
                x.Payment.Currency, x.Payment.CreatedAt, x.Payment.OrderId, x.OrderNumber,
                x.Payment.Method == PaymentMethod.Gateway && x.Payment.OrderId is null ? "Wallet top-up" : x.Payment.Method.ToString()))
            .Concat(refundRows.Select(x => new CustomerTransactionResponse(x.Refund.Id, "refund",
                x.Refund.Status == RefundRecordStatus.Paid ? "Refunded" : x.Refund.Status is RefundRecordStatus.Rejected or RefundRecordStatus.Failed ? "Failed" : "Pending",
                "REFUND-" + x.Refund.Id, x.Refund.Amount,
                currency,
                x.Refund.UpdatedAt ?? x.Refund.CreatedAt, x.Refund.OrderId, x.OrderNumber, x.Refund.Destination)))
            .Concat(walletRows.Select(x => new CustomerTransactionResponse(x.Entry.Id, "wallet", "Successful", x.Entry.Reference,
                x.Entry.Amount, x.Currency, x.Entry.CreatedAt, x.Entry.OrderId, x.OrderNumber, x.Entry.Type + ": " + x.Entry.Reason)))
            .OrderByDescending(x => x.AtUtc).ToArray();
        var total = rows.Length;
        var page = Math.Clamp(filter.Page, 1, 5000);
        var size = Math.Clamp(filter.PageSize, 1, 100);
        return PaymentOperationResult<CustomerTransactionListResponse>.Success(new(rows.Skip((page - 1) * size).Take(size).ToArray(),
            page, size, total, (int)Math.Ceiling(total / (double)size)));
    }

    public async Task<PaymentOperationResult<CustomerTransactionListResponse>> ListCustomerTransactionsForStaffAsync(Guid customerId,
        CustomerTransactionQuery filter, CancellationToken ct)
    {
        if (!await db.Customers.AnyAsync(x => x.Id == customerId && x.Status == "Active", ct))
            return PaymentOperationResult<CustomerTransactionListResponse>.Failure("CUSTOMER_NOT_FOUND", "Customer not found.");
        return await ListCustomerTransactionsAsync(customerId, filter, ct);
    }

    public async Task<PaymentOperationResult<CustomerTransactionDetailResponse>> GetCustomerTransactionAsync(Guid customerId,
        Guid transactionId, CancellationToken ct)
    {
        var payment = await db.Payments.AsNoTracking().SingleOrDefaultAsync(x => x.Id == transactionId && x.CustomerId == customerId, ct);
        if (payment is not null)
        {
            var orderNumber = payment.OrderId.HasValue
                ? await db.Orders.Where(o => o.Id == payment.OrderId.Value && o.CustomerId == customerId).Select(o => o.OrderNumber).SingleOrDefaultAsync(ct)
                : null;
            var status = payment.Status == PaymentState.Confirmed ? "Successful" : payment.Status == PaymentState.PendingReview ? "Under review" :
                payment.Status == PaymentState.Pending ? "Pending" : "Failed";
            var transaction = new CustomerTransactionResponse(payment.Id, "payment", status, payment.Reference, payment.Amount,
                payment.Currency, payment.CreatedAt, payment.OrderId, orderNumber,
                payment.Method == PaymentMethod.Gateway && payment.OrderId is null ? "Wallet top-up" : payment.Method.ToString());
            var receipt = await db.Receipts.AsNoTracking().Where(x => x.PaymentId == payment.Id).Select(x => x.ReceiptNumber).FirstOrDefaultAsync(ct);
            return PaymentOperationResult<CustomerTransactionDetailResponse>.Success(new(transaction, payment.Method.ToString(), payment.Provider, payment.ProofUrl, receipt));
        }
        var refund = await (from item in db.RefundRecords.AsNoTracking()
                           join order in db.Orders.AsNoTracking() on item.OrderId equals order.Id
                           where item.Id == transactionId && order.CustomerId == customerId
                           select new { item, order }).SingleOrDefaultAsync(ct);
        if (refund is not null)
            return PaymentOperationResult<CustomerTransactionDetailResponse>.Success(new(
                new(refund.item.Id, "refund", refund.item.Status == RefundRecordStatus.Paid ? "Refunded" : refund.item.Status is RefundRecordStatus.Rejected or RefundRecordStatus.Failed ? "Failed" : "Pending",
                    "REFUND-" + refund.item.Id, refund.item.Amount, await CurrencyAsync(refund.item.TenantId, ct),
                    refund.item.UpdatedAt ?? refund.item.CreatedAt, refund.item.OrderId, refund.order.OrderNumber, refund.item.Destination),
                null, null, null, null));
        var wallet = await db.WalletTransactions.AsNoTracking().SingleOrDefaultAsync(x => x.Id == transactionId && x.CustomerId == customerId, ct);
        if (wallet is not null)
            return PaymentOperationResult<CustomerTransactionDetailResponse>.Success(new(
                new(wallet.Id, "wallet", "Successful", wallet.Reference, wallet.Amount,
                    await db.WalletAccounts.Where(x => x.Id == wallet.WalletAccountId).Select(x => x.Currency).SingleAsync(ct),
                    wallet.CreatedAt, wallet.OrderId, wallet.OrderId == null ? null : await db.Orders.Where(x => x.Id == wallet.OrderId).Select(x => x.OrderNumber).SingleOrDefaultAsync(ct),
                    wallet.Type + ": " + wallet.Reason), null, null, null, null));
        return PaymentOperationResult<CustomerTransactionDetailResponse>.Failure("TRANSACTION_NOT_FOUND", "Transaction not found.");
    }

    public async Task<PaymentOperationResult<byte[]>> GetCustomerTransactionReceiptAsync(Guid customerId, Guid transactionId, CancellationToken ct)
    {
        var detail = await GetCustomerTransactionAsync(customerId, transactionId, ct);
        return detail.IsSuccess
            ? PaymentOperationResult<byte[]>.Success(CustomerTransactionPdfBuilder.Build(detail.Value!))
            : PaymentOperationResult<byte[]>.Failure(detail.ErrorCode!, detail.ErrorMessage!);
    }

    public async Task<PaymentOperationResult<WalletSettingsResponse>> GetWalletSettingsAsync(CancellationToken ct) =>
        PaymentOperationResult<WalletSettingsResponse>.Success(new(await IsWalletEnabledAsync(ct)));

    public async Task<PaymentOperationResult<WalletSettingsResponse>> SetWalletEnabledAsync(bool enabled, Guid staffUserId, CancellationToken ct)
    {
        if (!branchScope.HasPermission("payments.manage"))
            return PaymentOperationResult<WalletSettingsResponse>.Failure("FORBIDDEN", "Payment management permission is required.");
        var setting = await db.TenantSettings.SingleOrDefaultAsync(x => x.Key == "StoreCreditEnabled", ct);
        if (setting is null) db.TenantSettings.Add(new TenantSetting { Key = "StoreCreditEnabled", Value = enabled.ToString() });
        else setting.Value = enabled.ToString();
        db.AuditLogs.Add(new AuditLog { TenantId = db.CurrentTenantId, UserId = staffUserId, Action = "wallet.feature-flag.updated",
            Entity = "TenantSetting", EntityId = setting?.Id, At = DateTime.UtcNow,
            AfterJson = JsonSerializer.Serialize(new { enabled }, JsonOptions) });
        await db.SaveChangesAsync(ct);
        return PaymentOperationResult<WalletSettingsResponse>.Success(new(enabled));
    }

    public async Task<int> AbandonExpiredAttemptsAsync(Guid tenantId, CancellationToken ct)
    {
        var expired = await db.Payments.Where(x => x.TenantId == tenantId && x.Status == PaymentState.Pending &&
            x.ExpiresAtUtc.HasValue && x.ExpiresAtUtc <= DateTime.UtcNow).ToListAsync(ct);
        foreach (var payment in expired)
        {
            payment.Status = PaymentState.Abandoned; payment.FailureReason = "Payment attempt expired without confirmation.";
            AddAudit("payment.abandoned", "Payment", payment.Id, payment.FailureReason);
            if (payment.OrderId is Guid orderId && await db.Orders.SingleOrDefaultAsync(x => x.Id == orderId, ct) is { } order)
                await QueuePaymentEventAsync("payment-failed", payment, order, payment.FailureReason, ct);
        }
        await db.SaveChangesAsync(ct);
        return expired.Count;
    }

    private async Task ApplyConfirmationAsync(Payment payment, Order order, PaymentTransaction transactionRecord,
        Guid? staffUserId, CancellationToken ct)
    {
        payment.Status = PaymentState.Confirmed; payment.ConfirmedByUserId = staffUserId;
        payment.ConfirmedAtUtc = DateTime.UtcNow; payment.FailureReason = null;
        transactionRecord.State = PaymentTransactionState.Processed; transactionRecord.ResultCode = "CONFIRMED";
        transactionRecord.ProcessedAtUtc = DateTime.UtcNow;
        var otherConfirmed = await db.Payments.Where(x => x.OrderId == order.Id && x.Id != payment.Id && x.Status == PaymentState.Confirmed)
            .SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        var confirmedTotal = otherConfirmed + payment.Amount;
        if (confirmedTotal > order.GrandTotal)
            throw new InvalidOperationException("Confirmed payments cannot exceed the order total.");
        order.ApplyConfirmedPaymentTotal(confirmedTotal);
        if (order.Status is OrderStatus.PendingPayment or OrderStatus.PaymentReview)
        {
            if (staffUserId.HasValue)
            {
                var transition = await orders.TransitionAsStaffAsync(order.Id, OrderStatus.Confirmed, "Payment confirmed", staffUserId.Value, ct);
                if (transition != OrderTransitionResult.Success) throw new InvalidOperationException("Payment confirmation was blocked by order transition rules.");
            }
            else await orders.TransitionAsync(order.Id, OrderStatus.Confirmed, "Payment confirmed", null, ct);
        }
        var holds = await db.CapacityReservations.Where(x => x.OrderId == order.Id && x.Status == CapacityReservationStatus.Active).ToListAsync(ct);
        foreach (var hold in holds)
        {
            hold.Status = CapacityReservationStatus.Confirmed; hold.ConfirmedAtUtc = DateTime.UtcNow;
        }
        await EnsurePaymentReceiptAsync(payment, order, ct);
        await new LedgerService(db).PostPaymentAsync(payment, ct);
        await QueuePaymentEventAsync("payment-received", payment, order, null, ct);
        AddAudit("payment.confirmed", "Payment", payment.Id, null, staffUserId);
        await db.SaveChangesAsync(ct);
    }

    private async Task EnsurePaymentReceiptAsync(Payment payment, Order order, CancellationToken ct)
    {
        if (await db.Receipts.AnyAsync(x => x.PaymentId == payment.Id, ct)) return;
        var customerName = order.CustomerId.HasValue
            ? await db.Customers.Where(x => x.Id == order.CustomerId.Value).Select(x => x.Name).FirstOrDefaultAsync(ct)
            : order.RecipientName;
        db.Receipts.Add(new Receipt { PaymentId = payment.Id, OrderId = order.Id,
            ReceiptNumber = "RCP-" + payment.Reference, OrderNumberSnapshot = order.OrderNumber,
            CustomerNameSnapshot = customerName ?? "Customer", Amount = payment.Amount, Currency = payment.Currency,
            PaymentMethodSnapshot = payment.Method.ToString(), PaymentReferenceSnapshot = payment.PayerReference ?? payment.Reference,
            IssuedAtUtc = DateTime.UtcNow });
    }

    private async Task EnsureTopUpReceiptAsync(Payment payment, Guid customerId, CancellationToken ct)
    {
        if (await db.Receipts.AnyAsync(x => x.PaymentId == payment.Id, ct)) return;
        var customerName = await db.Customers.Where(x => x.Id == customerId).Select(x => x.Name).SingleAsync(ct);
        db.Receipts.Add(new Receipt { PaymentId = payment.Id, OrderId = null, ReceiptNumber = "RCP-" + payment.Reference,
            OrderNumberSnapshot = "WALLET-TOPUP", CustomerNameSnapshot = customerName, Amount = payment.Amount,
            Currency = payment.Currency, PaymentMethodSnapshot = "WalletTopUp", PaymentReferenceSnapshot = payment.Reference,
            IssuedAtUtc = DateTime.UtcNow });
    }

    private async Task<bool> IsWalletEnabledAsync(CancellationToken ct)
    {
        if (db.CurrentTenantId is Guid tenantId && featureFlags is not null)
            return await featureFlags.IsEnabledAsync(tenantId, "store-credit", ct);
        return bool.TryParse(await db.TenantSettings.AsNoTracking().Where(x => x.Key == "StoreCreditEnabled")
            .Select(x => x.Value).FirstOrDefaultAsync(ct), out var enabled) && enabled;
    }

    private async Task<bool> IsWalletOrPaymentMethodEnabledAsync(string key, bool defaultValue, CancellationToken ct)
    {
        var value = await db.TenantSettings.AsNoTracking().Where(x => x.Key == key).Select(x => x.Value).FirstOrDefaultAsync(ct);
        return value is null ? defaultValue : bool.TryParse(value, out var enabled) && enabled;
    }

    private async Task<WalletAccount> GetOrCreateWalletAccountAsync(Guid customerId, CancellationToken ct)
    {
        var wallet = await db.WalletAccounts.SingleOrDefaultAsync(x => x.CustomerId == customerId, ct);
        if (wallet is not null) return wallet;
        wallet = new WalletAccount { CustomerId = customerId, Currency = await CurrencyAsync(db.CurrentTenantId!.Value, ct) };
        db.WalletAccounts.Add(wallet);
        return wallet;
    }

    private WalletTransaction AddWalletCredit(WalletAccount wallet, Guid customerId, decimal amount, string reason,
        string reference, string idempotencyKey, string requestHash, Guid? orderId, Guid? refundId, Guid? paymentId)
    {
        wallet.Balance = decimal.Round(wallet.Balance + amount, 2, MidpointRounding.AwayFromZero);
        var transaction = new WalletTransaction { WalletAccountId = wallet.Id, CustomerId = customerId, Type = "Credit",
            Reason = reason, Amount = amount, BalanceAfter = wallet.Balance, Reference = reference,
            IdempotencyKey = idempotencyKey, RequestHash = requestHash, OrderId = orderId,
            RefundRecordId = refundId, PaymentId = paymentId };
        db.WalletTransactions.Add(transaction);
        return transaction;
    }

    private static WalletTransactionResponse ToWalletTransaction(WalletTransaction x) =>
        new(x.Id, x.Type, x.Reason, x.Amount, x.BalanceAfter, x.Reference, x.OrderId, x.CreatedAt);

    private async Task QueuePaymentEventAsync(string eventKey, Payment payment, Order order, string? message, CancellationToken ct)
    {
        if (notifications is null || order.CustomerId is not Guid customerId) return;
        var recipient = await db.Customers.Where(x => x.Id == customerId).Select(x => new { x.Name, x.Email }).SingleOrDefaultAsync(ct);
        if (recipient is null) return;
        await notifications.QueueAsync(eventKey, recipient.Email, recipient.Name,
            new Dictionary<string, string?> { ["name"] = recipient.Name, ["orderNumber"] = order.OrderNumber,
                ["amount"] = payment.Amount.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), ["message"] = message,
                ["orderUrl"] = await NotificationLinkBuilder.OrderUrlAsync(db, order.Id, configuration, ct) }, ct,
            eventKey == "payment-received" ? $"payment-received:{payment.Id:N}" : null);
    }

    private async Task<Order?> FindOwnedOrderAsync(Guid orderId, Guid? customerId, string? visitorToken, CancellationToken ct)
    {
        var order = await db.Orders.SingleOrDefaultAsync(x => x.Id == orderId, ct);
        if (order is null) return null;
        if (customerId.HasValue) return order.CustomerId == customerId.Value ? order : null;
        if (string.IsNullOrWhiteSpace(visitorToken) || order.CustomerId.HasValue) return null;
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(visitorToken)));
        return await db.Carts.AnyAsync(x => x.Id == order.SourceCartId && x.VisitorTokenHash == hash, ct) ? order : null;
    }

    private static (string Code, string Message)? ValidatePaymentAmount(Order order, decimal amount, decimal available)
    {
        if (amount <= 0 || decimal.Round(amount, 2) != amount)
            return ("INVALID_PAYMENT_AMOUNT", "Payment amount must be positive and have no more than two decimal places.");
        if (amount > available || amount > order.BalanceDue)
            return ("PAYMENT_EXCEEDS_BALANCE", "Payment amount exceeds the remaining amount due.");
        if (order.AmountPaid == 0m && amount < order.MinimumDepositAmount)
            return ("MINIMUM_DEPOSIT_NOT_MET", "The payment does not meet the minimum deposit for this order.");
        return null;
    }

    private string? BuildScopeHash(Guid? customerId, string? visitorToken)
    {
        if (customerId.HasValue) return Hash($"customer:{db.CurrentTenantId}:{customerId.Value}");
        return string.IsNullOrWhiteSpace(visitorToken) ? null : Hash($"visitor:{db.CurrentTenantId}:{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(visitorToken)))}");
    }

    private async Task EnsureInvoiceAsync(Order order, string currency, CancellationToken ct)
    {
        if (await db.Invoices.AnyAsync(x => x.OrderId == order.Id, ct)) return;
        db.Invoices.Add(new Invoice { OrderId = order.Id, InvoiceNumber = "INV-" + order.OrderNumber,
            OrderNumberSnapshot = order.OrderNumber, Subtotal = order.Subtotal, DiscountTotal = order.DiscountTotal,
            CouponCodeSnapshot = order.CouponCodeSnapshot, DeliveryFee = order.DeliveryFee,
            TaxTotal = order.TaxTotal, GrandTotal = order.GrandTotal, Currency = currency, IssuedAtUtc = DateTime.UtcNow });
    }

    private async Task<string> CurrencyAsync(Guid tenantId, CancellationToken ct) =>
        (await db.Tenants.AsNoTracking().Where(x => x.Id == tenantId).Select(x => x.Currency).SingleAsync(ct)).ToUpperInvariant();

    private async Task<string> ResolveCallbackUrlAsync(CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(configuration["Payments:CallbackUrl"])) return configuration["Payments:CallbackUrl"]!;
        var host = await db.TenantDomains.Where(x => x.IsPrimary).Select(x => x.Host).FirstOrDefaultAsync(ct);
        return $"https://{host ?? "localhost"}/checkout/payment-result";
    }

    private static bool IsSuccessEvent(GatewayWebhookEvent e) =>
        string.Equals(e.Status, "success", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(e.Status, "successful", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(e.EventType, "charge.success", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(e.EventType, "charge.completed", StringComparison.OrdinalIgnoreCase) && string.Equals(e.Status, "successful", StringComparison.OrdinalIgnoreCase);
    private static bool IsAbandoned(GatewayWebhookEvent e) => e.Status.Contains("abandon", StringComparison.OrdinalIgnoreCase) || e.EventType.Contains("abandon", StringComparison.OrdinalIgnoreCase);
    private void AddAudit(string action, string entity, Guid? id, string? detail, Guid? staffUserId = null) => db.AuditLogs.Add(new AuditLog
    {
        TenantId = db.CurrentTenantId, UserId = staffUserId, Action = action, Entity = entity, EntityId = id,
        AfterJson = detail is null ? null : JsonSerializer.Serialize(new { detail }, JsonOptions), At = DateTime.UtcNow
    });
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static PaymentInitiationResponse ToInitiation(Payment p) => new(p.Id, p.Reference, p.Provider, p.Amount,
        p.Currency, p.Status.ToString(), p.PaymentUrl, p.AccessCode, p.ExpiresAtUtc);
    private static PaymentResponse ToResponse(Payment p) => new(p.Id, p.OrderId, p.Amount, p.Currency, p.Method.ToString(),
        p.Provider, p.Reference, p.Status.ToString(), p.ProofUrl, p.InitiatedAtUtc, p.ConfirmedAtUtc);
    private static BankAccountResponse ToBankAccount(BankAccount x) => new(x.Id, x.BankName, x.AccountName, x.AccountNumber,
        x.BankCode, x.Currency, x.Instructions, x.SortOrder, x.IsActive);
}

public sealed record WebhookAcknowledgement(bool Accepted, bool Duplicate, string Code);
public sealed record PaymentInvoiceResponse(string InvoiceNumber, string OrderNumber, decimal Subtotal,
    decimal DiscountTotal, string? CouponCode, decimal DeliveryFee, decimal TaxTotal, decimal GrandTotal, string Currency, DateTime IssuedAtUtc);
public sealed record PaymentDocumentsResponse(PaymentInvoiceResponse? Invoice, IReadOnlyList<PaymentReceiptResponse> Receipts);

public sealed class PaymentAbandonmentJob(IServiceScopeFactory scopeFactory)
{
    public async Task<int> AbandonAllTenantsAsync(CancellationToken ct)
    {
        await using var baseScope = scopeFactory.CreateAsyncScope();
        var baseDb = baseScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var tenantIds = await baseDb.Tenants.AsNoTracking().Select(x => x.Id).ToListAsync(ct);
        var total = 0;
        foreach (var tenantId in tenantIds)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<CakeShop.Infrastructure.Tenancy.TenantContext>().Set(null, tenantId);
            total += await scope.ServiceProvider.GetRequiredService<PaymentsService>().AbandonExpiredAttemptsAsync(tenantId, ct);
        }
        return total;
    }
}
