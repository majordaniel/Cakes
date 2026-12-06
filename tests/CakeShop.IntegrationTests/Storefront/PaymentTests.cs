using System.Text.Json;
using System.Security.Claims;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Storefront;
using CakeShop.Domain.Common;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Storefront;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace CakeShop.IntegrationTests.Storefront;

public sealed class PaymentTests
{
    [Fact]
    public async Task ReplayedWebhookDoesNotDoubleCreditOrIssueAnotherReceipt()
    {
        var fixture = await Fixture.CreateAsync(500m);
        var payload = fixture.Event("charge.success", "success", 500m);
        var first = await fixture.Service.HandleWebhookAsync("paystack", payload, "valid", default);
        var replay = await fixture.Service.HandleWebhookAsync("paystack", payload, "valid", default);

        Assert.True(first.IsSuccess);
        Assert.True(replay.IsSuccess);
        Assert.True(replay.Value!.Duplicate);
        Assert.Equal(500m, fixture.Order.AmountPaid);
        Assert.Equal(500m, fixture.Order.BalanceDue);
        Assert.Equal(OrderPaymentStatus.PartPaid, fixture.Order.PaymentStatus);
        Assert.Equal(OrderStatus.Confirmed, fixture.Order.Status);
        Assert.Single(await fixture.Db.Receipts.ToListAsync());
    }

    [Fact]
    public async Task InvalidWebhookSignatureIsRejectedWithoutRecordingOrCrediting()
    {
        var fixture = await Fixture.CreateAsync(500m);

        var result = await fixture.Service.HandleWebhookAsync("paystack", fixture.Event("charge.success", "success", 500m), "invalid", default);

        Assert.Equal("INVALID_SIGNATURE", result.ErrorCode);
        Assert.Equal(0m, fixture.Order.AmountPaid);
        Assert.Empty(await fixture.Db.PaymentTransactions.ToListAsync());
    }

    [Theory]
    [InlineData("charge.failed", "failed", PaymentState.Failed)]
    [InlineData("charge.abandoned", "abandoned", PaymentState.Abandoned)]
    public async Task FailedAndAbandonedEventsDoNotCreditOrder(string eventType, string status, PaymentState expected)
    {
        var fixture = await Fixture.CreateAsync(500m);

        var result = await fixture.Service.HandleWebhookAsync("paystack", fixture.Event(eventType, status, 500m), "valid", default);

        Assert.True(result.IsSuccess);
        Assert.Equal(expected, fixture.Payment.Status);
        Assert.Equal(0m, fixture.Order.AmountPaid);
        Assert.Equal(OrderPaymentStatus.Unpaid, fixture.Order.PaymentStatus);
        Assert.Empty(await fixture.Db.Receipts.ToListAsync());
    }

    [Fact]
    public async Task ProviderAmountMismatchFailsPaymentWithoutCreditingOrder()
    {
        var fixture = await Fixture.CreateAsync(500m);
        fixture.Gateway.VerificationAmount = 499m;

        var result = await fixture.Service.HandleWebhookAsync("paystack", fixture.Event("charge.success", "success", 500m), "valid", default);

        Assert.True(result.IsSuccess);
        Assert.Equal("AMOUNT_MISMATCH", result.Value!.Code);
        Assert.Equal(PaymentState.Failed, fixture.Payment.Status);
        Assert.Equal(0m, fixture.Order.AmountPaid);
        Assert.Empty(await fixture.Db.Receipts.ToListAsync());
    }

    [Fact]
    public async Task BankTransferProofWaitsForStaffReviewThenConfirmsDepositAndBooking()
    {
        var fixture = await Fixture.CreateAsync(500m);
        fixture.Db.BankAccounts.Add(new BankAccount { BankName = "Demo Bank", AccountName = "Cake Store",
            AccountNumber = "0123456789", Currency = "NGN", IsActive = true });
        await fixture.Db.SaveChangesAsync();

        var uploaded = await fixture.Service.UploadBankTransferProofAsync(fixture.Customer.Id, null, "proof-key",
            new(fixture.Order.Id, 500m, "payer-ref"), new MemoryStream([37, 80, 68, 70, 45]), "proof.pdf", default);

        Assert.True(uploaded.IsSuccess, uploaded.ErrorMessage);
        Assert.Equal(PaymentState.PendingReview.ToString(), uploaded.Value!.Status);
        Assert.Equal(OrderStatus.PaymentReview, fixture.Order.Status);
        Assert.Equal(0m, fixture.Order.AmountPaid);
        var reviewed = await fixture.Service.ReviewBankTransferAsync(uploaded.Value.Id, true, Guid.NewGuid(), "Statement matched", default);

        Assert.True(reviewed.IsSuccess, reviewed.ErrorMessage);
        Assert.Equal(500m, fixture.Order.AmountPaid);
        Assert.Equal(500m, fixture.Order.BalanceDue);
        Assert.Equal(OrderStatus.Confirmed, fixture.Order.Status);
        Assert.Single(await fixture.Db.Receipts.ToListAsync());
        Assert.Equal(CapacityReservationStatus.Confirmed, (await fixture.Db.CapacityReservations.SingleAsync()).Status);
    }

    [Fact]
    public async Task PendingBankTransferInboxReturnsOnlyTransfersAwaitingReview()
    {
        var fixture = await Fixture.CreateAsync(500m);
        fixture.Payment.Method = PaymentMethod.BankTransfer;
        fixture.Payment.Status = PaymentState.PendingReview;
        await fixture.Db.SaveChangesAsync();

        var result = await fixture.Service.ListPendingBankTransfersAsync(new(1, 20), default);

        Assert.Single(result.Items);
        Assert.Equal(fixture.Payment.Id, result.Items[0].Id);
        Assert.Equal(nameof(PaymentMethod.BankTransfer), result.Items[0].Method);
    }

    [Fact]
    public async Task BankTransferReviewServiceDeniesStaffWithoutPermission()
    {
        var fixture = await Fixture.CreateAsync(500m);
        fixture.Payment.Method = PaymentMethod.BankTransfer;
        fixture.Payment.Status = PaymentState.PendingReview;
        fixture.Order.Status = OrderStatus.PaymentReview;
        await fixture.Db.SaveChangesAsync();
        var settings = new ConfigurationBuilder().Build();
        var catalog = new StorefrontCatalogService(fixture.Db);
        var branchService = new StorefrontBranchService(fixture.Db);
        var accessor = new TestHttpContextAccessor { HttpContext = new DefaultHttpContext() };
        var scope = new BranchScope(fixture.Db, new TestUser(), accessor);
        var orderService = new OrderService(fixture.Db, new CartService(fixture.Db, catalog, branchService), catalog,
            branchService, new AvailabilityService(fixture.Db, settings), settings, branchScope: scope);
        var service = new PaymentsService(fixture.Db, [fixture.Gateway], new FakeFileStorage(), orderService, scope, settings);

        var result = await service.ReviewBankTransferAsync(fixture.Payment.Id, true, Guid.NewGuid(), null, default);

        Assert.Equal("FORBIDDEN", result.ErrorCode);
        Assert.Equal(PaymentState.PendingReview, fixture.Payment.Status);
    }

    [Fact]
    public async Task InitiationEnforcesMinimumDepositAndUsesIdempotency()
    {
        var fixture = await Fixture.CreateAsync(500m);

        var belowMinimum = await fixture.Service.InitiateAsync(fixture.Customer.Id, null, "init-low",
            new(fixture.Order.Id, "paystack", 499m), default);
        Assert.Equal("MINIMUM_DEPOSIT_NOT_MET", belowMinimum.ErrorCode);
        var initiated = await fixture.Service.InitiateAsync(fixture.Customer.Id, null, "init-ok",
            new(fixture.Order.Id, "paystack", 500m), default);
        var retry = await fixture.Service.InitiateAsync(fixture.Customer.Id, null, "init-ok",
            new(fixture.Order.Id, "paystack", 500m), default);

        Assert.True(initiated.IsSuccess, initiated.ErrorMessage);
        Assert.True(retry.IsSuccess);
        Assert.Equal(initiated.Value!.PaymentId, retry.Value!.PaymentId);
        Assert.Single(await fixture.Db.Invoices.ToListAsync());
    }

    [Fact]
    public async Task CustomerCanPayTheRemainingBalanceAndOnlyConfirmedGatewayFundsChangePaidTotal()
    {
        var fixture = await Fixture.CreateAsync(500m);
        fixture.Payment.Status = PaymentState.Failed;
        await fixture.Db.SaveChangesAsync();
        var started = await fixture.Service.PayCustomerOrderAsync(fixture.Customer.Id, fixture.Order.Id, "balance-pay-1",
            new("Gateway", "paystack", 1000m), default);
        Assert.True(started.IsSuccess, started.ErrorMessage);
        Assert.Equal(0m, fixture.Order.AmountPaid);
        Assert.NotNull(started.Value!.Gateway!.PaymentUrl);
        fixture.Gateway.VerificationAmount = 1000m;
        var payload = JsonSerializer.Serialize(new { @event = "charge.success", data = new
        {
            reference = started.Value.Gateway.Reference, id = "balance-webhook", amount = 1000m, currency = "NGN", status = "success"
        }});
        var confirmed = await fixture.Service.HandleWebhookAsync("paystack", payload, "valid", default);
        Assert.True(confirmed.IsSuccess);
        Assert.Equal(1000m, fixture.Order.AmountPaid);
        Assert.Equal(0m, fixture.Order.BalanceDue);
        Assert.Equal(OrderPaymentStatus.Paid, fixture.Order.PaymentStatus);
        Assert.Equal(PaymentState.Confirmed, (await fixture.Db.Payments.SingleAsync(x => x.Id == started.Value.Gateway.PaymentId)).Status);
    }

    [Fact]
    public async Task FailedPaymentCanBeRetriedAsANewIdempotentAttempt()
    {
        var fixture = await Fixture.CreateAsync(500m);
        fixture.Payment.Status = PaymentState.Failed;
        await fixture.Db.SaveChangesAsync();
        var first = await fixture.Service.PayCustomerOrderAsync(fixture.Customer.Id, fixture.Order.Id, "retry-old",
            new("Gateway", "paystack", 500m), default);
        Assert.True(first.IsSuccess, first.ErrorMessage);
        var firstPayment = await fixture.Db.Payments.SingleAsync(x => x.Id == first.Value!.Gateway!.PaymentId);
        firstPayment.Status = PaymentState.Failed;
        await fixture.Db.SaveChangesAsync();
        var retry = await fixture.Service.PayCustomerOrderAsync(fixture.Customer.Id, fixture.Order.Id, "retry-new",
            new("Gateway", "paystack", 500m), default);
        Assert.True(retry.IsSuccess, retry.ErrorMessage);
        Assert.NotEqual(firstPayment.Id, retry.Value!.Gateway!.PaymentId);
        Assert.Equal(0m, fixture.Order.AmountPaid);
    }

    [Fact]
    public async Task CustomerProofIsAttachedToExistingAttemptAndMovesOrderToReviewWithoutCreditingBalance()
    {
        var fixture = await Fixture.CreateAsync(500m);
        fixture.Payment.Status = PaymentState.Failed;
        fixture.Db.BankAccounts.Add(new BankAccount { BankName = "Demo Bank", AccountName = "Cake Store",
            AccountNumber = "0123456789", Currency = "NGN", IsActive = true });
        await fixture.Db.SaveChangesAsync();
        var started = await fixture.Service.PayCustomerOrderAsync(fixture.Customer.Id, fixture.Order.Id, "bank-start-1",
            new("BankTransfer", Amount: 500m), default);
        Assert.True(started.IsSuccess, started.ErrorMessage);
        var proof = await fixture.Service.UploadCustomerPaymentProofAsync(fixture.Customer.Id, started.Value!.Payment!.Id,
            "proof-upload-1", "payer-123", new MemoryStream([37, 80, 68, 70, 45]), "proof.pdf", default);
        Assert.True(proof.IsSuccess, proof.ErrorMessage);
        Assert.Equal(PaymentState.PendingReview.ToString(), proof.Value!.Status);
        Assert.NotNull(proof.Value.ProofUrl);
        Assert.Equal(OrderStatus.PaymentReview, fixture.Order.Status);
        Assert.Equal(0m, fixture.Order.AmountPaid);
        Assert.Equal(1000m, fixture.Order.BalanceDue);
    }

    [Fact]
    public async Task RefundsAreIncludedInUnifiedCustomerTransactionHistory()
    {
        var fixture = await Fixture.CreateAsync(500m);
        var refund = new RefundRecord { OrderId = fixture.Order.Id, PaymentId = fixture.Payment.Id,
            Amount = 125m, Reason = "Approved refund", Status = RefundRecordStatus.Paid };
        fixture.Db.RefundRecords.Add(refund);
        await fixture.Db.SaveChangesAsync();
        var history = await fixture.Service.ListCustomerTransactionsAsync(fixture.Customer.Id,
            new("refund", "Refunded", null, null, fixture.Order.Id, 1, 20), default);
        Assert.True(history.IsSuccess, history.ErrorMessage);
        var item = Assert.Single(history.Value!.Items);
        Assert.Equal(refund.Id, item.Id);
        Assert.Equal(125m, item.Amount);
        Assert.Equal(fixture.Order.OrderNumber, item.OrderNumber);
    }

    [Fact]
    public async Task WalletPaymentsDebitBalanceAndStaffGoodwillCreditAddsReasonedLedgerEntry()
    {
        var fixture = await Fixture.CreateAsync(100m);
        fixture.Payment.Status = PaymentState.Failed;
        fixture.Db.TenantSettings.Add(new TenantSetting { Key = "StoreCreditEnabled", Value = "true" });
        var wallet = new WalletAccount { CustomerId = fixture.Customer.Id, Balance = 800m, Currency = "NGN" };
        fixture.Db.WalletAccounts.Add(wallet);
        await fixture.Db.SaveChangesAsync();
        var paid = await fixture.Service.PayCustomerOrderAsync(fixture.Customer.Id, fixture.Order.Id, "wallet-order-1",
            new("Wallet", Amount: 300m), default);
        Assert.True(paid.IsSuccess, paid.ErrorMessage);
        Assert.Equal(300m, fixture.Order.AmountPaid);
        Assert.Equal(500m, wallet.Balance);
        var goodwill = await fixture.Service.CreditGoodwillAsync(fixture.Customer.Id, 100m, "Apology for delayed response",
            "goodwill-1", Guid.NewGuid(), default);
        Assert.True(goodwill.IsSuccess, goodwill.ErrorMessage);
        Assert.Equal("GoodwillCredit", goodwill.Value!.Reason);
        Assert.Equal(600m, wallet.Balance);
        Assert.Equal(1, await fixture.Db.WalletTransactions.CountAsync(x => x.Type == "Debit"));
        Assert.Equal(1, await fixture.Db.WalletTransactions.CountAsync(x => x.Type == "Credit"));
        Assert.Contains(await fixture.Db.AuditLogs.ToListAsync(), x => x.Action == "wallet.goodwill-credit");
    }

    [Fact]
    public async Task RefundToStoreCreditIsCreditedExactlyOnceToTheTenantWallet()
    {
        var fixture = await Fixture.CreateAsync(100m);
        fixture.Db.TenantSettings.Add(new TenantSetting { Key = "StoreCreditEnabled", Value = "true" });
        var refund = new RefundRecord { OrderId = fixture.Order.Id, PaymentId = fixture.Payment.Id, Amount = 175m,
            Reason = "Store credit refund", Destination = "StoreCredit", Status = RefundRecordStatus.Paid };
        fixture.Db.RefundRecords.Add(refund);
        await fixture.Db.SaveChangesAsync();

        await fixture.Service.CreditRefundToWalletAsync(refund, Guid.NewGuid(), default);
        await fixture.Service.CreditRefundToWalletAsync(refund, Guid.NewGuid(), default);

        Assert.Equal(175m, (await fixture.Db.WalletAccounts.SingleAsync()).Balance);
        Assert.Equal(1, await fixture.Db.WalletTransactions.CountAsync(x => x.RefundRecordId == refund.Id));
    }

    [Fact]
    public async Task GatewayWalletTopUpIsCreditedOnlyAfterVerifiedWebhook()
    {
        var fixture = await Fixture.CreateAsync(100m);
        fixture.Db.TenantSettings.Add(new TenantSetting { Key = "StoreCreditEnabled", Value = "true" });
        await fixture.Db.SaveChangesAsync();
        var topUp = await fixture.Service.InitiateWalletTopUpAsync(fixture.Customer.Id, "topup-1",
            new("paystack", 250m), default);
        Assert.True(topUp.IsSuccess, topUp.ErrorMessage);
        Assert.Equal(0m, (await fixture.Service.GetCustomerWalletAsync(fixture.Customer.Id, default)).Value!.Balance);
        fixture.Gateway.VerificationAmount = 250m;
        var payload = JsonSerializer.Serialize(new { @event = "charge.success", data = new
        {
            reference = topUp.Value!.Payment.Reference, id = "topup-webhook", amount = 250m, currency = "NGN", status = "success"
        }});

        var confirmed = await fixture.Service.HandleWebhookAsync("paystack", payload, "valid", default);

        Assert.True(confirmed.IsSuccess, confirmed.ErrorMessage);
        Assert.Equal(250m, (await fixture.Service.GetCustomerWalletAsync(fixture.Customer.Id, default)).Value!.Balance);
        Assert.Single(await fixture.Db.WalletTransactions.Where(x => x.Reason == "TopUp").ToListAsync());
        var receipt = await fixture.Service.GetCustomerTransactionReceiptAsync(fixture.Customer.Id, topUp.Value.Payment.PaymentId, default);
        Assert.True(receipt.IsSuccess, receipt.ErrorMessage);
        Assert.StartsWith("%PDF-1.4", System.Text.Encoding.ASCII.GetString(receipt.Value!));
    }

    [Fact]
    public async Task WalletAndWalletTransactionsCannotBeReadAcrossTenantBoundaries()
    {
        var fixture = await Fixture.CreateAsync(500m);
        fixture.Db.TenantSettings.Add(new TenantSetting { Key = "StoreCreditEnabled", Value = "true" });
        fixture.Db.WalletAccounts.Add(new WalletAccount { CustomerId = fixture.Customer.Id, Balance = 90m });
        await fixture.Db.SaveChangesAsync();
        var firstTenantId = fixture.Db.CurrentTenantId!.Value;
        var secondTenantId = Guid.NewGuid();
        fixture.Tenant.Set("second-payments.local", secondTenantId);
        var foreignStore = new Tenant { Id = secondTenantId, Name = "Second Store", Slug = "second-store", Currency = "NGN" };
        var foreignCustomer = new Customer { Name = "Other tenant customer", Email = "other@example.test" };
        fixture.Db.AddRange(foreignStore, foreignCustomer, new TenantSetting { Key = "StoreCreditEnabled", Value = "true" },
            new WalletAccount { CustomerId = foreignCustomer.Id, Balance = 500m });
        await fixture.Db.SaveChangesAsync();
        fixture.Tenant.Set("payments.local", firstTenantId);
        Assert.Empty(await fixture.Db.WalletAccounts.Where(x => x.CustomerId == foreignCustomer.Id).ToListAsync());
        Assert.Empty(await fixture.Db.WalletTransactions.ToListAsync());
        Assert.Equal("CUSTOMER_NOT_FOUND", (await fixture.Service.GetCustomerWalletAsync(foreignCustomer.Id, default)).ErrorCode);
    }

    [Fact]
    public async Task PaymentEntitiesAreTenantFiltered()
    {
        var fixture = await Fixture.CreateAsync(500m);
        fixture.Db.PaymentTransactions.Add(new PaymentTransaction { PaymentId = fixture.Payment.Id, Provider = "paystack",
            IdempotencyKey = "event", EventType = "test", RawPayload = "{}" });
        fixture.Db.Receipts.Add(new Receipt { PaymentId = fixture.Payment.Id, OrderId = fixture.Order.Id,
            ReceiptNumber = "RCP-1", OrderNumberSnapshot = fixture.Order.OrderNumber, CustomerNameSnapshot = "Tester",
            Amount = 1m, Currency = "NGN", PaymentMethodSnapshot = "Gateway", PaymentReferenceSnapshot = fixture.Payment.Reference });
        fixture.Db.Invoices.Add(new Invoice { OrderId = fixture.Order.Id, InvoiceNumber = "INV-1",
            OrderNumberSnapshot = fixture.Order.OrderNumber, Currency = "NGN" });
        fixture.Db.BankAccounts.Add(new BankAccount { BankName = "Demo", AccountName = "Store", AccountNumber = "123" });
        var wallet = new WalletAccount { CustomerId = fixture.Customer.Id, Balance = 10m, Currency = "NGN" };
        fixture.Db.WalletAccounts.Add(wallet);
        fixture.Db.WalletTransactions.Add(new WalletTransaction { WalletAccountId = wallet.Id, CustomerId = fixture.Customer.Id,
            Type = "Credit", Reason = "Test", Amount = 10m, BalanceAfter = 10m, Reference = "WALLET-1",
            IdempotencyKey = "wallet-filter-test", RequestHash = "wallet-filter-test-hash" });
        await fixture.Db.SaveChangesAsync();
        fixture.Tenant.Set("other.local", Guid.NewGuid());

        Assert.Empty(await fixture.Db.Payments.ToListAsync());
        Assert.Empty(await fixture.Db.PaymentTransactions.ToListAsync());
        Assert.Empty(await fixture.Db.Receipts.ToListAsync());
        Assert.Empty(await fixture.Db.Invoices.ToListAsync());
        Assert.Empty(await fixture.Db.BankAccounts.ToListAsync());
        Assert.Empty(await fixture.Db.WalletAccounts.ToListAsync());
        Assert.Empty(await fixture.Db.WalletTransactions.ToListAsync());
        foreach (var entity in fixture.Db.Model.GetEntityTypes().Where(x => typeof(ITenantEntity).IsAssignableFrom(x.ClrType)))
            Assert.NotNull(entity.GetQueryFilter());
    }

    private sealed class Fixture(TenantContext tenant, AppDbContext db, Order order, Payment payment, Customer customer, FakeGateway gateway)
    {
        public TenantContext Tenant { get; } = tenant;
        public AppDbContext Db { get; } = db;
        public Order Order { get; } = order;
        public Payment Payment { get; } = payment;
        public Customer Customer { get; } = customer;
        public FakeGateway Gateway { get; } = gateway;
        public PaymentsService Service { get; } = BuildService(db, gateway);
        public string Event(string eventType, string status, decimal amount) => JsonSerializer.Serialize(new
        {
            @event = eventType,
            data = new { reference = Payment.Reference, id = "gateway-tx-1", amount, currency = "NGN", status }
        });

        public static async Task<Fixture> CreateAsync(decimal minimumDeposit)
        {
            var tenantId = Guid.NewGuid(); var tenant = new TenantContext(); tenant.Set("payments.local", tenantId);
            var dbName = $"payments-{Guid.NewGuid():N}";
            var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(dbName).Options;
            var db = new AppDbContext(options, tenant, new TestUser());
            var store = new Tenant { Id = tenantId, Name = "Payment Store", Slug = "payment-store", Currency = "NGN" };
            var branch = new Branch { Name = "Central", Code = "CENTRAL" };
            var customer = new Customer { Name = "Payment Customer", Email = "customer@example.test" };
            var cart = new Cart { BranchId = branch.Id, CustomerId = customer.Id, FulfilmentType = "pickup" };
            var order = new Order { OrderNumber = "CC-2026-000001", IdempotencyKey = "order-key", IdempotencyScopeHash = "order-scope",
                CheckoutRequestHash = "request-hash", CustomerId = customer.Id, SourceCartId = cart.Id, BranchId = branch.Id,
                FulfilmentType = "pickup", RequestedDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), TimeSlotId = Guid.NewGuid(),
                Status = OrderStatus.PendingPayment, GrandTotal = 1000m, MinimumDepositAmount = minimumDeposit };
            order.ApplyConfirmedPaymentTotal(0m);
            var payment = new Payment { OrderId = order.Id, CustomerId = customer.Id, Method = PaymentMethod.Gateway,
                Provider = "paystack", Reference = "payment-reference", IdempotencyKey = "seed-key", IdempotencyScopeHash = "seed-scope",
                RequestHash = "request-hash", Amount = 500m, Currency = "NGN", Status = PaymentState.Pending };
            var hold = new CapacityReservation { OrderId = order.Id, BranchId = branch.Id, TimeSlotId = order.TimeSlotId,
                RequestedDate = order.RequestedDate, ProductionUnits = 1, OrderCount = 1,
                ExpiresAtUtc = DateTime.UtcNow.AddMinutes(15), Status = CapacityReservationStatus.Active };
            db.AddRange(store, branch, customer, cart, order, payment, hold);
            await db.SaveChangesAsync();
            var gateway = new FakeGateway();
            return new Fixture(tenant, db, order, payment, customer, gateway);
        }

        private static PaymentsService BuildService(AppDbContext db, FakeGateway gateway)
        {
            var catalog = new StorefrontCatalogService(db); var branchService = new StorefrontBranchService(db);
            var options = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>()).Build();
            var httpContext = new DefaultHttpContext();
            httpContext.User = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim("permission", "payments.confirm"), new Claim("permission", "payments.manage"), new Claim("permission", "branches.view-all")
            }, "test"));
            var branchScope = new BranchScope(db, new TestUser(), new TestHttpContextAccessor { HttpContext = httpContext });
            var orderService = new OrderService(db, new CartService(db, catalog, branchService), catalog, branchService,
                new AvailabilityService(db, options), options, branchScope: branchScope);
            return new PaymentsService(db, [gateway], new FakeFileStorage(), orderService, branchScope, options);
        }
    }

    private sealed class FakeGateway : IPaymentGateway
    {
        public string Provider => "paystack";
        public bool IsConfigured => true;
        public decimal VerificationAmount { get; set; } = 500m;
        public Task<GatewayInitiationResult> InitiateAsync(GatewayInitiationRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(new GatewayInitiationResult(true, "https://gateway.example/pay", "access-code", request.Reference));
        public Task<GatewayVerificationResult> VerifyAsync(string reference, string? providerTransactionId, CancellationToken cancellationToken) =>
            Task.FromResult(new GatewayVerificationResult(true, "success", reference, VerificationAmount, "NGN", providerTransactionId));
        public Task<GatewayRefundResult> RefundAsync(string reference, string? providerTransactionId, decimal amount,
            string currency, string idempotencyKey, CancellationToken cancellationToken) =>
            Task.FromResult(new GatewayRefundResult(true, "refund-reference"));
        public bool VerifyWebhookSignature(string rawBody, string? signature) => signature == "valid";
        public GatewayWebhookEvent? ParseWebhook(string rawBody)
        {
            try
            {
                using var doc = JsonDocument.Parse(rawBody); var root = doc.RootElement; var data = root.GetProperty("data");
                var type = root.GetProperty("event").GetString()!; var id = data.GetProperty("id").ToString();
                return new GatewayWebhookEvent($"{type}:{id}", type, data.GetProperty("reference").GetString()!, id,
                    data.GetProperty("amount").GetDecimal(), data.GetProperty("currency").GetString()!,
                    data.GetProperty("status").GetString()!, rawBody);
            }
            catch (JsonException) { return null; }
        }
    }

    private sealed class FakeFileStorage : IFileStorage
    {
        public Task<StoredImageVariants> StoreImageAsync(Guid tenantId, string collection, Guid ownerId, Stream content, string originalFileName, CancellationToken cancellationToken) =>
            Task.FromResult(new StoredImageVariants("image", "/thumb.webp", "/medium.webp", "/large.webp"));
        public Task<StoredImageVariants> CopyImageAsync(Guid tenantId, string collection, Guid sourceOwnerId, Guid destinationOwnerId, string storageKey, CancellationToken cancellationToken) =>
            Task.FromResult(new StoredImageVariants("image", "/thumb.webp", "/medium.webp", "/large.webp"));
        public Task DeleteImageAsync(Guid tenantId, string storageKey, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<StoredFile> StoreDocumentAsync(Guid tenantId, string collection, Guid ownerId, Stream content, string originalFileName, CancellationToken cancellationToken) =>
            Task.FromResult(new StoredFile($"tenants/{tenantId:N}/payments/{ownerId:N}/proof.pdf", $"/uploads/tenants/{tenantId:N}/payments/{ownerId:N}/proof.pdf", "proof.pdf", "application/pdf", 5));
    }
    private sealed class TestHttpContextAccessor : IHttpContextAccessor { public HttpContext? HttpContext { get; set; } }
    private sealed class TestUser : ICurrentUser { public string? UserId => null; }
}
