using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Auth;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace CakeShop.Infrastructure.Identity;

public sealed class StaffIdentityService(
    AppDbContext db,
    ITenantProvider tenantProvider,
    IPasswordHasher<User> passwordHasher,
    IConfiguration configuration,
    IHttpContextAccessor httpContextAccessor)
{
    private static readonly TimeSpan AccessTokenLifetime = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(30);
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);
    private const int FailedAttemptsBeforeLockout = 5;

    public async Task<StaffAuthResponse?> LoginAsync(StaffLoginRequest request, CancellationToken cancellationToken)
    {
        if (!tenantProvider.TenantId.HasValue && !tenantProvider.IsPlatformContext) return null;
        var now = DateTime.UtcNow;
        var email = request.Email.Trim();
        var normalizedEmail = email.ToUpperInvariant();
        var user = await db.Users.SingleOrDefaultAsync(x => x.NormalizedEmail == normalizedEmail, cancellationToken);

        if (user is null || !user.IsActive || user.LockoutEnd > now)
        {
            RecordLoginAttempt(normalizedEmail, user?.Id, succeeded: false, now);
            await db.SaveChangesAsync(cancellationToken);
            return null;
        }

        var verification = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verification == PasswordVerificationResult.Failed)
        {
            user.AccessFailedCount++;
            if (user.AccessFailedCount >= FailedAttemptsBeforeLockout)
            {
                user.LockoutEnd = now.Add(LockoutDuration);
                user.AccessFailedCount = 0;
            }
            RecordLoginAttempt(normalizedEmail, user.Id, succeeded: false, now);
            await db.SaveChangesAsync(cancellationToken);
            return null;
        }

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
            user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        user.AccessFailedCount = 0;
        user.LockoutEnd = null;
        user.LastLoginAt = now;
        var permissions = await GetPermissionCodesAsync(user, cancellationToken);
        var (accessToken, accessExpiresAt) = CreateAccessToken(user, permissions, now);
        var refreshToken = NewRefreshToken();
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TenantId = tenantProvider.TenantId,
            FamilyId = Guid.NewGuid(),
            TokenHash = Hash(refreshToken),
            ExpiresAt = now.Add(RefreshTokenLifetime)
        });
        RecordLoginAttempt(normalizedEmail, user.Id, succeeded: true, now);
        AddAudit("staff.login.succeeded", "User", user.Id, user.TenantId, user.Id);
        await db.SaveChangesAsync(cancellationToken);
        return new StaffAuthResponse(accessToken, refreshToken, accessExpiresAt);
    }

    public async Task<StaffAuthResponse?> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        if (!tenantProvider.TenantId.HasValue && !tenantProvider.IsPlatformContext) return null;
        var now = DateTime.UtcNow;
        var tokenHash = Hash(refreshToken);
        var storedToken = await db.RefreshTokens.SingleOrDefaultAsync(x => x.TokenHash == tokenHash, cancellationToken);
        if (storedToken is null) return null;

        if (storedToken.RevokedAt is not null)
        {
            await RevokeFamilyAsync(storedToken.FamilyId, now, cancellationToken);
            AddAudit("staff.refresh.reuse-detected", "RefreshToken", storedToken.Id, storedToken.TenantId, storedToken.UserId);
            await db.SaveChangesAsync(cancellationToken);
            return null;
        }
        if (storedToken.ExpiresAt <= now)
        {
            storedToken.RevokedAt = now;
            await db.SaveChangesAsync(cancellationToken);
            return null;
        }

        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == storedToken.UserId && x.IsActive, cancellationToken);
        if (user is null)
        {
            storedToken.RevokedAt = now;
            await db.SaveChangesAsync(cancellationToken);
            return null;
        }

        var permissions = await GetPermissionCodesAsync(user, cancellationToken);
        var (accessToken, accessExpiresAt) = CreateAccessToken(user, permissions, now);
        var newRefreshToken = NewRefreshToken();
        var newRefreshHash = Hash(newRefreshToken);
        storedToken.RevokedAt = now;
        storedToken.ReplacedByTokenHash = newRefreshHash;
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TenantId = storedToken.TenantId,
            FamilyId = storedToken.FamilyId,
            TokenHash = newRefreshHash,
            ExpiresAt = now.Add(RefreshTokenLifetime)
        });
        AddAudit("staff.refresh.rotated", "RefreshToken", storedToken.Id, storedToken.TenantId, user.Id);
        await db.SaveChangesAsync(cancellationToken);
        return new StaffAuthResponse(accessToken, newRefreshToken, accessExpiresAt);
    }

    public async Task<bool> LogoutAsync(string refreshToken, CancellationToken cancellationToken)
    {
        if (!tenantProvider.TenantId.HasValue && !tenantProvider.IsPlatformContext) return false;
        var token = await db.RefreshTokens.SingleOrDefaultAsync(x => x.TokenHash == Hash(refreshToken), cancellationToken);
        if (token is null || token.RevokedAt is not null) return false;
        token.RevokedAt = DateTime.UtcNow;
        AddAudit("staff.logout", "RefreshToken", token.Id, token.TenantId, token.UserId);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task<IReadOnlyList<string>> GetPermissionCodesAsync(User user, CancellationToken cancellationToken)
    {
        if (user.UserType == UserType.Platform)
            return user.PlatformRole switch
            {
                "SuperAdmin" => ["platform.dashboard.view", "platform.tenants.view", "platform.tenants.create", "platform.tenants.update", "platform.tenants.status", "platform.domains.view", "platform.domains.manage", "platform.users.view", "platform.users.manage", "platform.impersonation.start", "platform.audit.view", "platform.plans.view", "platform.plans.manage", "platform.flags.view", "platform.flags.manage"],
                "Support" => ["platform.dashboard.view", "platform.tenants.view", "platform.domains.view", "platform.impersonation.start", "platform.audit.view", "platform.plans.view", "platform.flags.view"],
                _ => []
            };
        return await (from userRole in db.UserRoles.AsNoTracking()
                      join rolePermission in db.RolePermissions.AsNoTracking() on userRole.RoleId equals rolePermission.RoleId
                      join permission in db.Permissions.AsNoTracking() on rolePermission.PermissionId equals permission.Id
                      where userRole.UserId == user.Id
                      select permission.Code).Distinct().ToListAsync(cancellationToken);
    }

    private (string Token, DateTime ExpiresAt) CreateAccessToken(User user, IReadOnlyList<string> permissions, DateTime now)
    {
        var signingKey = configuration["Jwt:SigningKey"]
            ?? throw new InvalidOperationException("Jwt:SigningKey must be configured.");
        var keyBytes = Encoding.UTF8.GetBytes(signingKey);
        if (keyBytes.Length < 32) throw new InvalidOperationException("Jwt:SigningKey must contain at least 32 bytes.");
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(ClaimTypes.Name, user.FullName),
            new("user_type", user.UserType == UserType.Platform ? "platform" : "staff")
        };
        if (user.TenantId.HasValue) claims.Add(new Claim("tenant_id", user.TenantId.Value.ToString()));
        if (user.UserType == UserType.Platform && user.PlatformRole is "SuperAdmin" or "Support")
            claims.Add(new Claim("platform_admin", "true"));
        claims.AddRange(permissions.Select(permission => new Claim("permission", permission)));
        var expiresAt = now.Add(AccessTokenLifetime);
        var credentials = new SigningCredentials(new SymmetricSecurityKey(keyBytes), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: configuration["Jwt:Issuer"] ?? "CakeShop",
            audience: configuration["Jwt:Audience"] ?? "CakeShop",
            claims: claims,
            notBefore: now,
            expires: expiresAt,
            signingCredentials: credentials);
        return (new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }

    private void RecordLoginAttempt(string normalizedEmail, Guid? userId, bool succeeded, DateTime now)
    {
        db.LoginAttempts.Add(new LoginAttempt
        {
            TenantId = tenantProvider.TenantId,
            UserId = userId,
            NormalizedEmail = normalizedEmail,
            IpAddress = httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString(),
            Succeeded = succeeded,
            AttemptedAt = now
        });
        if (!succeeded) AddAudit("staff.login.failed", "User", userId, tenantProvider.TenantId, userId);
    }

    private async Task RevokeFamilyAsync(Guid familyId, DateTime now, CancellationToken cancellationToken)
    {
        var familyTokens = await db.RefreshTokens.Where(x => x.FamilyId == familyId && x.RevokedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var token in familyTokens) token.RevokedAt = now;
    }

    private void AddAudit(string action, string entity, Guid? entityId, Guid? tenantId, Guid? actorUserId = null)
    {
        db.AuditLogs.Add(new AuditLog
        {
            TenantId = tenantId,
            UserId = actorUserId ?? (Guid.TryParse(httpContextAccessor.HttpContext?.User.FindFirst("sub")?.Value, out var userId) ? userId : null),
            Action = action,
            Entity = entity,
            EntityId = entityId,
            IpAddress = httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString(),
            At = DateTime.UtcNow
        });
    }

    private static string NewRefreshToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
