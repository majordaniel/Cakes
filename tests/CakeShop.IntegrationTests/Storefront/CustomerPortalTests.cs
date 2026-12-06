using System.Security.Cryptography;
using System.Text;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Auth;
using CakeShop.Application.Storefront;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Identity;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Storefront;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CakeShop.IntegrationTests.Storefront;

public sealed class CustomerPortalTests
{
    [Fact]
    public async Task ProfileContactChangesAreGlobalOnlyAfterVerificationAndPreferencesRemainTenantScoped()
    {
        var f = await Fixture.CreateAsync(twoTenants: true);
        var first = f.TenantACustomer;
        var second = f.TenantBCustomer;
        var queue = new RecordingQueue();
        var portal = f.Portal(queue);

        var before = await portal.GetProfileAsync(first.Id, default);
        Assert.Equal("buyer@example.test", before.Value!.Email);
        var updated = await portal.UpdateProfileAsync(first.Id, new("Changed Global Name", true), default);
        Assert.True(updated.IsSuccess);
        var requested = await portal.VerifyContactAsync(first.Id, "email", new("new@example.test", null), default);
        Assert.True(requested.IsSuccess);
        Assert.Equal("buyer@example.test", requested.Value!.Email);
        Assert.Equal("new@example.test", requested.Value.PendingEmail);
        var code = queue.Codes.Last();
        var verified = await portal.VerifyContactAsync(first.Id, "email", new(null, code), default);
        Assert.True(verified.IsSuccess, verified.ErrorMessage);
        Assert.Equal("new@example.test", verified.Value!.Email);

        f.Tenant.Set("tenant-b.local", f.TenantBId);
        var otherTenantProfile = await f.Portal().GetProfileAsync(second.Id, default);
        Assert.Equal("Changed Global Name", otherTenantProfile.Value!.Name);
        Assert.Equal("new@example.test", otherTenantProfile.Value.Email);
        Assert.False(otherTenantProfile.Value.MarketingConsent);
    }

    [Fact]
    public async Task PhoneIdentityChangeCommitsGloballyOnlyAfterE164PhoneCodeVerification()
    {
        var f = await Fixture.CreateAsync(twoTenants: true);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ASPNETCORE_ENVIRONMENT"] = "Development", ["CustomerAuth:ExposeOtpInDevelopment"] = "true"
        }).Build();
        var portal = f.Portal(configuration: config);
        var requested = await portal.VerifyContactAsync(f.TenantACustomer.Id, "phone",
            new("+234 800-000-0000", null), default);
        Assert.True(requested.IsSuccess, requested.ErrorMessage);
        Assert.Equal("+2348000000000", requested.Value!.PendingPhone);
        var verified = await portal.VerifyContactAsync(f.TenantACustomer.Id, "phone",
            new(null, requested.Value.DevelopmentCode), default);
        Assert.True(verified.IsSuccess, verified.ErrorMessage);
        Assert.Equal("+2348000000000", verified.Value!.Phone);
        Assert.True(verified.Value.PhoneVerified);
    }

    [Fact]
    public async Task ReviewsAreAcceptedOnlyForOwnedCompletedOrdersAndCanBeModeratedByStaff()
    {
        var f = await Fixture.CreateAsync(twoTenants: true);
        var order = f.AddOrder(f.TenantACustomer.Id, "REV-1", OrderStatus.Delivered);
        var product = f.AddPurchasedProduct(order);
        var portal = f.Portal();
        var premature = await portal.CreateReviewAsync(f.TenantACustomer.Id,
            new(order.Id, product.Id, 5, null, "Excellent cake"), default);
        Assert.Equal("REVIEW_NOT_ELIGIBLE", premature.ErrorCode);
        order.Status = OrderStatus.Completed;
        await f.Db.SaveChangesAsync();
        var otherProduct = new Product { Name = "Not purchased", Slug = "not-purchased", BasePrice = 20m };
        f.Db.Products.Add(otherProduct); await f.Db.SaveChangesAsync();
        var notPurchased = await portal.CreateReviewAsync(f.TenantACustomer.Id,
            new(order.Id, otherProduct.Id, 5, null, "Not valid"), default);
        Assert.Equal("PRODUCT_NOT_PURCHASED", notPurchased.ErrorCode);
        var submitted = await portal.CreateReviewAsync(f.TenantACustomer.Id,
            new(order.Id, product.Id, 5, "Beautiful", "Excellent cake"), default);
        Assert.True(submitted.IsSuccess, submitted.ErrorMessage);
        Assert.Equal("Pending", submitted.Value!.Status);
        var duplicate = await portal.CreateReviewAsync(f.TenantACustomer.Id,
            new(order.Id, product.Id, 4, null, "Second review"), default);
        Assert.Equal("REVIEW_ALREADY_EXISTS", duplicate.ErrorCode);
        var moderated = await portal.ModerateReviewAsync(submitted.Value.Id, "approve", "Thank you!", Guid.NewGuid(), default);
        Assert.True(moderated.IsSuccess, moderated.ErrorMessage);
        Assert.Equal("Approved", moderated.Value!.Status);
        Assert.Equal("Thank you!", moderated.Value.StaffResponse);
        Assert.Equal(1, (await portal.GetProductReviewSummaryAsync(product.Id, default)).ReviewCount);
        var replied = await portal.ModerateReviewAsync(submitted.Value.Id, "reply", "We are glad you enjoyed it.", Guid.NewGuid(), default);
        Assert.True(replied.IsSuccess, replied.ErrorMessage);
        Assert.Equal("Approved", replied.Value!.Status);
        f.Tenant.Set("tenant-b.local", f.TenantBId);
        Assert.Equal(0, (await f.Portal().GetProductReviewSummaryAsync(product.Id, default)).ReviewCount);
    }

    [Fact]
    public async Task ReviewsRequireTheOwningCustomerAndTenantAndIssueReportsCreateTenantScopedCareTickets()
    {
        var f = await Fixture.CreateAsync(twoTenants: true);
        var order = f.AddOrder(f.TenantACustomer.Id, "CARE-ORDER", OrderStatus.Completed);
        var product = f.AddPurchasedProduct(order);
        var portal = f.Portal();
        Assert.Equal("CUSTOMER_NOT_FOUND", (await portal.CreateReviewAsync(f.TenantBCustomer.Id,
            new(order.Id, product.Id, 5, null, "Wrong owner"), default)).ErrorCode);
        Assert.Equal("CUSTOMER_NOT_FOUND", (await portal.CreateIssueReportAsync(f.TenantBCustomer.Id, order.Id,
            new("Other", "Wrong owner", []), default)).ErrorCode);

        var ticketResult = await portal.CreateIssueReportAsync(f.TenantACustomer.Id, order.Id,
            new("Damaged", "The cake arrived damaged.", [$"/uploads/tenants/{f.TenantAId:N}/customer-issue-reports/{order.Id:N}/damage.webp"]), default);
        Assert.True(ticketResult.IsSuccess, ticketResult.ErrorMessage);
        Assert.True((await f.Db.Orders.SingleAsync(x => x.Id == order.Id)).HasOpenIssue);
        Assert.Equal("Damaged", ticketResult.Value!.IssueType);
        Assert.Single(ticketResult.Value.IssuePhotos);

        var staffId = Guid.NewGuid();
        var internalNote = await portal.StaffReplyAsync(ticketResult.Value.Id, "Internal triage note", staffId, true, default);
        Assert.True(internalNote.IsSuccess, internalNote.ErrorMessage);
        Assert.Contains(internalNote.Value!.Messages, x => x.IsInternal);
        Assert.Single((await portal.GetSupportTicketsAsync(f.TenantACustomer.Id, default)).Single().Messages);

        var updated = await portal.UpdateSupportTicketAsync(ticketResult.Value.Id,
            new("InProgress", "High", null), staffId, default);
        Assert.True(updated.IsSuccess, updated.ErrorMessage);
        Assert.Equal("InProgress", updated.Value!.Status);
        f.Tenant.Set("tenant-b.local", f.TenantBId);
        Assert.Empty(await f.Portal().ListSupportQueueAsync(null, 1, 50, default));
        Assert.Equal("TICKET_NOT_FOUND", (await f.Portal().GetSupportTicketForStaffAsync(ticketResult.Value.Id, default)).ErrorCode);
    }

    [Fact]
    public async Task PrivacyExportContainsOnlyTheCurrentTenantMembershipData()
    {
        var f = await Fixture.CreateAsync(twoTenants: true);
        f.AddOrder(f.TenantACustomer.Id, "TENANT-A-ORDER", OrderStatus.Completed);
        f.Tenant.Set("tenant-b.local", f.TenantBId);
        f.AddOrder(f.TenantBCustomer.Id, "TENANT-B-ORDER", OrderStatus.Completed);
        f.Tenant.Set("tenant-a.local", f.TenantAId);
        f.Db.CustomerAddresses.Add(new CustomerAddress { CustomerId = f.TenantACustomer.Id, Label = "Home",
            RecipientName = "Buyer", Phone = "+234800000001", AddressLine = "1 Main Road", City = "Lagos" });
        await f.Db.SaveChangesAsync();

        var export = await f.Portal().ExportAsync(f.TenantACustomer.Id, default);

        Assert.True(export.IsSuccess, export.ErrorMessage);
        Assert.Equal(f.TenantAId, export.Value!.TenantId);
        Assert.Single(export.Value.Orders);
        Assert.Equal("TENANT-A-ORDER", export.Value.Orders[0].OrderNumber);
        Assert.Single(export.Value.Addresses);
        Assert.DoesNotContain(export.Value.Orders, x => x.OrderNumber == "TENANT-B-ORDER");
    }

    [Fact]
    public async Task LeavingOneTenantAnonymizesOnlyThatMembershipAndPreservesTheGlobalAccountAndOtherTenant()
    {
        var f = await Fixture.CreateAsync(twoTenants: true);
        f.Db.TenantSettings.Add(new TenantSetting { Key = "CustomerLeaveDataPolicy", Value = "anonymize" });
        f.Db.CustomerAddresses.Add(new CustomerAddress { CustomerId = f.TenantACustomer.Id, Label = "Home",
            RecipientName = "Buyer", Phone = "+234800000001", AddressLine = "1 Main Road", City = "Lagos" });
        await f.Db.SaveChangesAsync();
        var accountId = f.Account.Id;
        var bSession = new CustomerRefreshToken { CustomerAccountId = accountId, CustomerId = f.TenantBCustomer.Id,
            FamilyId = Guid.NewGuid(), TokenHash = "B-SESSION", ExpiresAt = DateTime.UtcNow.AddDays(10) };
        f.Tenant.Set("tenant-b.local", f.TenantBId);
        f.Db.CustomerRefreshTokens.Add(bSession);
        await f.Db.SaveChangesAsync();
        f.Tenant.Set("tenant-a.local", f.TenantAId);
        var aSession = new CustomerRefreshToken { CustomerAccountId = accountId, CustomerId = f.TenantACustomer.Id,
            FamilyId = Guid.NewGuid(), TokenHash = "A-SESSION", ExpiresAt = DateTime.UtcNow.AddDays(10) };
        f.Db.CustomerRefreshTokens.Add(aSession);
        await f.Db.SaveChangesAsync();

        var left = await f.Portal().LeaveAsync(f.TenantACustomer.Id, default);

        Assert.True(left.IsSuccess);
        Assert.Equal("anonymize", left.Value!.DataPolicy);
        Assert.Equal("Left", (await f.Db.Customers.SingleAsync(x => x.Id == f.TenantACustomer.Id)).Status);
        Assert.Null((await f.Db.Customers.SingleAsync(x => x.Id == f.TenantACustomer.Id)).CustomerAccountId);
        Assert.Equal("Former customer", (await f.Db.Customers.SingleAsync(x => x.Id == f.TenantACustomer.Id)).Name);
        Assert.True((await f.Db.CustomerRefreshTokens.SingleAsync(x => x.TokenHash == "A-SESSION")).RevokedAt.HasValue);
        f.Tenant.Set("tenant-b.local", f.TenantBId);
        Assert.Equal("Active", (await f.Db.Customers.SingleAsync(x => x.Id == f.TenantBCustomer.Id)).Status);
        Assert.Equal("Buyer", (await f.Db.CustomerAccounts.SingleAsync(x => x.Id == accountId)).FullName);
        Assert.Null((await f.Db.CustomerRefreshTokens.SingleAsync(x => x.TokenHash == "B-SESSION")).RevokedAt);
        Assert.Equal("buyer@example.test", (await f.Portal().GetProfileAsync(f.TenantBCustomer.Id, default)).Value!.Email);
    }

    [Fact]
    public async Task TwoFactorRequiresASecondVerifiedEmailCodeForPasswordLogin()
    {
        var f = await Fixture.CreateAsync();
        f.Account.TwoFactorEnabled = true;
        await f.Db.SaveChangesAsync();
        var queue = new RecordingQueue();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:SigningKey"] = "customer-portal-test-signing-key-32-bytes-minimum",
            ["Jwt:Issuer"] = "CakeShop", ["Jwt:Audience"] = "CakeShop"
        }).Build();
        var identity = new CustomerIdentityService(f.Db, f.Tenant, new PasswordHasher<CustomerAccount>(), configuration,
            new HttpContextAccessor(), queue);
        await identity.RequestOtpAsync(new("buyer@example.test", "two-factor-login"), default);
        var withoutCode = await identity.LoginAsync(new("buyer@example.test", "StrongPassword123", null), default);
        Assert.Null(withoutCode);
        var withCode = await identity.LoginAsync(new("buyer@example.test", "StrongPassword123", queue.Codes.Single()), default);
        Assert.NotNull(withCode);
    }

    [Fact]
    public async Task GlobalPasswordChangeInvalidatesOtherTenantRefreshTokensWithoutCrossTenantWrites()
    {
        var f = await Fixture.CreateAsync(twoTenants: true);
        var token = new CustomerRefreshToken { CustomerAccountId = f.Account.Id, CustomerId = f.TenantBCustomer.Id,
            FamilyId = Guid.NewGuid(), TokenHash = "global-password-token", ExpiresAt = DateTime.UtcNow.AddDays(10),
            SecurityVersionSnapshot = f.Account.SecurityVersion };
        f.Tenant.Set("tenant-b.local", f.TenantBId);
        f.Db.CustomerRefreshTokens.Add(token);
        await f.Db.SaveChangesAsync();
        f.Tenant.Set("tenant-a.local", f.TenantAId);

        var changed = await f.Portal().ChangePasswordAsync(f.TenantACustomer.Id,
            new("StrongPassword123", "NewStrongPassword456"), default);

        Assert.True(changed.IsSuccess, changed.ErrorMessage);
        Assert.Equal(1, f.Account.SecurityVersion);
        f.Tenant.Set("tenant-b.local", f.TenantBId);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:SigningKey"] = "customer-portal-test-signing-key-32-bytes-minimum"
        }).Build();
        var identity = new CustomerIdentityService(f.Db, f.Tenant, new PasswordHasher<CustomerAccount>(), configuration,
            new HttpContextAccessor());
        Assert.Null(await identity.RefreshAsync("global-password-token", default));
        Assert.Null((await f.Db.CustomerRefreshTokens.SingleAsync(x => x.TokenHash == "global-password-token")).RevokedAt);
    }

    [Fact]
    public async Task CustomerPortalEntitiesHaveTenantFiltersAndSpecialDatesCanBeUsedForReminders()
    {
        var f = await Fixture.CreateAsync();
        var names = new[] { typeof(CustomerAddress), typeof(CustomerSpecialDate), typeof(CustomerNotificationPreference),
            typeof(CustomerReview), typeof(CustomerSupportTicket), typeof(CustomerSupportMessage), typeof(CustomerInAppNotification) };
        foreach (var type in f.Db.Model.GetEntityTypes().Where(x => names.Contains(x.ClrType))) Assert.NotNull(type.GetQueryFilter());
        var service = f.Portal();
        var localToday = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow,
            TimeZoneInfo.FindSystemTimeZoneById("Africa/Lagos")));
        var special = await service.CreateSpecialDateAsync(f.TenantACustomer.Id,
            new("Birthday", localToday.AddDays(7), false, 7), default);
        Assert.True(special.IsSuccess);
        var preferences = await service.UpdatePreferencesAsync(f.TenantACustomer.Id, new(true, false, false, true, true), default);
        Assert.True(preferences.IsSuccess);
        var queue = new RecordingQueue();
        var reminders = new CustomerSpecialDateReminderService(f.Db, queue, service);
        var sent = await reminders.SendCurrentTenantAsync(default);
        Assert.Equal(1, sent);
        Assert.Single(await f.Db.CustomerInAppNotifications.ToListAsync());
        Assert.Equal(0, await reminders.SendCurrentTenantAsync(default));
    }

    [Fact]
    public async Task SupportConversationIsLinkedToOwnedOrderAndCustomerCanReadNotifications()
    {
        var f = await Fixture.CreateAsync();
        var order = f.AddOrder(f.TenantACustomer.Id, "SUPPORT-ORDER", OrderStatus.Completed);
        var service = f.Portal();
        var ticket = await service.CreateSupportTicketAsync(f.TenantACustomer.Id,
            new(order.Id, "Cake arrived damaged", "The box was wet."), default);
        Assert.True(ticket.IsSuccess, ticket.ErrorMessage);
        Assert.Single(ticket.Value!.Messages);
        var reply = await service.StaffReplyAsync(ticket.Value.Id, "We will contact you today.", Guid.NewGuid(), false, default);
        Assert.True(reply.IsSuccess, reply.ErrorMessage);
        Assert.Equal(2, reply.Value!.Messages.Count);
        Assert.True(reply.Value.Messages[1].IsStaffMessage);
        var notifications = await service.GetNotificationsAsync(f.TenantACustomer.Id, 1, 20, default);
        var notification = Assert.Single(notifications);
        Assert.Equal("support-reply", notification.EventKey);
        Assert.True(await service.MarkNotificationReadAsync(f.TenantACustomer.Id, notification.Id, default));
        Assert.NotNull((await service.GetNotificationsAsync(f.TenantACustomer.Id, 1, 20, default)).Single().ReadAtUtc);
    }

    private sealed class Fixture(TenantContext tenant, AppDbContext db, Tenant storeA, Customer customerA,
        CustomerAccount account, Tenant? storeB = null, Customer? customerB = null)
    {
        public TenantContext Tenant { get; } = tenant;
        public AppDbContext Db { get; } = db;
        public Tenant TenantA { get; } = storeA;
        public Customer TenantACustomer { get; } = customerA;
        public CustomerAccount Account { get; } = account;
        public Tenant? TenantB { get; } = storeB;
        public Customer TenantBCustomer { get; } = customerB!;
        public Guid TenantAId => TenantA.Id;
        public Guid TenantBId => TenantB!.Id;

        public CustomerPortalService Portal(RecordingQueue? queue = null, IConfiguration? configuration = null) =>
            new(Db, new PasswordHasher<CustomerAccount>(), queue, configuration: configuration);

        public Order AddOrder(Guid customerId, string number, OrderStatus status)
        {
            var order = new Order { OrderNumber = number, IdempotencyKey = "idempotency-" + number,
                IdempotencyScopeHash = "scope-" + number, CheckoutRequestHash = "hash-" + number, CustomerId = customerId,
                SourceCartId = Guid.NewGuid(), BranchId = Guid.NewGuid(), RequestedDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10)),
                TimeSlotId = Guid.NewGuid(), Status = status, GrandTotal = 100m };
            order.ApplyConfirmedPaymentTotal(0m);
            Db.Orders.Add(order); Db.SaveChanges(); return order;
        }

        public Product AddPurchasedProduct(Order order)
        {
            var product = new Product { Name = $"Product for {order.OrderNumber}", Slug = $"product-{order.OrderNumber.ToLowerInvariant()}", BasePrice = 100m };
            Db.Products.Add(product);
            Db.OrderItems.Add(new OrderItem { OrderId = order.Id, ProductId = product.Id, ProductNameSnapshot = product.Name,
                ProductSlugSnapshot = product.Slug, Quantity = 1, UnitPriceSnapshot = 100m, LineTotalSnapshot = 100m });
            Db.SaveChanges();
            return product;
        }

        public static async Task<Fixture> CreateAsync(bool twoTenants = false)
        {
            var tenantId = Guid.NewGuid(); var tenant = new TenantContext(); tenant.Set("tenant-a.local", tenantId);
            var dbName = $"customer-portal-{Guid.NewGuid():N}";
            var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(dbName).Options,
                tenant, new TestUser());
            var storeA = new Tenant { Id = tenantId, Name = "A", Slug = "a", Currency = "NGN" };
            var account = new CustomerAccount { Email = "buyer@example.test", NormalizedEmail = "BUYER@EXAMPLE.TEST",
                EmailVerifiedAt = DateTime.UtcNow, FullName = "Buyer" };
            account.PasswordHash = new PasswordHasher<CustomerAccount>().HashPassword(account, "StrongPassword123");
            var customerA = new Customer { CustomerAccountId = account.Id, Name = "Buyer", Email = account.Email,
                MarketingConsent = false };
            db.AddRange(storeA, account, customerA);
            await db.SaveChangesAsync();
            if (!twoTenants) return new(tenant, db, storeA, customerA, account);
            var storeB = new Tenant { Id = Guid.NewGuid(), Name = "B", Slug = "b", Currency = "NGN" };
            tenant.Set("tenant-b.local", storeB.Id);
            var customerB = new Customer { CustomerAccountId = account.Id, Name = "Buyer in B", Email = account.Email, MarketingConsent = false };
            db.AddRange(storeB, customerB);
            await db.SaveChangesAsync();
            tenant.Set("tenant-a.local", tenantId);
            return new(tenant, db, storeA, customerA, account, storeB, customerB);
        }
    }

    private sealed class RecordingQueue : INotificationQueue
    {
        public List<string> Codes { get; } = [];
        public Task QueueAsync(string eventKey, string? email, string? name, IReadOnlyDictionary<string, string?> values,
            CancellationToken cancellationToken, string? deduplicationKey = null)
        {
            if (values.TryGetValue("code", out var code) && code is not null) Codes.Add(code);
            return Task.CompletedTask;
        }
    }

    private sealed class TestUser : ICurrentUser { public string? UserId => null; }
}
