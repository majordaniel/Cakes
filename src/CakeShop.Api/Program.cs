using CakeShop.Api.Middleware;
using CakeShop.Api;
using CakeShop.Infrastructure.Seeding;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using CakeShop.Infrastructure.Identity;
using CakeShop.Application.Abstractions;
using CakeShop.Domain.Entities;
using CakeShop.Api.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using System.Threading.RateLimiting;
using Serilog;
using FluentValidation;
using CakeShop.Application.BusinessSetup;
using CakeShop.Api.Validation;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Application.Catalog;
using CakeShop.Infrastructure.Catalog;
using CakeShop.Infrastructure.Files;
using Microsoft.Extensions.FileProviders;
using CakeShop.Infrastructure.Storefront;
using CakeShop.Infrastructure;
using Microsoft.AspNetCore.OutputCaching;
using Hangfire;
using CakeShop.Infrastructure.Finance;
using CakeShop.Infrastructure.Inventory;
using CakeShop.Infrastructure.Reports;
using CakeShop.Infrastructure.Promotions;
using CakeShop.Infrastructure.Plans;
using CakeShop.Application.Cms;
using CakeShop.Infrastructure.Cms;
using CakeShop.Api.Security;

var builder = WebApplication.CreateBuilder(args);
var fileStoragePath = builder.Configuration["FileStorage:LocalPath"]
    ?? throw new InvalidOperationException("FileStorage:LocalPath must be configured.");
var fileStorageRoot = Path.GetFullPath(fileStoragePath, builder.Environment.ContentRootPath);

builder.Host.UseSerilog((context, services, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("Application", "CakeShop.Api"));

var connectionStringName = builder.Configuration["Database:ConnectionStringName"]
    ?? throw new InvalidOperationException("Database:ConnectionStringName must be configured.");
var connectionString = builder.Configuration.GetConnectionString(connectionStringName);
var effectiveConnectionString = string.IsNullOrWhiteSpace(connectionString)
    ? "Server=localhost;Database=CakeShop;Trusted_Connection=True;TrustServerCertificate=True"
    : connectionString;
var hangfireConnectionString = builder.Configuration.GetConnectionString("HangfireConnection");
var effectiveHangfireConnectionString = string.IsNullOrWhiteSpace(hangfireConnectionString)
    ? effectiveConnectionString
    : hangfireConnectionString;
builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlServer(effectiveConnectionString));
builder.Services.AddHangfire(configuration => configuration.UseSqlServerStorage(effectiveHangfireConnectionString));
var runHangfireWorkers = !builder.Environment.IsEnvironment("Testing") && !string.IsNullOrWhiteSpace(connectionString);
if (runHangfireWorkers)
    builder.Services.AddHangfireServer(options => options.WorkerCount = builder.Configuration.GetValue<int>("Hangfire:WorkerCount"));
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>(name: "database");
builder.Services.AddMemoryCache();
builder.Services.AddOutputCache(options => options.AddPolicy("StoreCatalog", policy => policy
    .Expire(TimeSpan.FromMinutes(2)).Tag("catalog").SetVaryByHeader("Host", "X-Tenant-Host")));
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<IPasswordHasher<CustomerAccount>, PasswordHasher<CustomerAccount>>();
builder.Services.AddScoped<TenantContext>();
builder.Services.AddScoped<ITenantProvider>(services => services.GetRequiredService<TenantContext>());
builder.Services.AddScoped<ITenantDomainResolver, TenantDomainResolver>();
builder.Services.AddScoped<StoreConfigService>();
builder.Services.AddScoped<DemoTenantSeeder>();
builder.Services.AddScoped<DemoIdentityAndOrdersSeeder>();
builder.Services.AddScoped<PlansAndFeatureFlagsSeeder>();
builder.Services.AddScoped<DemoFinanceReportsSeeder>();
builder.Services.AddScoped<DemoAssetSeeder>();
builder.Services.AddScoped<DemoOperationsSeeder>();
builder.Services.AddScoped<DemoPhaseFiveSeeder>();
builder.Services.AddScoped<StaffIdentityService>();
builder.Services.AddScoped<CustomerIdentityService>();
builder.Services.AddScoped<TenantCreationService>();
builder.Services.AddScoped<PlatformConsoleService>();
builder.Services.AddScoped<PlatformSecurityService>();
builder.Services.AddScoped<FeatureFlagService>();
builder.Services.AddScoped<PlanLimitService>();
builder.Services.AddScoped<PlatformPlansService>();
builder.Services.AddScoped<TenantPermissionSeeder>();
builder.Services.AddScoped<PlatformAdminSeeder>();
builder.Services.AddScoped<BranchScope>();
builder.Services.AddScoped<BranchService>();
builder.Services.AddScoped<DeliveryZoneService>();
builder.Services.AddScoped<CapacityService>();
builder.Services.AddScoped<BrandService>();
builder.Services.AddScoped<CategoryService>();
builder.Services.AddScoped<ProductService>();
builder.Services.AddScoped<ProductOptionService>();
builder.Services.AddScoped<AddOnService>();
builder.Services.AddScoped<BranchProductService>();
builder.Services.AddScoped<PricingService>();
builder.Services.AddScoped<StorefrontCatalogService>();
builder.Services.AddScoped<StorefrontBranchService>();
builder.Services.AddScoped<StorefrontDeliveryService>();
builder.Services.AddScoped<AvailabilityService>();
builder.Services.AddScoped<ExpiredCapacityReservationJob>();
builder.Services.AddScoped<CartService>();
builder.Services.AddScoped<PromotionService>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddScoped<OrderManagementService>();
builder.Services.AddScoped<RefundService>();
builder.Services.AddScoped<LedgerService>();
builder.Services.AddScoped<ExpenseService>();
builder.Services.AddScoped<CashUpService>();
builder.Services.AddScoped<InventoryService>();
builder.Services.AddScoped<FinanceReportingService>();
builder.Services.AddScoped<ReportService>();
builder.Services.AddScoped<SavedReportService>();
builder.Services.AddScoped<ICmsService, CmsService>();
builder.Services.AddScoped<RichTextSanitizer>();
builder.Services.AddScoped<SavedReportDeliveryJob>();
builder.Services.AddScoped<IReportScheduler, HangfireReportScheduler>();
builder.Services.AddScoped<LedgerBackfillJob>();
builder.Services.AddScoped<ProductionService>();
builder.Services.AddScoped<CollectionService>();
builder.Services.AddScoped<LogisticsService>();
builder.Services.AddScoped<CustomerOrderService>();
builder.Services.AddScoped<CustomerOrderActionService>();
builder.Services.AddScoped<CustomerPortalService>();
builder.Services.AddScoped<OrderExpiryJob>();
builder.Services.AddHttpClient<PaystackPaymentGateway>(client => client.BaseAddress = new Uri("https://api.paystack.co/"));
builder.Services.AddHttpClient<FlutterwavePaymentGateway>(client => client.BaseAddress = new Uri("https://api.flutterwave.com/v3/"));
builder.Services.AddTransient<IPaymentGateway>(services => services.GetRequiredService<PaystackPaymentGateway>());
builder.Services.AddTransient<IPaymentGateway>(services => services.GetRequiredService<FlutterwavePaymentGateway>());
builder.Services.AddScoped<PaymentsService>();
builder.Services.AddScoped<PaymentAbandonmentJob>();
builder.Services.AddScoped<NotificationQueue>();
builder.Services.AddScoped<INotificationQueue>(services => services.GetRequiredService<NotificationQueue>());
builder.Services.AddScoped<INotificationScheduler, HangfireNotificationScheduler>();
builder.Services.AddScoped<NotificationDeliveryService>();
builder.Services.AddScoped<NotificationDeliveryJob>();
builder.Services.AddScoped<NotificationTemplateSeeder>();
builder.Services.AddScoped<CakeShop.Infrastructure.Notifications.NotificationAdminService>();
builder.Services.AddScoped<OrderRiskNotificationService>();
builder.Services.AddScoped<OrderRiskNotificationJob>();
builder.Services.AddScoped<CustomerSpecialDateReminderService>();
builder.Services.AddScoped<CustomerSpecialDateReminderJob>();
builder.Services.AddScoped<ReviewRequestJob>();
builder.Services.AddScoped<LowStockAlertJob>();
builder.Services.AddScoped<OrderAutoCloseJob>();
builder.Services.AddScoped<AbandonedCartReminderJob>();
builder.Services.AddScoped<SmtpNotificationSender>();
builder.Services.AddHttpClient<SendGridNotificationSender>();
builder.Services.AddScoped<INotificationSender, ConfiguredNotificationSender>();
builder.Services.AddScoped<ISmsNotificationSender, FeatureFlaggedSmsNotificationSender>();
builder.Services.AddScoped<IWhatsAppNotificationSender, FeatureFlaggedWhatsAppNotificationSender>();
builder.Services.AddSingleton<IFileStorage>(new LocalFileStorage(fileStorageRoot));
builder.Services.AddScoped<FluentValidationActionFilter>();
builder.Services.AddScoped<UploadValidationFilter>();
builder.Services.AddValidatorsFromAssemblyContaining<BranchRequestValidator>();

var jwtSigningKey = builder.Configuration["Jwt:SigningKey"];
if (string.IsNullOrWhiteSpace(jwtSigningKey) || jwtSigningKey.StartsWith("__SET_", StringComparison.Ordinal) || Encoding.UTF8.GetByteCount(jwtSigningKey) < 32)
    throw new InvalidOperationException("Jwt:SigningKey must be configured with at least 32 bytes.");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidateAudience = true,
        ValidAudience = builder.Configuration["Jwt:Audience"],
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSigningKey)),
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(30)
    };
});
builder.Services.AddAuthorization(options => options.AddPolicy("customer", policy => policy.RequireAuthenticatedUser()
    .RequireClaim("user_type", "customer").RequireClaim("tenant_id").RequireClaim("customer_id")));
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
var rateOptions = builder.Configuration.GetSection("RateLimiting");
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = (context, _) =>
    {
        var retry = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter) ? retryAfter : TimeSpan.FromSeconds(60);
        context.HttpContext.Response.Headers.RetryAfter = Math.Max(1, (int)Math.Ceiling(retry.TotalSeconds)).ToString();
        context.HttpContext.Response.ContentType = "application/json";
        return new ValueTask(context.HttpContext.Response.WriteAsync("{\"code\":\"RATE_LIMITED\",\"message\":\"Too many requests. Try again later.\"}"));
    };
    AddPolicy(options, "staff-auth", "Login", "StaffAuth");
    AddPolicy(options, "customer-login", "Login", "CustomerLogin");
    AddPolicy(options, "otp-request", "OtpRequest", "OtpRequest");
    AddPolicy(options, "otp-verify", "OtpVerify", "OtpVerify");
    AddPolicy(options, "password-reset", "PasswordReset", "PasswordReset");
    AddPolicy(options, "checkout", "Checkout", "Checkout");
    AddPolicy(options, "tracking", "Tracking", "Tracking");

    void AddPolicy(RateLimiterOptions target, string name, string section, string legacySection)
    {
        var sectionValues = rateOptions.GetSection(section);
        var permit = sectionValues.GetValue<int?>("PermitLimit") ?? rateOptions.GetValue<int>($"{legacySection}:PermitLimit");
        var minutes = sectionValues.GetValue<int?>("WindowMinutes") ?? rateOptions.GetValue<int>($"{legacySection}:WindowMinutes");
        target.AddPolicy(name, context => RateLimitPartition.GetFixedWindowLimiter(
            $"{context.Request.Host.Host}:{context.Connection.RemoteIpAddress?.ToString() ?? "unknown"}:{context.User.FindFirst("sub")?.Value ?? context.Request.Headers["X-Account-Key"].FirstOrDefault() ?? "anonymous"}",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = Math.Max(1, permit), Window = TimeSpan.FromMinutes(Math.Max(1, minutes)), QueueLimit = 0, AutoReplenishment = true }));
    }
});

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddControllers(options =>
{
    options.Filters.AddService<FluentValidationActionFilter>();
    options.Filters.AddService<UploadValidationFilter>();
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options => options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
{
    Title = "CakeShop API",
    Version = "v1",
    Description = "Cake and pastry commerce platform API"
}));

var app = builder.Build();
if (builder.Configuration.GetValue<bool>("Seeding:Enabled") && !app.Environment.IsDevelopment())
    throw new InvalidOperationException("Seeding:Enabled may only be true in the Development environment.");
Directory.CreateDirectory(fileStorageRoot);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(fileStorageRoot),
    RequestPath = "/uploads"
});
if (app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Testing") && !string.IsNullOrWhiteSpace(connectionString))
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    if (builder.Configuration.GetValue<bool>("Seeding:Enabled"))
    {
        await scope.ServiceProvider.GetRequiredService<DemoTenantSeeder>().SeedAsync(CancellationToken.None);
        await scope.ServiceProvider.GetRequiredService<DemoAssetSeeder>().SeedAsync(CancellationToken.None);
        await scope.ServiceProvider.GetRequiredService<TenantPermissionSeeder>().SeedDefaultsForAllTenantsAsync(CancellationToken.None);
        await scope.ServiceProvider.GetRequiredService<DemoIdentityAndOrdersSeeder>().SeedAsync(CancellationToken.None);
        await scope.ServiceProvider.GetRequiredService<DemoFinanceReportsSeeder>().SeedAsync(CancellationToken.None);
        await scope.ServiceProvider.GetRequiredService<DemoOperationsSeeder>().SeedAsync(CancellationToken.None);
        await scope.ServiceProvider.GetRequiredService<DemoPhaseFiveSeeder>().SeedAsync(CancellationToken.None);
        await scope.ServiceProvider.GetRequiredService<PlatformAdminSeeder>().SeedAsync(CancellationToken.None);
        await scope.ServiceProvider.GetRequiredService<PlansAndFeatureFlagsSeeder>().SeedAsync(CancellationToken.None);
        await scope.ServiceProvider.GetRequiredService<NotificationTemplateSeeder>().SeedAllAsync(CancellationToken.None);
    }
}
if (runHangfireWorkers)
    app.Services.GetRequiredService<IRecurringJobManager>().AddOrUpdate<ExpiredCapacityReservationJob>("capacity-reservation-expiry",
        job => job.ReleaseAllTenantsAsync(CancellationToken.None), "*/2 * * * *", new RecurringJobOptions());
if (runHangfireWorkers)
    app.Services.GetRequiredService<IRecurringJobManager>().AddOrUpdate<OrderExpiryJob>("unpaid-order-expiry",
        job => job.ExpireAllTenantsAsync(CancellationToken.None), "*/2 * * * *", new RecurringJobOptions());
if (runHangfireWorkers)
    app.Services.GetRequiredService<IRecurringJobManager>().AddOrUpdate<PaymentAbandonmentJob>("payment-attempt-expiry",
        job => job.AbandonAllTenantsAsync(CancellationToken.None), "*/5 * * * *", new RecurringJobOptions());
if (runHangfireWorkers)
    app.Services.GetRequiredService<IRecurringJobManager>().AddOrUpdate<OrderRiskNotificationJob>("order-risk-notifications",
        job => job.AlertAllTenantsAsync(CancellationToken.None), "0 * * * *", new RecurringJobOptions());
if (runHangfireWorkers)
    app.Services.GetRequiredService<IRecurringJobManager>().AddOrUpdate<CustomerSpecialDateReminderJob>("customer-special-date-reminders",
        job => job.SendAllTenantsAsync(CancellationToken.None), "0 8 * * *", new RecurringJobOptions());
if (runHangfireWorkers)
    app.Services.GetRequiredService<IRecurringJobManager>().AddOrUpdate<ReviewRequestJob>("review-requests",
        job => job.SendAllTenantsAsync(CancellationToken.None), "*/15 * * * *", new RecurringJobOptions());
if (runHangfireWorkers)
    app.Services.GetRequiredService<IRecurringJobManager>().AddOrUpdate<LowStockAlertJob>("low-stock-alerts",
        job => job.AlertAllTenantsAsync(CancellationToken.None), "0 * * * *", new RecurringJobOptions());
if (runHangfireWorkers)
    app.Services.GetRequiredService<IRecurringJobManager>().AddOrUpdate<OrderAutoCloseJob>("order-auto-close",
        job => job.CloseAllTenantsAsync(CancellationToken.None), "*/15 * * * *", new RecurringJobOptions());
if (runHangfireWorkers)
    app.Services.GetRequiredService<IRecurringJobManager>().AddOrUpdate<AbandonedCartReminderJob>("abandoned-cart-reminders",
        job => job.SendAllTenantsAsync(CancellationToken.None), "0 * * * *", new RecurringJobOptions());

app.UseExceptionHandler();
app.UseSerilogRequestLogging();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseRouting();
app.UseMiddleware<TenantCorsMiddleware>();
app.UseAuthentication();
app.UseMiddleware<TenantResolutionMiddleware>();
app.UseOutputCache();
app.UseRateLimiter();
app.UseAuthorization();
if (builder.Configuration.GetValue<bool>("Hangfire:DashboardEnabled"))
    app.UseHangfireDashboard(builder.Configuration["Hangfire:DashboardPath"] ?? "/hangfire", new DashboardOptions
    {
        Authorization = [new HangfireDashboardAuthorizationFilter()]
    });
if (builder.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/swagger/v1/swagger.json", "CakeShop API v1"));
}
app.MapControllers();
app.MapHealthChecks("/health/ready");
app.Run();

public partial class Program;
