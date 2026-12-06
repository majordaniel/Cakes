using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CakeShop.Infrastructure.Identity;

public sealed class PlatformAdminSeeder(
    AppDbContext db,
    TenantContext tenantContext,
    IPasswordHasher<User> passwordHasher,
    IConfiguration configuration)
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var email = configuration["BootstrapPlatformAdmin:Email"]?.Trim();
        var password = configuration["BootstrapPlatformAdmin:Password"];
        if (string.IsNullOrWhiteSpace(email) && string.IsNullOrWhiteSpace(password)) return;
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password) || password.Length < 16)
            throw new InvalidOperationException("Bootstrap platform admin email and a password of at least 16 characters must both be configured.");

        var host = configuration["Platform:Host"] ?? "localhost";
        tenantContext.Set(host, null, isPlatformContext: true);
        var normalizedEmail = email.ToUpperInvariant();
        if (await db.Users.AnyAsync(user => user.NormalizedEmail == normalizedEmail, cancellationToken)) return;

        var user = new User
        {
            TenantId = null,
            Email = email,
            NormalizedEmail = normalizedEmail,
            FullName = "Platform Super Admin",
            UserType = UserType.Platform,
            PlatformRole = "SuperAdmin",
            IsActive = true
        };
        user.PasswordHash = passwordHasher.HashPassword(user, password);
        db.Users.Add(user);
        db.AuditLogs.Add(new AuditLog
        {
            Action = "platform.admin.bootstrapped",
            Entity = "User",
            EntityId = user.Id,
            At = DateTime.UtcNow
        });
        await db.SaveChangesAsync(cancellationToken);
    }
}
