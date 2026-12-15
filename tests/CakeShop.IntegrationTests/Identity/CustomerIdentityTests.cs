using System.IdentityModel.Tokens.Jwt;
using CakeShop.Api.Controllers;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Auth;
using CakeShop.Domain.Common;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Identity;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CakeShop.IntegrationTests.Identity;

public sealed class CustomerIdentityTests
{
    [Fact]
    public async Task TenantASessionCannotRefreshOnTenantBOrCrossSpoofedTenant()
    {
        await using var fixture = await Fixture.CreateAsync();
        var issued = await fixture.Service.RegisterAsync(new("person@example.test", "+2348012345678", "StrongPassword123", "Person"), default);
        Assert.NotNull(issued);
        var token = new JwtSecurityTokenHandler().ReadJwtToken(issued.AccessToken);
        var session = await fixture.Db.CustomerRefreshTokens.SingleAsync();
        Assert.Contains(token.Claims, x => x.Type == "sub" && x.Value == session.CustomerAccountId.ToString());
        Assert.Contains(token.Claims, x => x.Type == "tenant_id" && x.Value == fixture.TenantA.Id.ToString());
        Assert.Contains(token.Claims, x => x.Type == "customer_id" && x.Value == issued.CustomerId.ToString());
        Assert.Contains(token.Claims, x => x.Type == "user_type" && x.Value == "customer");
        fixture.Context.Set("tenant-b.local", fixture.TenantB.Id);
        Assert.Null(await fixture.Service.RefreshAsync(issued.RefreshToken, default));
        Assert.Empty(await fixture.Db.CustomerRefreshTokens.ToListAsync());
    }

    [Fact]
    public async Task CustomerOwnershipPolicyRequiresCustomerIdentityAndTenantClaims()
    {
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        services.AddLogging(); services.AddAuthorization(o => o.AddPolicy("customer", p => p.RequireAuthenticatedUser()
            .RequireClaim("user_type", "customer").RequireClaim("tenant_id").RequireClaim("customer_id")));
        await using var provider = services.BuildServiceProvider();
        var auth = provider.GetRequiredService<Microsoft.AspNetCore.Authorization.IAuthorizationService>();
        var claims = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity([
            new("sub", Guid.NewGuid().ToString()), new("user_type", "customer"), new("tenant_id", Guid.NewGuid().ToString()), new("customer_id", Guid.NewGuid().ToString())], "test"));
        Assert.True((await auth.AuthorizeAsync(claims, null, "customer")).Succeeded);
        var staff = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity([
            new("user_type", "staff"), new("tenant_id", Guid.NewGuid().ToString()), new("customer_id", Guid.NewGuid().ToString())], "test"));
        Assert.False((await auth.AuthorizeAsync(staff, null, "customer")).Succeeded);
        Assert.False((await auth.AuthorizeAsync(new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity()), null, "customer")).Succeeded);
    }

    [Fact]
    public async Task TenantStaffCustomerQueriesDoNotRevealOtherTenantMemberships()
    {
        await using var fixture = await Fixture.CreateAsync();
        var account = new CustomerAccount { FullName = "Shared Person", Email = "shared@example.test", NormalizedEmail = "SHARED@EXAMPLE.TEST" };
        fixture.Db.CustomerAccounts.Add(account);
        fixture.Db.Customers.Add(new Customer { TenantId = fixture.TenantA.Id, CustomerAccountId = account.Id, Name = account.FullName });
        await fixture.Db.SaveChangesAsync();
        fixture.Context.Set("tenant-b.local", fixture.TenantB.Id);
        await using (var tenantBdb = new AppDbContext(fixture.Options, fixture.Context, new CurrentUser()))
        {
            tenantBdb.Customers.Add(new Customer { TenantId = fixture.TenantB.Id, CustomerAccountId = account.Id, Name = account.FullName });
            await tenantBdb.SaveChangesAsync();
        }
        fixture.Context.Set("tenant-a.local", fixture.TenantA.Id);
        Assert.Single(await fixture.Db.Customers.ToListAsync());
        Assert.Equal(fixture.TenantA.Id, (await fixture.Db.Customers.SingleAsync()).TenantId);
    }

    [Fact]
    public async Task HubMembershipListOnlyReturnsAuthenticatedAccountsMemberships()
    {
        await using var fixture = await Fixture.CreateAsync();
        var other = new CustomerAccount { FullName = "Other person", Email = "other@example.test", NormalizedEmail = "OTHER@EXAMPLE.TEST" };
        fixture.Db.CustomerAccounts.AddRange(fixture.Account, other);
        fixture.Db.Customers.Add(new Customer { TenantId = fixture.TenantA.Id, CustomerAccountId = fixture.Account.Id, Name = "Person" });
        await fixture.Db.SaveChangesAsync();
        fixture.Context.Set("tenant-a.local", fixture.TenantA.Id);
        fixture.Db.TenantDomains.Add(new TenantDomain { TenantId = fixture.TenantA.Id, Host = "a.example.test", IsPrimary = true, IsVerified = true });
        fixture.Db.TenantThemes.Add(new TenantTheme { TenantId = fixture.TenantA.Id, LogoUrl = "https://cdn.example.test/a.webp" });
        await fixture.Db.SaveChangesAsync();
        fixture.Context.Set("tenant-b.local", fixture.TenantB.Id);
        await using (var tenantBdb = new AppDbContext(fixture.Options, fixture.Context, new CurrentUser()))
        {
            tenantBdb.Customers.Add(new Customer { TenantId = fixture.TenantB.Id, CustomerAccountId = other.Id, Name = "Other person" });
            await tenantBdb.SaveChangesAsync();
        }
        fixture.Context.Set("platform.local", null, true);
        var memberships = await fixture.Service.GetHubAsync(fixture.Account.Id, default);
        Assert.Single(memberships);
        Assert.Equal(fixture.TenantA.Id, memberships[0].TenantId);
        Assert.Equal("https://cdn.example.test/a.webp", memberships[0].LogoUrl);
        Assert.Equal("a.example.test", memberships[0].Host);
        Assert.True(fixture.Context.IsPlatformContext);
    }

    [Fact]
    public async Task FirstHubSsoVisitRequiresJoinConsentAndCreatesMembership()
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Db.CustomerAccounts.Add(fixture.Account);
        await fixture.Db.SaveChangesAsync();
        fixture.Context.Set("platform.local", null, true);
        var issued = await fixture.Service.IssueSsoCodeAsync(fixture.Account.Id, new(fixture.TenantA.Id), default);
        Assert.NotNull(issued);
        Assert.NotNull(issued.Code);
        fixture.Context.Set("tenant-a.local", fixture.TenantA.Id);
        Assert.Null(await fixture.Service.ExchangeSsoAsync(issued.Code, false, false, default));
        var joined = await fixture.Service.ExchangeSsoAsync(issued.Code, true, true, default);
        Assert.NotNull(joined);
        var membership = await fixture.Db.Customers.SingleAsync(x => x.Id == joined.CustomerId);
        Assert.NotNull(membership.TermsAcceptedAtUtc);
        Assert.Equal("current", membership.TermsVersion);
        Assert.True(membership.MarketingConsent);
    }

    [Fact]
    public async Task HubAccountDeletionAnonymizesEveryMembershipWithoutChangingOtherCustomers()
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Db.CustomerAccounts.AddRange(fixture.Account, new CustomerAccount { FullName = "Keep me", Email = "keep@example.test", NormalizedEmail = "KEEP@EXAMPLE.TEST" });
        var ownA = new Customer { TenantId = fixture.TenantA.Id, CustomerAccountId = fixture.Account.Id, Name = "Person", Email = fixture.Account.Email };
        fixture.Db.Customers.Add(ownA); await fixture.Db.SaveChangesAsync();
        var other = await fixture.Db.CustomerAccounts.SingleAsync(x => x.NormalizedEmail == "KEEP@EXAMPLE.TEST");
        fixture.Context.Set("tenant-b.local", fixture.TenantB.Id);
        await using (var tenantBdb = new AppDbContext(fixture.Options, fixture.Context, new CurrentUser()))
        {
            tenantBdb.Customers.AddRange(new Customer { TenantId = fixture.TenantB.Id, CustomerAccountId = fixture.Account.Id, Name = "Person B" },
                new Customer { TenantId = fixture.TenantB.Id, CustomerAccountId = other.Id, Name = "Keep me" });
            await tenantBdb.SaveChangesAsync();
        }
        fixture.Context.Set("platform.local", null, true);
        Assert.True(await fixture.Service.DeleteHubAccountAsync(fixture.Account.Id, default));
        fixture.Context.Set("tenant-a.local", fixture.TenantA.Id);
        Assert.Null((await fixture.Db.Customers.SingleAsync(x => x.Id == ownA.Id)).CustomerAccountId);
        fixture.Context.Set("tenant-b.local", fixture.TenantB.Id);
        await using var verifyDb = new AppDbContext(fixture.Options, fixture.Context, new CurrentUser());
        Assert.Null((await verifyDb.Customers.SingleAsync(x => x.CustomerAccountId == null)).CustomerAccountId);
        Assert.Equal(other.Id, (await verifyDb.Customers.SingleAsync(x => x.CustomerAccountId == other.Id)).CustomerAccountId);
    }

    [Fact]
    public async Task HubContactChangesBecomeGlobalOnlyAfterVerification()
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Db.CustomerAccounts.Add(fixture.Account);
        fixture.Db.Customers.Add(new Customer { TenantId = fixture.TenantA.Id, CustomerAccountId = fixture.Account.Id, Name = "Person" });
        await fixture.Db.SaveChangesAsync();
        fixture.Context.Set("platform.local", null, true);
        Assert.True(await fixture.Service.UpdateHubAccountAsync(fixture.Account.Id,
            new HubAccountUpdateRequest("Updated Person", "new@example.test", null, null, null), default));
        Assert.Equal("person@example.test", fixture.Account.Email);
        Assert.Equal("NEW@EXAMPLE.TEST", fixture.Account.NormalizedPendingEmail);
        fixture.Db.CustomerOtps.Add(new CustomerOtp { CustomerAccountId = fixture.Account.Id, Destination = "NEW@EXAMPLE.TEST",
            Purpose = "hub-verify-email", CodeHash = HashForTest("123456"), ExpiresAt = DateTime.UtcNow.AddMinutes(5) });
        await fixture.Db.SaveChangesAsync();
        Assert.True(await fixture.Service.VerifyHubContactAsync(fixture.Account.Id, "email", "123456", default));
        Assert.Equal("new@example.test", fixture.Account.Email);
        Assert.NotNull(fixture.Account.EmailVerifiedAt);
        Assert.Equal("Updated Person", fixture.Account.FullName);
    }

    [Fact]
    public async Task SsoCodeIsSingleUseBoundToTargetTenantAndExpiresAfterSixtySeconds()
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Db.CustomerAccounts.Add(fixture.Account);
        fixture.Db.Customers.Add(new Customer { TenantId = fixture.TenantA.Id, CustomerAccountId = fixture.Account.Id, Name = fixture.Account.FullName });
        await fixture.Db.SaveChangesAsync();
        fixture.Context.Set("platform.local", null, true);
        var issued = await fixture.Service.IssueSsoCodeAsync(fixture.Account.Id, new(fixture.TenantA.Id), default);
        Assert.NotNull(issued);
        Assert.InRange((issued.ExpiresAt - DateTime.UtcNow).TotalSeconds, 0, 60);
        fixture.Context.Set("tenant-b.local", fixture.TenantB.Id);
        Assert.Null(await fixture.Service.ExchangeSsoAsync(issued.Code, default));
        fixture.Context.Set("tenant-a.local", fixture.TenantA.Id);
        Assert.NotNull(await fixture.Service.ExchangeSsoAsync(issued.Code, default));
        Assert.Null(await fixture.Service.ExchangeSsoAsync(issued.Code, default));

        fixture.Context.Set("platform.local", null, true);
        var expiring = await fixture.Service.IssueSsoCodeAsync(fixture.Account.Id, new(fixture.TenantA.Id), default);
        Assert.NotNull(expiring);
        var entity = await fixture.Db.HubSsoCodes.SingleAsync(x => x.CodeHash == HashForTest(expiring.Code));
        entity.ExpiresAt = DateTime.UtcNow.AddSeconds(-1); await fixture.Db.SaveChangesAsync();
        fixture.Context.Set("tenant-a.local", fixture.TenantA.Id);
        Assert.Null(await fixture.Service.ExchangeSsoAsync(expiring.Code, default));
    }

    [Fact]
    public async Task UnlinkedCustomerRowsAreLinkedOnlyAfterMatchingContactVerification()
    {
        await using var fixture = await Fixture.CreateAsync();
        var account = fixture.Account;
        account.PasswordHash = new PasswordHasher<CustomerAccount>().HashPassword(account, "StrongPassword123");
        account.Email = "person@example.test"; account.NormalizedEmail = "PERSON@EXAMPLE.TEST";
        var verified = new Customer { TenantId = fixture.TenantA.Id, Name = "Prior verified", Email = "person@example.test" };
        var unverified = new Customer { TenantId = fixture.TenantA.Id, Name = "Do not link", Phone = "+2348099999999" };
        fixture.Db.CustomerAccounts.Add(account); fixture.Db.Customers.AddRange(verified, unverified);
        await fixture.Db.SaveChangesAsync();
        var otp = new CustomerOtp { CustomerAccountId = account.Id, Destination = account.NormalizedEmail!,
            Purpose = "verify-email", CodeHash = HashForTest("123456"), ExpiresAt = DateTime.UtcNow.AddMinutes(5) };
        fixture.Db.CustomerOtps.Add(otp); await fixture.Db.SaveChangesAsync();
        Assert.True(await fixture.Service.VerifyAsync(new("person@example.test", "123456"), default));
        Assert.Equal(account.Id, (await fixture.Db.Customers.SingleAsync(x => x.Id == verified.Id)).CustomerAccountId);
        Assert.Null((await fixture.Db.Customers.SingleAsync(x => x.Id == unverified.Id)).CustomerAccountId);
    }

    [Fact]
    public void NonTenantIdentityEntitiesAreOnTheExplicitAllowList()
    {
        var allowList = new HashSet<Type> { typeof(CustomerAccount), typeof(CustomerLogin), typeof(CustomerOtp), typeof(HubSsoCode), typeof(Permission), typeof(Tenant), typeof(ImpersonationSession), typeof(PlatformUserInvite), typeof(Plan), typeof(FeatureFlagDefinition), typeof(PlanFeatureFlag) };
        var identityEntities = typeof(CustomerAccount).Assembly.GetTypes().Where(t => t.IsClass && !t.IsAbstract &&
            typeof(BaseEntity).IsAssignableFrom(t) && t.Namespace == typeof(CustomerAccount).Namespace).ToList();
        var nonTenant = identityEntities.Where(t => !typeof(ITenantEntity).IsAssignableFrom(t) &&
            !typeof(IOptionalTenantEntity).IsAssignableFrom(t)).ToHashSet();
        Assert.Equal(allowList, nonTenant);
        Assert.Empty(allowList.Except(identityEntities));
    }

    private static string HashForTest(string value) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value)));

    private sealed class Fixture : IAsyncDisposable
    {
        private Fixture(AppDbContext db, TenantContext context, CustomerIdentityService service, Tenant a, Tenant b, CustomerAccount account)
        { Db = db; Context = context; Service = service; TenantA = a; TenantB = b; Account = account; }
        public AppDbContext Db { get; }
        public TenantContext Context { get; }
        public CustomerIdentityService Service { get; }
        public Tenant TenantA { get; }
        public Tenant TenantB { get; }
        public CustomerAccount Account { get; }
        public DbContextOptions<AppDbContext> Options { get; private set; } = null!;
        public static async Task<Fixture> CreateAsync()
        {
            var context = new TenantContext();
            var a = new Tenant { Name = "A", Slug = Guid.NewGuid().ToString("N") };
            var b = new Tenant { Name = "B", Slug = Guid.NewGuid().ToString("N") };
            context.Set("tenant-a.local", a.Id);
            var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString("N")).Options;
            var db = new AppDbContext(options, context, new CurrentUser());
            db.Tenants.AddRange(a, b); await db.SaveChangesAsync();
            var account = new CustomerAccount { FullName = "Person", Email = "person@example.test", NormalizedEmail = "PERSON@EXAMPLE.TEST",
                Phone = "+2348012345678", NormalizedPhone = "+2348012345678" };
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
                ["Jwt:SigningKey"] = "CustomerIntegrationSigningKeyAtLeast32Bytes!", ["Jwt:Issuer"] = "CakeShop", ["Jwt:Audience"] = "CakeShop"
            }).Build();
            var service = new CustomerIdentityService(db, context, new PasswordHasher<CustomerAccount>(), config, new HttpContextAccessor());
            return new Fixture(db, context, service, a, b, account) { Options = options };
        }
        public async ValueTask DisposeAsync() { await Db.DisposeAsync(); Context.Dispose(); }
    }
    private sealed class CurrentUser : ICurrentUser { public string? UserId => null; }
}
