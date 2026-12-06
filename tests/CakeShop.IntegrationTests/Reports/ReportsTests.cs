using System.IO.Compression;
using System.Security.Claims;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Reports;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Reports;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CakeShop.IntegrationTests.Reports;

public sealed class ReportsTests
{
    [Fact]
    public async Task SalesDailyReportMatchesHandCalculatedOrdersAndPaging()
    {
        var f = await Fixture.CreateAsync("reports.view"); var date = DateOnly.FromDateTime(DateTime.UtcNow);
        f.Db.Orders.AddRange(
            new Order { BranchId = f.Branch.Id, OrderNumber = "R-2", CreatedAt = date.ToDateTime(new TimeOnly(11, 0), DateTimeKind.Utc), GrandTotal = 20m, Status = OrderStatus.Confirmed },
            new Order { BranchId = f.Branch.Id, OrderNumber = "R-3", CreatedAt = date.ToDateTime(new TimeOnly(13, 0), DateTimeKind.Utc), GrandTotal = 30m, Status = OrderStatus.Confirmed });
        await f.Db.SaveChangesAsync();
        var report = await f.Service().GetAsync("sales", new(date, date, f.Branch.Id, 1, 1, Metric: "day"), default);
        Assert.NotNull(report); Assert.Equal(1, report.TotalCount); Assert.Single(report.Items);
        Assert.Equal(50m, report.Summary["value"]); Assert.Equal(2m, report.Summary["count"]);
    }

    [Fact]
    public async Task SalesReportRejectsOutOfScopeBranchAndScopesTenant()
    {
        var f = await Fixture.CreateAsync("reports.view-branch", assignedBranch: true); var date = DateOnly.FromDateTime(DateTime.UtcNow);
        var other = new Branch { Name = "Other", Code = "OTHER" }; f.Db.Branches.Add(other);
        f.Db.Orders.AddRange(new Order { BranchId = f.Branch.Id, OrderNumber = "IN", CreatedAt = DateTime.UtcNow, GrandTotal = 11m, Status = OrderStatus.Confirmed },
            new Order { BranchId = other.Id, OrderNumber = "OUT", CreatedAt = DateTime.UtcNow, GrandTotal = 99m, Status = OrderStatus.Confirmed });
        await f.Db.SaveChangesAsync();
        Assert.Null(await f.Service().GetAsync("sales", new(date, date, other.Id), default));
        var inScope = await f.Service().GetAsync("sales", new(date, date, null), default);
        Assert.NotNull(inScope); Assert.Equal(11m, inScope.Summary["value"]);
    }

    [Fact]
    public async Task ReportsApplyTheActiveTenantFilter()
    {
        var f = await Fixture.CreateAsync("reports.view"); var day = DateOnly.FromDateTime(DateTime.UtcNow);
        f.Db.Orders.Add(new Order { BranchId = f.Branch.Id, OrderNumber = "TENANT-ONLY", CreatedAt = DateTime.UtcNow, GrandTotal = 73m, Status = OrderStatus.Confirmed });
        await f.Db.SaveChangesAsync();

        f.Tenant.Set("another-tenant.local", Guid.NewGuid());
        var report = await f.Service().GetAsync("sales", new(day, day, null, Metric: "day"), default);

        Assert.NotNull(report);
        Assert.Equal(0m, report.Summary["value"]);
        Assert.Empty(report.Items);
    }

    [Fact]
    public async Task LimitedReportRoleCannotReadUnassignedBranch()
    {
        var f = await Fixture.CreateAsync("reports.view-branch"); var day = DateOnly.FromDateTime(DateTime.UtcNow);
        var other = new Branch { Name = "Other", Code = "OTHER" }; f.Db.Branches.Add(other);
        await f.Db.SaveChangesAsync();

        Assert.Null(await f.Service().GetAsync("production", new(day, day, other.Id), default));
    }

    [Fact]
    public async Task CsvExcelAndPdfExportsHaveExpectedFormatsAndData()
    {
        var report = new ReportResult("sales", new(2026, 1, 1), new(2026, 1, 31), null,
            new Dictionary<string, decimal>(), [new ReportRow("2026-01-01", 125m, 2, "Daily sales")], 1, 1, 1);
        var csv = System.Text.Encoding.UTF8.GetString(ReportExport.Build(report, "csv")); Assert.Contains("125", csv); Assert.Contains("Daily sales", csv);
        using var zip = new ZipArchive(new MemoryStream(ReportExport.Build(report, "xlsx")), ZipArchiveMode.Read);
        var sheet = zip.GetEntry("xl/worksheets/sheet1.xml"); Assert.NotNull(sheet);
        using (var reader = new StreamReader(sheet!.Open())) { var content = await reader.ReadToEndAsync(); Assert.Contains("125", content); }
        var pdf = System.Text.Encoding.ASCII.GetString(ReportExport.Build(report, "pdf"));
        Assert.StartsWith("%PDF-1.4", pdf); Assert.Contains("Daily sales", pdf); Assert.Contains("%%EOF", pdf);
    }

    [Fact]
    public async Task OrdersAndProductionReportsMatchStatusAndRemakeSeeds()
    {
        var f = await Fixture.CreateAsync("reports.view"); var day = DateOnly.FromDateTime(DateTime.UtcNow);
        f.Db.Orders.AddRange(new Order { BranchId = f.Branch.Id, OrderNumber = "PIPE-1", Status = OrderStatus.Confirmed, GrandTotal = 40m },
            new Order { BranchId = f.Branch.Id, OrderNumber = "PIPE-2", Status = OrderStatus.InProduction, GrandTotal = 60m });
        var remakeTicket = new ProductionTicket { OrderId = f.OrderId, OrderItemId = Guid.NewGuid(), ProductId = Guid.NewGuid(), BranchId = f.Branch.Id, ProductNameSnapshot = "Chocolate", Quantity = 1, DueDate = day, Status = ProductionStatus.Remake };
        f.Db.ProductionTickets.AddRange(new ProductionTicket { OrderId = f.OrderId, OrderItemId = Guid.NewGuid(), ProductId = Guid.NewGuid(), BranchId = f.Branch.Id, ProductNameSnapshot = "Vanilla", Quantity = 2, DueDate = day, Status = ProductionStatus.Ready }, remakeTicket);
        f.Db.ProductionStatusHistory.Add(new ProductionStatusHistory { ProductionTicketId = remakeTicket.Id, NewStatus = ProductionStatus.Remake, Reason = "Overbaked" });
        await f.Db.SaveChangesAsync();
        var pipeline = await f.Service().GetAsync("orders", new(day, day, Metric: "pipeline"), default);
        Assert.NotNull(pipeline); Assert.Equal(2, pipeline.Items.Sum(x => x.Count));
        var production = await f.Service().GetAsync("production", new(day, day, Metric: "throughput"), default);
        Assert.NotNull(production); Assert.Equal(3m, production.Items.Sum(x => x.Value));
        var remakes = await f.Service().GetAsync("production", new(day, day, Metric: "remakes"), default);
        Assert.NotNull(remakes); Assert.Single(remakes.Items); Assert.Equal(1, remakes.Items[0].Count);
    }

    [Fact]
    public async Task CollectionAndLogisticsReportsCalculateAccuracyAndSuccessRate()
    {
        var f = await Fixture.CreateAsync("reports.view"); var now = DateTime.UtcNow;
        f.Db.CollectionRecords.AddRange(new CollectionRecord { OrderId = f.OrderId, BranchId = f.Branch.Id, Outcome = CollectionCheckOutcome.Passed, CheckedByUserId = Guid.NewGuid(), CheckedAtUtc = now },
            new CollectionRecord { OrderId = f.OrderId, BranchId = f.Branch.Id, Outcome = CollectionCheckOutcome.Failed, CheckedByUserId = Guid.NewGuid(), CheckedAtUtc = now });
        f.Db.Deliveries.AddRange(new Delivery { OrderId = Guid.NewGuid(), BranchId = f.Branch.Id, RiderUserId = Guid.NewGuid(), Status = DeliveryStatus.Delivered, ScheduledAtUtc = now, EtaAtUtc = now },
            new Delivery { OrderId = Guid.NewGuid(), BranchId = f.Branch.Id, RiderUserId = Guid.NewGuid(), Status = DeliveryStatus.Failed, ScheduledAtUtc = now, EtaAtUtc = now });
        await f.Db.SaveChangesAsync(); var day = DateOnly.FromDateTime(now);
        var collection = await f.Service().GetAsync("collection-logistics", new(day, day, Metric: "collection-accuracy"), default);
        Assert.NotNull(collection); Assert.Equal(50m, Assert.Single(collection.Items.Where(x => x.Key == "sign-out-accuracy-percent")).Value);
        var logistics = await f.Service().GetAsync("collection-logistics", new(day, day, Metric: "delivery-success"), default);
        Assert.NotNull(logistics); Assert.Equal(50m, Assert.Single(logistics.Items.Where(x => x.Key == "delivery-success-percent")).Value);
    }

    [Fact]
    public async Task FinanceAndCustomerReportsMatchLedgerAndCustomerCohortSeeds()
    {
        var f = await Fixture.CreateAsync("finance.reports"); var day = DateOnly.FromDateTime(DateTime.UtcNow);
        var revenue = new LedgerAccount { Code = "sales-revenue", Name = "Sales revenue", Category = "Revenue" };
        var expense = new LedgerAccount { Code = "expenses-test", Name = "Ingredients", Category = "Expense" };
        var customer = new Customer { Name = "Repeat buyer", Email = "repeat@example.test" };
        f.Db.AddRange(revenue, expense, customer);
        await f.Db.SaveChangesAsync();
        f.Db.LedgerEntries.AddRange(new LedgerEntry { LedgerAccountId = revenue.Id, SourceType = "Test", SourceId = Guid.NewGuid(), PostingKey = "report-rev", PostingLine = 1, EntryDate = day, Currency = "NGN", Credit = 200m },
            new LedgerEntry { LedgerAccountId = expense.Id, SourceType = "Test", SourceId = Guid.NewGuid(), PostingKey = "report-exp", PostingLine = 1, EntryDate = day, Currency = "NGN", Debit = 50m });
        f.Db.Orders.AddRange(new Order { BranchId = f.Branch.Id, CustomerId = customer.Id, OrderNumber = "C-1", Status = OrderStatus.Completed, GrandTotal = 100m, CreatedAt = DateTime.UtcNow },
            new Order { BranchId = f.Branch.Id, CustomerId = customer.Id, OrderNumber = "C-2", Status = OrderStatus.Completed, GrandTotal = 75m, CreatedAt = DateTime.UtcNow });
        await f.Db.SaveChangesAsync();
        var finance = await f.Service().GetAsync("finance", new(day, day, Metric: "pnl"), default);
        Assert.NotNull(finance); Assert.Equal(150m, finance.Items.Sum(x => x.Value));
        var customers = await f.Service().GetAsync("customers", new(day, day, Metric: "new-returning"), default);
        Assert.NotNull(customers); Assert.Equal(1, Assert.Single(customers.Items.Where(x => x.Key == "new")).Value);
        var ltv = await f.Service().GetAsync("customers", new(day, day, Metric: "lifetime-value"), default);
        Assert.NotNull(ltv); Assert.Equal(175m, Assert.Single(ltv.Items).Value);
    }

    [Fact]
    public async Task SavedReportJobRestoresTenantAndEmailsFullReportAsAttachment()
    {
        var f = await Fixture.CreateAsync("reports.view"); var day = DateOnly.FromDateTime(DateTime.UtcNow);
        var saved = new SavedReport { ReportType = "sales", From = day, To = day, Format = "csv", Email = "reports@example.test", DeliverAtUtc = DateTime.UtcNow };
        f.Db.SavedReports.Add(saved); await f.Db.SaveChangesAsync();
        f.Tenant.Set(null, null);
        var sender = new CapturingSender(f.Tenant);
        var context = new DefaultHttpContext(); context.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("permission", "reports.view"), new Claim("permission", "branches.view-all")], "test"));
        var services = new ServiceCollection();
        services.AddSingleton(f.Tenant);
        services.AddScoped<ITenantProvider>(sp => sp.GetRequiredService<TenantContext>());
        services.AddSingleton<IHttpContextAccessor>(new FixedAccessor(context));
        services.AddScoped<ICurrentUser, TestUser>();
        services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(f.DatabaseName));
        services.AddScoped<BranchScope>();
        services.AddScoped<ReportService>(); services.AddSingleton<INotificationSender>(sender);
        await using var provider = services.BuildServiceProvider();
        var job = new SavedReportDeliveryJob(provider.GetRequiredService<IServiceScopeFactory>());
        await job.SendAsync(f.TenantId, saved.Id);
        Assert.Equal(f.TenantId, sender.TenantIdAtSend);
        Assert.NotNull(sender.Email); Assert.Equal("reports@example.test", sender.Email.To);
        Assert.EndsWith(".csv", sender.Email.AttachmentName); Assert.Contains("Key", System.Text.Encoding.UTF8.GetString(sender.Email.AttachmentContent!));
        f.Tenant.Set(null, f.TenantId);
        Assert.Equal("Sent", await f.Db.SavedReports.Where(x => x.Id == saved.Id).Select(x => x.Status).SingleAsync());
    }

    [Fact]
    public async Task FiftyThousandOrderProjectionReturnsCountAndAggregate()
    {
        var f = await Fixture.CreateAsync("reports.view"); var day = DateOnly.FromDateTime(DateTime.UtcNow);
        var created = day.ToDateTime(new TimeOnly(12, 0), DateTimeKind.Utc);
        for (var batch = 0; batch < 50; batch++)
        {
            f.Db.Orders.AddRange(Enumerable.Range(batch * 1000, 1000).Select(i => new Order
            {
                BranchId = f.Branch.Id, OrderNumber = "PERF-" + i, CreatedAt = created, GrandTotal = 2m,
                Status = OrderStatus.Completed
            }));
            await f.Db.SaveChangesAsync(); f.Db.ChangeTracker.Clear();
        }
        var result = await f.Service().GetAsync("sales", new(day, day, null, 1, 50, Metric: "day"), default);
        Assert.NotNull(result); Assert.Equal(1, result.TotalCount); Assert.Equal(100000m, result.Items[0].Value);
    }

    [Fact]
    public async Task InventoryReportsReturnHandCalculatedValuationUsageWastageAndReorderRows()
    {
        var f = await Fixture.CreateAsync("reports.view-stock"); var day = DateOnly.FromDateTime(DateTime.UtcNow);
        var flour = new Ingredient { TenantId = f.TenantId, Name = "Flour", Unit = "kg", CostPerUnit = 5m, ReorderLevel = 5m };
        f.Db.AddRange(flour,
            new IngredientStock { TenantId = f.TenantId, BranchId = f.Branch.Id, IngredientId = flour.Id, Quantity = 4m },
            new StockMovement { TenantId = f.TenantId, BranchId = f.Branch.Id, IngredientId = flour.Id, Type = "Production", Quantity = -3m, Reference = "bake", MovedAtUtc = DateTime.UtcNow },
            new WastageRecord { TenantId = f.TenantId, BranchId = f.Branch.Id, IngredientId = flour.Id, Quantity = 1m, Reason = "spill", WastedOn = day });
        await f.Db.SaveChangesAsync();
        var service = f.Service();
        var valuation = await service.GetAsync("inventory", new(day, day, f.Branch.Id, Metric: "valuation"), default);
        var usage = await service.GetAsync("inventory", new(day, day, f.Branch.Id, Metric: "usage"), default);
        var wastage = await service.GetAsync("inventory", new(day, day, f.Branch.Id, Metric: "wastage"), default);
        var reorder = await service.GetAsync("inventory", new(day, day, f.Branch.Id, Metric: "reorder-list"), default);
        Assert.Equal(20m, Assert.Single(valuation!.Items).Value);
        Assert.Equal(3m, Assert.Single(usage!.Items).Value);
        Assert.Equal(1m, Assert.Single(wastage!.Items).Value);
        Assert.Equal("Flour", Assert.Single(reorder!.Items).Label);
    }

    private sealed class Fixture
    {
        private Fixture(AppDbContext db, Branch branch, IHttpContextAccessor accessor, TenantContext tenant, string databaseName, Guid tenantId)
        { Db = db; Branch = branch; Accessor = accessor; Tenant = tenant; DatabaseName = databaseName; TenantId = tenantId; OrderId = db.Orders.Select(x => x.Id).First(); }
        public AppDbContext Db { get; } public Branch Branch { get; } public IHttpContextAccessor Accessor { get; }
        public TenantContext Tenant { get; } public Guid TenantId { get; } public string DatabaseName { get; } public Guid OrderId { get; }
        public ReportService Service() => new(Db, new BranchScope(Db, new TestUser(), Accessor));
        public static async Task<Fixture> CreateAsync(string permission, bool assignedBranch = false)
        {
            var tenantId = Guid.NewGuid(); var context = new TenantContext(); context.Set("reports.local", tenantId);
            var databaseName = "report-" + Guid.NewGuid().ToString("N");
            var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(databaseName).Options, context, new TestUser());
            var branch = new Branch { TenantId = tenantId, Name = "Test", Code = "TEST" };
            var baseOrder = new Order { TenantId = tenantId, BranchId = branch.Id, OrderNumber = "BASE", GrandTotal = 100m, Status = OrderStatus.Draft };
            db.AddRange(new Tenant { Id = tenantId, Name = "Reports", Slug = "reports" }, branch, baseOrder);
            var userId = Guid.Parse("be40df62-7172-471f-a6fd-a82da99b22b8");
            if (assignedBranch) db.UserBranches.Add(new UserBranch { TenantId = tenantId, BranchId = branch.Id, UserId = userId });
            await db.SaveChangesAsync(); baseOrder.CreatedAt = DateTime.UtcNow.AddYears(-1); await db.SaveChangesAsync();
            var claims = new List<Claim> { new("permission", permission) };
            if (permission == "reports.view-branch") claims.Add(new("permission", "branches.view"));
            if (permission != "reports.view-branch") claims.Add(new("permission", "branches.view-all"));
            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
            var accessor = new FixedAccessor(new DefaultHttpContext { User = principal });
            return new(db, branch, accessor, context, databaseName, tenantId);
        }
    }
    private sealed class FixedAccessor(HttpContext context) : IHttpContextAccessor { public HttpContext? HttpContext { get; set; } = context; }
    private sealed class TestUser : ICurrentUser { public string? UserId => "be40df62-7172-471f-a6fd-a82da99b22b8"; }
    private sealed class CapturingSender(TenantContext tenant) : INotificationSender
    {
        public NotificationEmail? Email { get; private set; }
        public Guid? TenantIdAtSend { get; private set; }
        public Task SendAsync(NotificationEmail email, CancellationToken cancellationToken) { Email = email; TenantIdAtSend = tenant.TenantId; return Task.CompletedTask; }
    }
}
