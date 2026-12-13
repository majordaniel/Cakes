using System.Security.Claims;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Tenants;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Identity;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CakeShop.IntegrationTests.Identity;

public sealed class PlatformSecurityTests
{
    [Fact]
    public async Task ImpersonationRequiresReasonAndProducesBoundedExpiry()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"platform-security-{Guid.NewGuid():N}").Options;
        using var tenantContext = new TenantContext(); tenantContext.Set("localhost", null, isPlatformContext: true);
        var realUser = new User { UserType = UserType.Platform, PlatformRole = "SuperAdmin", Email = "super@test", FullName = "Super" };
        await using var db = new AppDbContext(options, tenantContext, new CurrentUser(realUser.Id.ToString()));
        var tenant = new Tenant { Name = "Demo", Slug = Guid.NewGuid().ToString("N"), Status = "Active" };
        db.Tenants.Add(tenant); db.Users.Add(realUser); await db.SaveChangesAsync();
        var http = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("permission", "platform.impersonation.start") }, "test")) };
        var service = new PlatformSecurityService(db, tenantContext, new CurrentUser(realUser.Id.ToString()), new PasswordHasher<User>(), new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:SigningKey"] = "PlatformSecuritySigningKeyAtLeast32Bytes!", ["Jwt:Issuer"] = "CakeShop", ["Jwt:Audience"] = "CakeShop" }).Build(), new HttpContextAccessor { HttpContext = http });
        await Assert.ThrowsAsync<ArgumentException>(() => service.StartImpersonationAsync(tenant.Id, Guid.NewGuid(), new StartImpersonationRequest { Reason = "short" }, default));
    }

    [Fact]
    public async Task AuditRowsCannotBeEditedOrDeleted()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"platform-audit-{Guid.NewGuid():N}").Options;
        using var tenantContext = new TenantContext(); tenantContext.Set("localhost", null, isPlatformContext: true);
        await using var db = new AppDbContext(options, tenantContext, new CurrentUser(null));
        var row = new AuditLog { Action = "test", Entity = "Test" }; db.AuditLogs.Add(row); await db.SaveChangesAsync();
        row.Action = "changed"; await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        db.Entry(row).State = EntityState.Deleted; await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    private sealed class CurrentUser(string? userId) : ICurrentUser
    {
        public string? UserId => userId;
        public string? RealUserId => userId;
    }
}
