using System.Security.Claims;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Storefront;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure.Finance;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Storefront;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CakeShop.IntegrationTests.Finance;

public sealed class RefundWorkflowTests
{
    [Fact]
    public async Task DiscountedOrderRefundCanOnlyReturnTheNetConfirmedPayment()
    {
        var fixture = await CreateFixtureAsync(800m);
        fixture.Order.Subtotal = 1000m;
        fixture.Order.DiscountTotal = 200m;
        fixture.Order.GrandTotal = 800m;
        var invoice = await fixture.Db.Invoices.SingleAsync(x => x.OrderId == fixture.Order.Id);
        invoice.Subtotal = 1000m; invoice.DiscountTotal = 200m; invoice.CouponCodeSnapshot = "CAKE20"; invoice.GrandTotal = 800m;
        await fixture.Db.SaveChangesAsync();
        var service = BuildService(fixture.Db, Guid.NewGuid(), fixture.OrderService).Service;

        var netRefund = await service.RequestAsync(new(fixture.Order.Id, fixture.Payment.Id, 800m, "Discounted order refund", "OriginalPaymentMethod", "discount-refund"), null, default);
        var overRefund = await service.RequestAsync(new(fixture.Order.Id, fixture.Payment.Id, 0.01m, "Over net payment", "OriginalPaymentMethod", "discount-over"), null, default);

        Assert.True(netRefund.IsSuccess, netRefund.ErrorMessage);
        Assert.Equal("OVER_REFUND", overRefund.ErrorCode);
    }

    [Fact]
    public async Task ApprovalRoutesByThresholdAndBlocksRequesterFromApprovingOwnRefund()
    {
        var fixture = await CreateFixtureAsync(250m);
        await SetTenantSettingAsync(fixture.Db, "RefundOwnerApprovalThreshold", "100");
        var requesterId = Guid.NewGuid(); var financeId = Guid.NewGuid(); var ownerId = Guid.NewGuid();
        await AddStaffRoleAsync(fixture.Db, requesterId, "finance-manager");
        await AddStaffRoleAsync(fixture.Db, financeId, "finance-manager");
        await AddStaffRoleAsync(fixture.Db, ownerId, "business-owner");
        await fixture.Db.SaveChangesAsync();
        var finance = BuildService(fixture.Db, financeId, fixture.OrderService);
        var request = await finance.Service.RequestAsync(new(fixture.Order.Id, fixture.Payment.Id, 150m, "Cancellation", "OriginalPaymentMethod", "refund-1"), requesterId, default);
        Assert.True(request.IsSuccess, request.ErrorMessage);

        var selfApprover = BuildService(fixture.Db, requesterId, fixture.OrderService);
        var selfApproval = await selfApprover.Service.ApproveAsync(request.Value!.Id, "decision-self", null, requesterId, default);
        Assert.Equal("SELF_APPROVAL_BLOCKED", selfApproval.ErrorCode);
        var financeDecision = await finance.Service.ApproveAsync(request.Value.Id, "decision-finance", null, financeId, default);
        Assert.Equal("OWNER_APPROVAL_REQUIRED", financeDecision.ErrorCode);
        var owner = BuildService(fixture.Db, ownerId, fixture.OrderService);
        var ownerDecision = await owner.Service.ApproveAsync(request.Value.Id, "decision-owner", null, ownerId, default);
        Assert.True(ownerDecision.IsSuccess, ownerDecision.ErrorMessage);
        Assert.Equal(nameof(RefundRecordStatus.Approved), ownerDecision.Value!.Status);
    }

    [Fact]
    public async Task RefundRequestsAreIdempotentAndCannotExceedConfirmedPaymentRemainder()
    {
        var fixture = await CreateFixtureAsync(100m);
        var staffId = Guid.NewGuid();
        var service = BuildService(fixture.Db, staffId, fixture.OrderService).Service;
        var body = new RefundRequest(fixture.Order.Id, fixture.Payment.Id, 75m, "Partial refund", "OriginalPaymentMethod", "same-key");
        var first = await service.RequestAsync(body, staffId, default);
        var replay = await service.RequestAsync(body, staffId, default);
        var over = await service.RequestAsync(body with { Amount = 30m, IdempotencyKey = "over-key" }, staffId, default);

        Assert.True(first.IsSuccess, first.ErrorMessage);
        Assert.Equal(first.Value!.Id, replay.Value!.Id);
        Assert.Equal("OVER_REFUND", over.ErrorCode);
        Assert.Single(await fixture.Db.RefundRecords.ToListAsync());
    }

    [Fact]
    public async Task GatewayFailureCanBeRetriedAndPaidRefundUpdatesPaymentStatus()
    {
        var fixture = await CreateFixtureAsync(200m);
        await SetTenantSettingAsync(fixture.Db, "RefundOwnerApprovalThreshold", "1000");
        var requesterId = Guid.NewGuid(); var financeId = Guid.NewGuid();
        await AddStaffRoleAsync(fixture.Db, financeId, "finance-manager");
        var fake = new FakeGateway { FailNextRefund = true };
        var requester = BuildService(fixture.Db, requesterId, fixture.OrderService, fake).Service;
        var requested = await requester.RequestAsync(new(fixture.Order.Id, fixture.Payment.Id, 50m, "Quality issue", "OriginalPaymentMethod", "gateway-refund"), requesterId, default);
        Assert.True(requested.IsSuccess, requested.ErrorMessage);
        var finance = BuildService(fixture.Db, financeId, fixture.OrderService, fake).Service;
        var approved = await finance.ApproveAsync(requested.Value!.Id, "gateway-approve", null, financeId, default);
        Assert.True(approved.IsSuccess, approved.ErrorMessage);
        var failed = await finance.ExecuteAsync(approved.Value!.Id, new("Gateway"), "execute-1", financeId, default);
        Assert.Equal("GATEWAY_REFUND_FAILED", failed.ErrorCode);
        var paid = await finance.ExecuteAsync(approved.Value.Id, new("Gateway"), "execute-2", financeId, default, retry: true);

        Assert.True(paid.IsSuccess, paid.ErrorMessage);
        Assert.Equal(nameof(RefundRecordStatus.Paid), paid.Value!.Status);
        Assert.Equal(OrderPaymentStatus.PartRefunded, fixture.Order.PaymentStatus);
        Assert.Equal(2, fake.RefundCalls);
    }

    [Fact]
    public async Task ManualCashRefundRequiresAndStoresReference()
    {
        var fixture = await CreateFixtureAsync(125m);
        await SetTenantSettingAsync(fixture.Db, "RefundOwnerApprovalThreshold", "1000");
        var requesterId = Guid.NewGuid(); var financeId = Guid.NewGuid();
        await AddStaffRoleAsync(fixture.Db, financeId, "finance-manager");
        var requester = BuildService(fixture.Db, requesterId, fixture.OrderService).Service;
        var requested = await requester.RequestAsync(new(fixture.Order.Id, fixture.Payment.Id, 25m, "Cash return", "OriginalPaymentMethod", "cash-refund"), requesterId, default);
        var finance = BuildService(fixture.Db, financeId, fixture.OrderService).Service;
        var approved = await finance.ApproveAsync(requested.Value!.Id, "cash-approve", null, financeId, default);
        Assert.True(approved.IsSuccess, approved.ErrorMessage);
        var executed = await finance.ExecuteAsync(approved.Value!.Id, new("Cash", "CASH-REF-302"), "cash-execute", financeId, default);

        Assert.True(executed.IsSuccess, executed.ErrorMessage);
        Assert.Equal("CASH-REF-302", executed.Value!.ExecutionReference);
        Assert.Equal("Cash", executed.Value.ExecutionMethod);
        Assert.Equal(OrderPaymentStatus.PartRefunded, fixture.Order.PaymentStatus);
    }

    [Fact]
    public async Task StoreCreditRefundCreditsWalletOnceAndTenantCannotReadForeignRefund()
    {
        var fixture = await CreateFixtureAsync(200m);
        await SetTenantSettingAsync(fixture.Db, "RefundOwnerApprovalThreshold", "1000");
        fixture.Db.TenantSettings.Add(new TenantSetting { Key = "StoreCreditEnabled", Value = "true" });
        var requesterId = Guid.NewGuid(); var financeId = Guid.NewGuid();
        await AddStaffRoleAsync(fixture.Db, financeId, "finance-manager");
        await fixture.Db.SaveChangesAsync();
        var requester = BuildService(fixture.Db, requesterId, fixture.OrderService).Service;
        var requested = await requester.RequestAsync(new(fixture.Order.Id, fixture.Payment.Id, 40m, "Credit customer", "StoreCredit", "wallet-refund"), requesterId, default);
        var finance = BuildService(fixture.Db, financeId, fixture.OrderService).Service;
        var approved = await finance.ApproveAsync(requested.Value!.Id, "wallet-approve", null, financeId, default);
        var paid = await finance.ExecuteAsync(approved.Value!.Id, new("StoreCredit"), "wallet-execute", financeId, default);
        var duplicate = await finance.ExecuteAsync(approved.Value.Id, new("StoreCredit"), "wallet-execute", financeId, default);

        Assert.True(paid.IsSuccess, paid.ErrorMessage);
        Assert.True(duplicate.IsSuccess, duplicate.ErrorMessage);
        Assert.Single(await fixture.Db.WalletTransactions.Where(x => x.RefundRecordId == paid.Value!.Id).ToListAsync());

        var foreignTenant = new TenantContext(); foreignTenant.Set("foreign-refunds.local", Guid.NewGuid());
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(fixture.DatabaseName).Options;
        await using var foreignDb = new AppDbContext(options, foreignTenant, new TestUser(Guid.NewGuid()));
        var foreign = BuildService(foreignDb, Guid.NewGuid(), fixture.OrderService).Service;
        Assert.Null(await foreign.GetAsync(paid.Value!.Id, default));
        Assert.Empty((await foreign.ListAsync(null, 1, 20, default)).Items);
    }

    private static async Task<TestFixture> CreateFixtureAsync(decimal paidAmount)
    {
        var fixture = await CakeShop.IntegrationTests.Storefront.OrderCreationTests.Fixture.CreateAsync();
        var customer = fixture.Customers[0];
        Assert.True((await fixture.Carts.AddItemAsync(customer.Id, null, fixture.AddRequest(), default)).IsSuccess);
        var checkout = await fixture.Orders.CheckoutAsync(customer.Id, null, "refund-order-" + Guid.NewGuid().ToString("N"), fixture.Request, default);
        Assert.True(checkout.IsSuccess, checkout.ErrorMessage);
        var order = await fixture.Db.Orders.SingleAsync(x => x.Id == checkout.Value!.Id);
        fixture.Db.TenantSettings.Add(new TenantSetting { Key = "RefundOwnerApprovalThreshold", Value = "1000" });
        order.ApplyConfirmedPaymentTotal(paidAmount);
        var payment = new Payment { OrderId = order.Id, CustomerId = customer.Id, Method = PaymentMethod.Gateway,
            Provider = "test-gateway", Reference = "PAY-" + Guid.NewGuid().ToString("N"), PayerReference = "provider-transaction-1",
            IdempotencyKey = "payment-" + Guid.NewGuid().ToString("N"), IdempotencyScopeHash = "test-scope",
            RequestHash = "test-hash", Amount = paidAmount, Status = PaymentState.Confirmed, ConfirmedAtUtc = DateTime.UtcNow };
        fixture.Db.Payments.Add(payment);
        await fixture.Db.SaveChangesAsync();
        return new(fixture.DatabaseName, fixture.Db, order, payment, fixture.Orders);
    }

    private static async Task AddStaffRoleAsync(AppDbContext db, Guid userId, string code)
    {
        db.Users.Add(new User { Id = userId, TenantId = db.CurrentTenantId, Email = $"{userId:N}@refunds.local",
            NormalizedEmail = $"{userId:N}@REFUNDS.LOCAL", PasswordHash = "test", FullName = code, UserType = UserType.Staff });
        var role = await db.Roles.SingleOrDefaultAsync(x => x.Code == code);
        if (role is null) { role = new Role { Code = code, Name = code, IsSystem = true }; db.Roles.Add(role); }
        db.UserRoles.Add(new UserRole { UserId = userId, RoleId = role.Id });
        await db.SaveChangesAsync();
    }

    private static async Task SetTenantSettingAsync(AppDbContext db, string key, string value)
    {
        var setting = await db.TenantSettings.SingleOrDefaultAsync(x => x.Key == key);
        if (setting is null) db.TenantSettings.Add(new TenantSetting { Key = key, Value = value });
        else setting.Value = value;
        await db.SaveChangesAsync();
    }

    private static (RefundService Service, BranchScope Scope) BuildService(AppDbContext db, Guid userId,
        OrderService orderService, FakeGateway? gateway = null)
    {
        var http = new DefaultHttpContext();
        http.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { "refunds.request", "refunds.approve", "branches.view-all" }
            .Select(code => new Claim("permission", code)), "refund-test"));
        var scope = new BranchScope(db, new TestUser(userId), new TestHttpContextAccessor { HttpContext = http });
        var config = new ConfigurationBuilder().Build();
        var payments = new PaymentsService(db, gateway is null ? [] : [gateway], new EmptyFileStorage(), orderService, scope, config);
        return (new RefundService(db, gateway is null ? [] : [gateway], payments, orderService, scope), scope);
    }

    private sealed record TestFixture(string DatabaseName, AppDbContext Db, Order Order, Payment Payment, OrderService OrderService);
    private sealed class TestUser(Guid id) : ICurrentUser { public string? UserId => id.ToString(); }
    private sealed class TestHttpContextAccessor : IHttpContextAccessor { public HttpContext? HttpContext { get; set; } }

    private sealed class FakeGateway : IPaymentGateway
    {
        public string Provider => "test-gateway";
        public bool IsConfigured => true;
        public int RefundCalls { get; private set; }
        public bool FailNextRefund { get; set; }
        public Task<GatewayInitiationResult> InitiateAsync(GatewayInitiationRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(new GatewayInitiationResult(true, "https://gateway.local", null, request.Reference));
        public Task<GatewayVerificationResult> VerifyAsync(string reference, string? providerTransactionId, CancellationToken cancellationToken) =>
            Task.FromResult(new GatewayVerificationResult(true, "success", reference, 200m, "NGN", providerTransactionId));
        public Task<GatewayRefundResult> RefundAsync(string reference, string? providerTransactionId, decimal amount,
            string currency, string idempotencyKey, CancellationToken cancellationToken)
        {
            RefundCalls++;
            if (FailNextRefund) { FailNextRefund = false; return Task.FromResult(new GatewayRefundResult(false, null, "GATEWAY_REFUND_FAILED", "Temporary gateway failure.")); }
            return Task.FromResult(new GatewayRefundResult(true, "RF-" + idempotencyKey));
        }
        public bool VerifyWebhookSignature(string rawBody, string? signature) => signature == "valid";
        public GatewayWebhookEvent? ParseWebhook(string rawBody) => null;
    }

    private sealed class EmptyFileStorage : IFileStorage
    {
        public Task<StoredImageVariants> StoreImageAsync(Guid tenantId, string collection, Guid ownerId, Stream content, string originalFileName, CancellationToken cancellationToken) =>
            Task.FromResult(new StoredImageVariants("image", "/thumb.webp", "/medium.webp", "/large.webp"));
        public Task<StoredImageVariants> CopyImageAsync(Guid tenantId, string collection, Guid sourceOwnerId, Guid destinationOwnerId, string storageKey, CancellationToken cancellationToken) =>
            Task.FromResult(new StoredImageVariants("image", "/thumb.webp", "/medium.webp", "/large.webp"));
        public Task DeleteImageAsync(Guid tenantId, string storageKey, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<StoredFile> StoreDocumentAsync(Guid tenantId, string collection, Guid ownerId, Stream content, string originalFileName, CancellationToken cancellationToken) =>
            Task.FromResult(new StoredFile("proof", "/proof.pdf", originalFileName, "application/pdf", 1));
    }
}
