using System.Security.Claims;
using System.Security.Cryptography;
using CakeShop.Application.Tenants;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using CakeShop.Infrastructure;
using CakeShop.Infrastructure.Finance;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.Identity;

public sealed class TenantCreationService(
    AppDbContext db,
    TenantContext tenantContext,
    IPasswordHasher<User> passwordHasher,
    IHttpContextAccessor httpContextAccessor,
    ITenantDomainResolver tenantDomainResolver,
    NotificationTemplateSeeder? notificationTemplateSeeder = null)
{
    public async Task<CreatedTenantResponse?> CreateAsync(CreateTenantWithOwnerRequest request, CancellationToken cancellationToken)
    {
        if (!tenantContext.IsPlatformContext)
            throw new UnauthorizedAccessException("Tenant onboarding is only allowed in the platform context.");
        var slug = request.Slug.Trim().ToLowerInvariant();
        var host = TenantHost.Normalize(request.PrimaryHost);
        if (host is null) return null;
        if (string.Equals(host, tenantContext.Host, StringComparison.OrdinalIgnoreCase)) return null;
        if (await db.Tenants.AnyAsync(x => x.Slug == slug, cancellationToken)) return null;
        // Platform onboarding must check globally unique hosts before the new tenant context is set.
        if (await db.TenantDomains.IgnoreQueryFilters().AnyAsync(x => x.Host == host && !x.IsDeleted, cancellationToken)) return null;

        var tenant = new Tenant
        {
            Name = request.TenantName.Trim(),
            Slug = slug,
            Status = "Active",
            TimeZone = string.IsNullOrWhiteSpace(request.TimeZone) ? "Africa/Lagos" : request.TimeZone.Trim(),
            Currency = string.IsNullOrWhiteSpace(request.Currency) ? "NGN" : request.Currency.Trim().ToUpperInvariant()
        };
        var email = request.OwnerEmail.Trim();
        var owner = new User
        {
            TenantId = tenant.Id,
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            Phone = request.OwnerPhone?.Trim(),
            NormalizedPhone = string.IsNullOrWhiteSpace(request.OwnerPhone) ? null : NormalizePhone(request.OwnerPhone),
            FullName = request.OwnerFullName.Trim(),
            IsActive = true,
            UserType = UserType.Staff
        };
        owner.PasswordHash = passwordHasher.HashPassword(owner, request.OwnerPassword);

        var knownPermissions = await db.Permissions.ToDictionaryAsync(x => x.Code, cancellationToken);
        foreach (var definition in TenantPermissionCatalog.Permissions)
        {
            if (knownPermissions.ContainsKey(definition.Code)) continue;
            var permission = new Permission { Code = definition.Code, Module = definition.Module, Name = definition.Name };
            db.Permissions.Add(permission);
            knownPermissions.Add(permission.Code, permission);
        }

        tenantContext.Set(host, tenant.Id);
        db.Tenants.Add(tenant);
        db.TenantDomains.Add(new TenantDomain
        {
            TenantId = tenant.Id,
            Host = host,
            IsPrimary = true,
            IsVerified = host == "localhost" || host.EndsWith(".localhost", StringComparison.Ordinal),
            SslStatus = host == "localhost" || host.EndsWith(".localhost", StringComparison.Ordinal) ? "Active" : "Pending",
            VerificationToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant(),
            VerificationMethod = host == "localhost" || host.EndsWith(".localhost", StringComparison.Ordinal) ? "LocalDevelopment" : "HttpChallenge",
            VerifiedAt = host == "localhost" || host.EndsWith(".localhost", StringComparison.Ordinal) ? DateTime.UtcNow : null
        });
        db.Users.Add(owner);
        foreach (var roleDefinition in TenantPermissionCatalog.DefaultRoles)
        {
            var role = new Role { TenantId = tenant.Id, Code = roleDefinition.Code, Name = roleDefinition.Name, IsSystem = true };
            db.Roles.Add(role);
            foreach (var permissionCode in roleDefinition.Permissions)
                db.RolePermissions.Add(new RolePermission
                {
                    TenantId = tenant.Id,
                    RoleId = role.Id,
                    PermissionId = knownPermissions[permissionCode].Id
                });
            if (roleDefinition.Code == "business-owner")
                db.UserRoles.Add(new UserRole { TenantId = tenant.Id, UserId = owner.Id, RoleId = role.Id });
        }

        var actor = Guid.TryParse(httpContextAccessor.HttpContext?.User.FindFirstValue("sub"), out var actorId)
            ? actorId
            : (Guid?)null;
        db.AuditLogs.Add(new AuditLog
        {
            TenantId = tenant.Id,
            UserId = actor,
            Action = "platform.tenant.created",
            Entity = "Tenant",
            EntityId = tenant.Id,
            IpAddress = httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString(),
            At = DateTime.UtcNow
        });

        await db.SaveChangesAsync(cancellationToken);
        await LedgerService.SeedChartAsync(db, tenant.Id, cancellationToken);
        if (notificationTemplateSeeder is not null)
            await notificationTemplateSeeder.SeedTenantAsync(tenant.Id, cancellationToken);
        tenantDomainResolver.Invalidate(host);
        return new CreatedTenantResponse(tenant.Id, tenant.Name, tenant.Slug, host, owner.Id);
    }

    private static string NormalizePhone(string phone) => new(phone.Where(char.IsDigit).ToArray());
}
