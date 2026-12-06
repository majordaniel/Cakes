using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using CakeShop.Api.Authorization;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Auth;
using CakeShop.Application.Tenants;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Identity;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CakeShop.IntegrationTests.Identity;

public sealed class StaffIdentityTests
{
    [Fact]
    public async Task LoginIssuesJwtWithRolePermissionsAndRecordsAudit()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var response = await fixture.Service.LoginAsync(new StaffLoginRequest("baker@example.test", "StrongPassword!234"), CancellationToken.None);

        Assert.NotNull(response);
        var token = new JwtSecurityTokenHandler().ReadJwtToken(response.AccessToken);
        Assert.Contains(token.Claims, claim => claim.Type == "tenant_id" && claim.Value == fixture.TenantId.ToString());
        Assert.Contains(token.Claims, claim => claim.Type == "permission" && claim.Value == "orders.view-assigned");
        Assert.True(response.AccessTokenExpiresAt > DateTime.UtcNow);
        Assert.Equal(1, await fixture.Db.LoginAttempts.CountAsync(x => x.Succeeded));
        Assert.Contains(await fixture.Db.AuditLogs.ToListAsync(), entry => entry.Action == "staff.login.succeeded" && entry.UserId == fixture.UserId);
    }

    [Fact]
    public async Task TenantStaffCannotSignInFromMasterHostContext()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        fixture.TenantContext.Set("localhost", null, isPlatformContext: true);

        var response = await fixture.Service.LoginAsync(
            new StaffLoginRequest("baker@example.test", "StrongPassword!234"), CancellationToken.None);

        Assert.Null(response);
    }

    [Fact]
    public async Task FailedLoginsLockAccountAndSuccessfulPasswordDoesNotBypassLockout()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var result = await fixture.Service.LoginAsync(new StaffLoginRequest("baker@example.test", "wrong-password"), CancellationToken.None);
            Assert.Null(result);
        }

        var lockedLogin = await fixture.Service.LoginAsync(new StaffLoginRequest("baker@example.test", "StrongPassword!234"), CancellationToken.None);
        Assert.Null(lockedLogin);
        var user = await fixture.Db.Users.SingleAsync(x => x.Id == fixture.UserId);
        Assert.True(user.LockoutEnd > DateTime.UtcNow);
        Assert.Equal(6, await fixture.Db.LoginAttempts.CountAsync(x => !x.Succeeded));
    }

    [Fact]
    public async Task RefreshRotatesTokenAndDetectsReplayByRevokingTheFamily()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var login = await fixture.Service.LoginAsync(new StaffLoginRequest("baker@example.test", "StrongPassword!234"), CancellationToken.None);
        Assert.NotNull(login);

        var rotated = await fixture.Service.RefreshAsync(login.RefreshToken, CancellationToken.None);
        Assert.NotNull(rotated);
        Assert.NotEqual(login.RefreshToken, rotated.RefreshToken);

        var replay = await fixture.Service.RefreshAsync(login.RefreshToken, CancellationToken.None);
        Assert.Null(replay);
        var rotatedTokenReplay = await fixture.Service.RefreshAsync(rotated.RefreshToken, CancellationToken.None);
        Assert.Null(rotatedTokenReplay);
    }

    [Fact]
    public async Task HasPermissionPolicyRequiresMatchingPermissionClaim()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthorization();
        services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        await using var provider = services.BuildServiceProvider();
        var authorization = provider.GetRequiredService<IAuthorizationService>();
        var attribute = new HasPermissionAttribute("orders.create");
        var anyPermissionAttribute = new HasAnyPermissionAttribute("orders.manage", "production.manage", "collection.manage");
        var allowedPrincipal = PrincipalWithPermission("orders.create");
        var deniedPrincipal = PrincipalWithPermission("orders.view");
        var productionPrincipal = PrincipalWithPermission("production.manage");
        var tenantPrincipalWithPlatformPermission = PrincipalWithPermission("platform.tenants.create");

        Assert.Equal("permission:orders.create", attribute.Policy);
        Assert.True((await authorization.AuthorizeAsync(allowedPrincipal, resource: null, attribute.Policy!)).Succeeded);
        Assert.False((await authorization.AuthorizeAsync(deniedPrincipal, resource: null, attribute.Policy!)).Succeeded);
        Assert.True((await authorization.AuthorizeAsync(productionPrincipal, resource: null, anyPermissionAttribute.Policy!)).Succeeded);
        Assert.False((await authorization.AuthorizeAsync(deniedPrincipal, resource: null, anyPermissionAttribute.Policy!)).Succeeded);
        Assert.False((await authorization.AuthorizeAsync(tenantPrincipalWithPlatformPermission, resource: null,
            "permission:platform.tenants.create")).Succeeded);
        Assert.True((await authorization.AuthorizeAsync(PlatformPrincipal(), resource: null,
            "permission:platform.tenants.create")).Succeeded);
    }

    [Fact]
    public async Task PlatformTenantCreationAddsOwnerAndTheA6DefaultRoles()
    {
        var databaseName = $"tenant-create-{Guid.NewGuid():N}";
        using var tenantContext = new TenantContext();
        tenantContext.Set("localhost", null, isPlatformContext: true);
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(databaseName).Options;
        await using var db = new AppDbContext(options, tenantContext, new TestCurrentUser());
        var platformUserId = Guid.NewGuid();
        var platformUser = new User
        {
            Id = platformUserId,
            Email = "platform@example.test",
            NormalizedEmail = "PLATFORM@EXAMPLE.TEST",
            PasswordHash = "seeded",
            FullName = "Platform Super Admin",
            UserType = UserType.Platform,
            PlatformRole = "SuperAdmin"
        };
        db.Users.Add(platformUser);
        await db.SaveChangesAsync();

        var httpContext = new DefaultHttpContext();
        httpContext.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", platformUserId.ToString())], "test"));
        var accessor = new HttpContextAccessor { HttpContext = httpContext };
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var resolver = new TenantDomainResolver(db, cache);
        var service = new TenantCreationService(db, tenantContext, new PasswordHasher<User>(), accessor, resolver);
        var response = await service.CreateAsync(new CreateTenantWithOwnerRequest(
            "New Cakes", "new-cakes", "newcakes.localhost", "Owner Baker", "owner@newcakes.test",
            "OwnerPassword!2345", "+2348000000000"), CancellationToken.None);

        Assert.NotNull(response);
        Assert.Equal(response.TenantId, tenantContext.TenantId);
        var newTenantDomain = await resolver.ResolveDomainAsync("NEWCAKES.LOCALHOST:3000", CancellationToken.None);
        Assert.NotNull(newTenantDomain);
        Assert.Equal(response.TenantId, newTenantDomain.TenantId);
        Assert.True(await db.TenantDomains.AnyAsync(domain => domain.Host == "newcakes.localhost" && domain.IsVerified));
        Assert.Equal(11, await db.Roles.CountAsync());
        var owner = await db.Users.SingleAsync(x => x.Id == response.OwnerUserId);
        Assert.Equal(response.TenantId, owner.TenantId);
        Assert.Equal(UserType.Staff, owner.UserType);
        var ownerRole = await db.Roles.SingleAsync(x => x.Code == "business-owner");
        Assert.True(await db.UserRoles.AnyAsync(x => x.UserId == owner.Id && x.RoleId == ownerRole.Id));
        var branchManagerRole = await db.Roles.SingleAsync(x => x.Code == "branch-manager");
        var customerServiceRole = await db.Roles.SingleAsync(x => x.Code == "customer-service");
        var reassignmentPermission = await db.Permissions.SingleAsync(x => x.Code == "orders.reassign-branch");
        var overridePermission = await db.Permissions.SingleAsync(x => x.Code == "orders.override-production-edit");
        Assert.True(await db.RolePermissions.AnyAsync(x => x.RoleId == branchManagerRole.Id && x.PermissionId == reassignmentPermission.Id));
        Assert.True(await db.RolePermissions.AnyAsync(x => x.RoleId == customerServiceRole.Id && x.PermissionId == reassignmentPermission.Id));
        Assert.True(await db.RolePermissions.AnyAsync(x => x.RoleId == branchManagerRole.Id && x.PermissionId == overridePermission.Id));
        Assert.Equal(TenantPermissionCatalog.Permissions.Count, await db.Permissions.CountAsync());
        Assert.Contains(await db.AuditLogs.ToListAsync(), entry => entry.Action == "platform.tenant.created" && entry.UserId == platformUserId);

        tenantContext.Set("localhost", null, isPlatformContext: true);
        var duplicateHost = await service.CreateAsync(new CreateTenantWithOwnerRequest(
            "Another Cakes", "another-cakes", "newcakes.localhost", "Another Owner", "another@newcakes.test",
            "AnotherOwnerPassword!2345", null), CancellationToken.None);
        Assert.Null(duplicateHost);
    }

    [Fact]
    public async Task MixedPlatformAndTenantIdentityRowsStayInTheirContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"mixed-identity-scope-{Guid.NewGuid():N}")
            .Options;
        var tenantA = new Tenant { Name = "Staff Tenant A", Slug = "staff-a" };
        var tenantB = new Tenant { Name = "Staff Tenant B", Slug = "staff-b" };
        using (var root = new TenantContext())
        {
            await using var db = new AppDbContext(options, root, new TestCurrentUser());
            db.Tenants.AddRange(tenantA, tenantB);
            await db.SaveChangesAsync();
        }

        await AddScopedIdentityAsync(options, tenantA.Id, "staff-a.local", UserType.Staff, "a@example.test");
        await AddScopedIdentityAsync(options, tenantB.Id, "staff-b.local", UserType.Staff, "b@example.test");
        await AddScopedIdentityAsync(options, null, "localhost", UserType.Platform, "platform@example.test", true);

        using (var tenantScope = new TenantContext())
        {
            tenantScope.Set("staff-a.local", tenantA.Id);
            await using var db = new AppDbContext(options, tenantScope, new TestCurrentUser());
            Assert.Equal("a@example.test", (await db.Users.SingleAsync()).Email);
            Assert.Single(await db.RefreshTokens.ToListAsync());
            Assert.Single(await db.LoginAttempts.ToListAsync());
            Assert.Single(await db.AuditLogs.ToListAsync());
        }
        using (var tenantScope = new TenantContext())
        {
            tenantScope.Set("staff-b.local", tenantB.Id);
            await using var db = new AppDbContext(options, tenantScope, new TestCurrentUser());
            Assert.Equal("b@example.test", (await db.Users.SingleAsync()).Email);
        }
        using (var platformScope = new TenantContext())
        {
            platformScope.Set("localhost", null, isPlatformContext: true);
            await using var db = new AppDbContext(options, platformScope, new TestCurrentUser());
            Assert.Equal("platform@example.test", (await db.Users.SingleAsync()).Email);
        }
        using (var unresolvedScope = new TenantContext())
        {
            await using var db = new AppDbContext(options, unresolvedScope, new TestCurrentUser());
            Assert.Empty(await db.Users.ToListAsync());
        }
    }

    private static async Task AddScopedIdentityAsync(DbContextOptions<AppDbContext> options, Guid? tenantId,
        string host, UserType userType, string email, bool platform = false)
    {
        using var context = new TenantContext();
        context.Set(host, tenantId, platform);
        await using var db = new AppDbContext(options, context, new TestCurrentUser());
        var user = new User
        {
            TenantId = tenantId,
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            PasswordHash = "hashed",
            FullName = email,
            UserType = userType,
            PlatformRole = platform ? "SuperAdmin" : null
        };
        db.Users.Add(user);
        db.RefreshTokens.Add(new RefreshToken { UserId = user.Id, TenantId = tenantId, FamilyId = Guid.NewGuid(), TokenHash = Guid.NewGuid().ToString("N"), ExpiresAt = DateTime.UtcNow.AddDays(1) });
        db.LoginAttempts.Add(new LoginAttempt { TenantId = tenantId, UserId = user.Id, NormalizedEmail = user.NormalizedEmail, AttemptedAt = DateTime.UtcNow });
        db.AuditLogs.Add(new AuditLog { TenantId = tenantId, UserId = user.Id, Action = "test", Entity = "User", EntityId = user.Id });
        await db.SaveChangesAsync();
    }

    private static ClaimsPrincipal PrincipalWithPermission(string permission) =>
        new(new ClaimsIdentity([new Claim("permission", permission)], "test"));

    private static ClaimsPrincipal PlatformPrincipal() => new(new ClaimsIdentity(
        [new Claim("permission", "platform.tenants.create"), new Claim("platform_admin", "true")], "test"));

    private sealed class IdentityFixture : IAsyncDisposable
    {
        private IdentityFixture(AppDbContext db, TenantContext tenantContext, StaffIdentityService service, Guid tenantId, Guid userId)
        {
            Db = db;
            TenantContext = tenantContext;
            Service = service;
            TenantId = tenantId;
            UserId = userId;
        }

        public AppDbContext Db { get; }
        public TenantContext TenantContext { get; }
        public StaffIdentityService Service { get; }
        public Guid TenantId { get; }
        public Guid UserId { get; }

        public static async Task<IdentityFixture> CreateAsync()
        {
            var tenantContext = new TenantContext();
            var tenant = new Tenant { Name = "Identity Tenant", Slug = $"identity-{Guid.NewGuid():N}" };
            tenantContext.Set("identity.local", tenant.Id);
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"identity-{Guid.NewGuid():N}")
                .Options;
            var db = new AppDbContext(options, tenantContext, new TestCurrentUser());
            var hasher = new PasswordHasher<User>();
            var role = new Role { TenantId = tenant.Id, Code = "baker", Name = "Baker", IsSystem = true };
            var permission = new Permission { Code = "orders.view-assigned", Module = "orders", Name = "View assigned orders" };
            var user = new User
            {
                TenantId = tenant.Id,
                Email = "baker@example.test",
                NormalizedEmail = "BAKER@EXAMPLE.TEST",
                FullName = "Baker Staff",
                IsActive = true,
                UserType = UserType.Staff
            };
            user.PasswordHash = hasher.HashPassword(user, "StrongPassword!234");
            db.Tenants.Add(tenant);
            db.Roles.Add(role);
            db.Permissions.Add(permission);
            db.Users.Add(user);
            db.UserRoles.Add(new UserRole { TenantId = tenant.Id, UserId = user.Id, RoleId = role.Id });
            db.RolePermissions.Add(new RolePermission { TenantId = tenant.Id, RoleId = role.Id, PermissionId = permission.Id });
            await db.SaveChangesAsync();

            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:SigningKey"] = "IntegrationTestSigningKeyForCakeShopJwt-32Bytes",
                ["Jwt:Issuer"] = "CakeShop",
                ["Jwt:Audience"] = "CakeShop"
            }).Build();
            var service = new StaffIdentityService(db, tenantContext, hasher, configuration, new HttpContextAccessor());
            return new IdentityFixture(db, tenantContext, service, tenant.Id, user.Id);
        }

        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            TenantContext.Dispose();
        }
    }

    private sealed class TestCurrentUser : ICurrentUser
    {
        public string? UserId => null;
    }
}
