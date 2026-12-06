using System.Security.Claims;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Common;
using CakeShop.Application.Storefront;
using CakeShop.Api.Authorization;
using CakeShop.Api.Controllers.Admin;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure.Finance;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Storefront;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System.Reflection;

namespace CakeShop.IntegrationTests.Storefront;

public sealed class OrderManagementTests
{
    [Fact]
    public async Task AssistedOrderCreatesOrFindsTenantMembershipWithoutCustomerAccountAndSnapshotsChannel()
    {
        var fixture = await OrderCreationTests.Fixture.CreateAsync();
        var currentUser = new TestCurrentUser(Guid.NewGuid());
        var service = BuildService(fixture, currentUser, "orders.create", "payments.manage", "payments.confirm", "branches.view-all");
        var request = new AssistedOrderRequest(new(null, "Phone Customer", "+2348001234567", null), fixture.Branch.Id,
            "pickup", null, null, fixture.Request.RequestedDate, fixture.Request.TimeSlotId, "WhatsApp",
            [new AssistedOrderLineRequest(fixture.Product.Id, [], [], null, "Blue buttercream", null, 1)],
            "Call before preparation", new AssistedPaymentRequest("Cash", 1000m));

        var result = await service.CreateAssistedAsync(request, currentUser.Id, default);

        Assert.True(result.IsSuccess, $"{result.ErrorCode}: {result.ErrorMessage}");
        Assert.Equal("WhatsApp", result.Value!.Order.Channel);
        Assert.Equal("Phone Customer", result.Value.Order.CustomerName);
        Assert.Null((await fixture.Db.Customers.SingleAsync(x => x.Id == result.Value.Order.CustomerId)).CustomerAccountId);
        Assert.Equal("Blue buttercream", result.Value.Order.Items[0].DesignNotes);
        Assert.Equal(nameof(OrderStatus.Confirmed), result.Value.Order.Status);
        Assert.Contains(result.Value.Order.Payments, x => x.Method == nameof(PaymentMethod.Cash) && x.Status == nameof(PaymentState.Confirmed));
        Assert.Contains(await fixture.Db.AuditLogs.ToListAsync(), x => x.Action == "order.assisted-created");
    }

    [Fact]
    public async Task StaffCancellationCreatesARefundRecordForConfirmedPayments()
    {
        var fixture = await OrderCreationTests.Fixture.CreateAsync();
        var token = Convert.ToBase64String(Guid.NewGuid().ToByteArray()) + Convert.ToBase64String(Guid.NewGuid().ToByteArray());
        await fixture.Carts.AddItemAsync(null, token, fixture.AddRequest(), default);
        var created = await fixture.Orders.CheckoutAsync(null, token, "cancel-order", fixture.Request, default);
        Assert.True(created.IsSuccess, created.ErrorMessage);
        var order = await fixture.Db.Orders.SingleAsync(x => x.Id == created.Value!.Id);
        fixture.Db.Payments.Add(new Payment { OrderId = order.Id, Method = PaymentMethod.Cash, Provider = "staff-assisted",
            Reference = "CASH-1", IdempotencyKey = "cash-1", IdempotencyScopeHash = "scope", RequestHash = "hash",
            Amount = 400m, Status = PaymentState.Confirmed, ConfirmedAtUtc = DateTime.UtcNow });
        order.ApplyConfirmedPaymentTotal(400m);
        await fixture.Db.SaveChangesAsync();
        var staff = new TestCurrentUser(Guid.NewGuid());
        var service = BuildService(fixture, staff, "orders.manage", "branches.view-all");

        var result = await service.CancelAsync(order.Id, "Customer changed plans", staff.Id, default);

        Assert.True(result.IsSuccess, result.ErrorMessage);
        Assert.Equal(400m, result.Value!.Amount);
        Assert.Equal(nameof(RefundRecordStatus.Requested), result.Value.Status);
        Assert.Equal("Customer changed plans", result.Value.Reason);
        Assert.Equal(OrderStatus.Cancelled, order.Status);
    }

    [Fact]
    public async Task AdminOrderControllerListsAndReturnsDetailThroughPermissionProtectedActions()
    {
        var fixture = await OrderCreationTests.Fixture.CreateAsync();
        var token = Convert.ToBase64String(Guid.NewGuid().ToByteArray()) + Convert.ToBase64String(Guid.NewGuid().ToByteArray());
        await fixture.Carts.AddItemAsync(null, token, fixture.AddRequest(), default);
        var created = await fixture.Orders.CheckoutAsync(null, token, "controller-order", fixture.Request, default);
        Assert.True(created.IsSuccess, created.ErrorMessage);
        var staff = new TestCurrentUser(Guid.NewGuid());
        var service = BuildService(fixture, staff, "orders.view", "branches.view-all");
        var controller = new AdminOrdersController(service, staff, new AssistedOrderRequestValidator(),
            new TransitionOrderRequestValidator(), new AddOrderNoteRequestValidator(), new AddOrderAttachmentRequestValidator(),
            new EditOrderRequestValidator(), new AdminOrderQueryValidator(), new ReassignOrderBranchRequestValidator(),
            new CancelOrderRequestValidator(), new ReviewRefundRequestValidator());

        var list = Assert.IsType<OkObjectResult>(await controller.List(new(), default));
        var page = Assert.IsType<PagedResult<AdminOrderListItem>>(list.Value);
        var detail = Assert.IsType<OkObjectResult>(await controller.Detail(created.Value!.Id, default));
        var response = Assert.IsType<AdminOrderDetail>(detail.Value);
        Assert.Single(page.Items);
        Assert.Equal(created.Value.OrderNumber, response.OrderNumber);
        Assert.Equal("permission:orders.view", typeof(AdminOrdersController).GetMethod(nameof(AdminOrdersController.List))!
            .GetCustomAttribute<HasPermissionAttribute>()!.Policy);
        Assert.Equal("permission:orders.view", typeof(AdminOrdersController).GetMethod(nameof(AdminOrdersController.Detail))!
            .GetCustomAttribute<HasPermissionAttribute>()!.Policy);
    }

    private static OrderManagementService BuildService(OrderCreationTests.Fixture fixture, TestCurrentUser currentUser,
        params string[] permissions)
    {
        var context = new DefaultHttpContext();
        context.User = new ClaimsPrincipal(new ClaimsIdentity(permissions.Append("branches.view-all")
            .Select(code => new Claim("permission", code)), "test"));
        var scope = new BranchScope(fixture.Db, currentUser, new TestHttpContextAccessor { HttpContext = context });
        var catalog = new StorefrontCatalogService(fixture.Db);
        var branchService = new StorefrontBranchService(fixture.Db);
        var settings = new ConfigurationBuilder().Build();
        var availability = new AvailabilityService(fixture.Db, settings);
        var staffOrders = new OrderService(fixture.Db, fixture.Carts, catalog, branchService, availability, settings, branchScope: scope);
        var paymentService = new PaymentsService(fixture.Db, [], new EmptyFileStorage(), staffOrders, scope, settings);
        var refundService = new RefundService(fixture.Db, [], paymentService, staffOrders, scope);
        return new OrderManagementService(fixture.Db, staffOrders, fixture.Carts, branchService, catalog, availability, paymentService, scope,
            refundService: refundService);
    }

    private sealed class TestCurrentUser(Guid id) : ICurrentUser { public Guid Id { get; } = id; public string? UserId => Id.ToString(); }
    private sealed class TestHttpContextAccessor : IHttpContextAccessor { public HttpContext? HttpContext { get; set; } }
    private sealed class EmptyFileStorage : IFileStorage
    {
        public Task<StoredImageVariants> StoreImageAsync(Guid tenantId, string collection, Guid ownerId, Stream content, string originalFileName, CancellationToken cancellationToken) =>
            Task.FromResult(new StoredImageVariants("stub", "/thumb.webp", "/medium.webp", "/large.webp"));
        public Task<StoredImageVariants> CopyImageAsync(Guid tenantId, string collection, Guid sourceOwnerId, Guid destinationOwnerId, string storageKey, CancellationToken cancellationToken) =>
            Task.FromResult(new StoredImageVariants("stub", "/thumb.webp", "/medium.webp", "/large.webp"));
        public Task DeleteImageAsync(Guid tenantId, string storageKey, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<StoredFile> StoreDocumentAsync(Guid tenantId, string collection, Guid ownerId, Stream content, string originalFileName, CancellationToken cancellationToken) =>
            Task.FromResult(new StoredFile("stub", "/uploads/stub", originalFileName, "application/octet-stream", 0));
    }
}
