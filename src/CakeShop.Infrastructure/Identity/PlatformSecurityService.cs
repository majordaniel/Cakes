using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Tenants;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace CakeShop.Infrastructure.Identity;

public sealed class PlatformSecurityService(
    AppDbContext db,
    TenantContext tenantContext,
    ICurrentUser currentUser,
    IPasswordHasher<User> passwordHasher,
    IConfiguration configuration,
    IHttpContextAccessor httpContextAccessor)
{
    private static readonly TimeSpan InviteLifetime = TimeSpan.FromDays(7);

    public async Task<IReadOnlyList<PlatformUserResponse>> ListUsersAsync(CancellationToken ct)
    {
        EnsurePlatformAdmin("platform.users.view");
        return await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.UserType == UserType.Platform && !x.IsDeleted)
            .OrderBy(x => x.Email)
            .Select(x => new PlatformUserResponse(x.Id, x.Email, x.FullName, x.PlatformRole ?? "Support", x.IsActive, x.LastLoginAt))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<TenantAdminResponse>> ListTenantAdminsAsync(Guid tenantId, CancellationToken ct)
    {
        EnsurePlatformAdmin("platform.impersonation.start");
        return await (from user in db.Users.IgnoreQueryFilters().AsNoTracking()
                      join userRole in db.UserRoles.IgnoreQueryFilters().AsNoTracking() on user.Id equals userRole.UserId
                      join role in db.Roles.IgnoreQueryFilters().AsNoTracking() on userRole.RoleId equals role.Id
                      where user.TenantId == tenantId && user.UserType == UserType.Staff && user.IsActive && !user.IsDeleted && role.Code == "business-owner"
                      orderby user.FullName
                      select new TenantAdminResponse(user.Id, user.Email, user.FullName)).Distinct().ToListAsync(ct);
    }

    public async Task<(PlatformUserResponse User, string InviteToken)> InviteAsync(InvitePlatformUserRequest request, CancellationToken ct)
    {
        EnsurePlatformAdmin("platform.users.manage");
        var normalized = request.Email.Trim().ToUpperInvariant();
        if (await db.Users.IgnoreQueryFilters().AnyAsync(x => x.NormalizedEmail == normalized && !x.IsDeleted, ct))
            throw new InvalidOperationException("A platform user with this email already exists.");
        if (await db.PlatformUserInvites.IgnoreQueryFilters().AnyAsync(x => x.NormalizedEmail == normalized && x.AcceptedAt == null && !x.IsDeleted, ct))
            throw new InvalidOperationException("An active invitation already exists for this email.");

        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        var invite = new PlatformUserInvite
        {
            Email = request.Email.Trim(), NormalizedEmail = normalized, FullName = request.FullName.Trim(),
            PlatformRole = request.PlatformRole, InviteTokenHash = Hash(token), ExpiresAt = DateTime.UtcNow.Add(InviteLifetime)
        };
        db.PlatformUserInvites.Add(invite);
        AddAudit("platform.user.invited", "PlatformUserInvite", invite.Id, null);
        await db.SaveChangesAsync(ct);
        return (new PlatformUserResponse(Guid.Empty, invite.Email, invite.FullName, invite.PlatformRole, false, null), token);
    }

    public async Task<PlatformUserResponse?> AcceptInviteAsync(AcceptPlatformInviteRequest request, CancellationToken ct)
    {
        EnsurePlatformContext();
        var invite = await db.PlatformUserInvites.IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.InviteTokenHash == Hash(request.InviteToken) && x.AcceptedAt == null && !x.IsDeleted, ct);
        if (invite is null || invite.ExpiresAt <= DateTime.UtcNow) return null;
        var user = new User
        {
            Email = invite.Email, NormalizedEmail = invite.NormalizedEmail, FullName = invite.FullName,
            UserType = UserType.Platform, PlatformRole = invite.PlatformRole, IsActive = true
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        db.Users.Add(user);
        invite.AcceptedAt = DateTime.UtcNow;
        AddAudit("platform.user.invite.accepted", "User", user.Id, null);
        await db.SaveChangesAsync(ct);
        return new PlatformUserResponse(user.Id, user.Email, user.FullName, user.PlatformRole!, user.IsActive, user.LastLoginAt);
    }

    public async Task<PlatformUserResponse?> UpdateUserAsync(Guid userId, UpdatePlatformUserRequest request, CancellationToken ct)
    {
        EnsurePlatformAdmin("platform.users.manage");
        var user = await db.Users.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Id == userId && x.UserType == UserType.Platform && !x.IsDeleted, ct);
        if (user is null) return null;
        if (user.Id == CurrentId() && !request.IsActive) throw new InvalidOperationException("You cannot suspend your own platform account.");
        if (user.PlatformRole == "SuperAdmin" && request.PlatformRole != "SuperAdmin" &&
            await db.Users.IgnoreQueryFilters().CountAsync(x => x.UserType == UserType.Platform && x.PlatformRole == "SuperAdmin" && x.IsActive && !x.IsDeleted, ct) <= 1)
            throw new InvalidOperationException("At least one active Super Admin is required.");
        user.PlatformRole = request.PlatformRole;
        user.IsActive = request.IsActive;
        AddAudit("platform.user.updated", "User", user.Id, null);
        await db.SaveChangesAsync(ct);
        return new PlatformUserResponse(user.Id, user.Email, user.FullName, user.PlatformRole, user.IsActive, user.LastLoginAt);
    }

    public async Task<ImpersonationResponse?> StartImpersonationAsync(Guid tenantId, Guid targetUserId, StartImpersonationRequest request, CancellationToken ct)
    {
        EnsurePlatformAdmin("platform.impersonation.start");
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length < 10)
            throw new ArgumentException("A reason of at least 10 characters is required.", nameof(request));
        if (request.DurationMinutes is < 1 or > 120)
            throw new ArgumentException("Impersonation duration must be between 1 and 120 minutes.", nameof(request));
        var realUserId = CurrentId();
        var target = await (from user in db.Users.IgnoreQueryFilters()
                            join userRole in db.UserRoles.IgnoreQueryFilters() on user.Id equals userRole.UserId
                            join role in db.Roles.IgnoreQueryFilters() on userRole.RoleId equals role.Id
                            where user.Id == targetUserId && user.TenantId == tenantId && user.UserType == UserType.Staff &&
                                  user.IsActive && !user.IsDeleted && role.Code == "business-owner"
                            select user).Distinct().SingleOrDefaultAsync(ct);
        if (target is null) return null;
        var tenant = await db.Tenants.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Id == tenantId && !x.IsDeleted && x.Status == "Active", ct);
        if (tenant is null) return null;
        var now = DateTime.UtcNow;
        var session = new ImpersonationSession
        {
            RealUserId = realUserId, ImpersonatedUserId = target.Id, TenantId = tenantId,
            Reason = request.Reason.Trim(), StartedAt = now, ExpiresAt = now.AddMinutes(request.DurationMinutes)
        };
        db.ImpersonationSessions.Add(session);
        AddAudit("platform.impersonation.started", "ImpersonationSession", session.Id, tenantId, target.Id, session.Id);
        await db.SaveChangesAsync(ct);

        var permissions = await (from userRole in db.UserRoles.IgnoreQueryFilters().AsNoTracking()
                                 join rolePermission in db.RolePermissions.IgnoreQueryFilters().AsNoTracking() on userRole.RoleId equals rolePermission.RoleId
                                 join permission in db.Permissions.IgnoreQueryFilters().AsNoTracking() on rolePermission.PermissionId equals permission.Id
                                 where userRole.TenantId == tenantId && userRole.UserId == target.Id
                                 select permission.Code).Distinct().ToListAsync(ct);
        var token = CreateImpersonationToken(target, tenantId, permissions, session, now);
        return new ImpersonationResponse(token, session.Id, tenantId, target.Id, target.FullName, new DateTimeOffset(session.ExpiresAt, TimeSpan.Zero));
    }

    public async Task<bool> EndImpersonationAsync(Guid sessionId, CancellationToken ct)
    {
        var realUserId = CurrentId();
        var session = await db.ImpersonationSessions.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Id == sessionId && x.RealUserId == realUserId && x.EndedAt == null && x.ExpiresAt > DateTime.UtcNow, ct);
        if (session is null) return false;
        session.EndedAt = DateTime.UtcNow;
        AddAudit("platform.impersonation.ended", "ImpersonationSession", session.Id, session.TenantId, session.ImpersonatedUserId, session.Id);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<AuditLogPage> GetAuditLogsAsync(AuditLogQuery query, CancellationToken ct)
    {
        EnsurePlatformAdmin("platform.audit.view");
        var logs = db.AuditLogs.IgnoreQueryFilters().AsNoTracking().Where(x => !x.IsDeleted);
        if (query.TenantId is Guid tenantId) logs = logs.Where(x => x.TenantId == tenantId);
        if (query.ActorUserId is Guid actorId) logs = logs.Where(x => x.ActorUserId == actorId || x.UserId == actorId);
        if (!string.IsNullOrWhiteSpace(query.Action)) logs = logs.Where(x => x.Action == query.Action);
        if (query.From is DateTimeOffset from) logs = logs.Where(x => x.At >= from.UtcDateTime);
        if (query.To is DateTimeOffset to) logs = logs.Where(x => x.At < to.UtcDateTime);
        var total = await logs.CountAsync(ct);
        var items = await logs.OrderByDescending(x => x.At).Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(x => new AuditLogResponse(x.Id, x.TenantId, x.ActorUserId ?? x.UserId, x.ImpersonatedUserId, x.Action, x.Entity, x.EntityId, new DateTimeOffset(x.At, TimeSpan.Zero)))
            .ToListAsync(ct);
        return new AuditLogPage(items, query.Page, query.PageSize, total);
    }

    public async Task<string> ExportAuditCsvAsync(AuditLogQuery query, CancellationToken ct)
    {
        var page = await GetAuditLogsAsync(query with { Page = 1, PageSize = 1000 }, ct);
        var builder = new StringBuilder("Id,TenantId,ActorUserId,ImpersonatedUserId,Action,Entity,EntityId,At\n");
        foreach (var row in page.Items)
            builder.AppendLine(string.Join(',', row.Id, row.TenantId, row.ActorUserId, row.ImpersonatedUserId, Csv(row.Action), Csv(row.Entity), row.EntityId, row.At.ToString("O")));
        return builder.ToString();
    }

    private void EnsurePlatformContext()
    {
        if (!tenantContext.IsPlatformContext || tenantContext.TenantId.HasValue) throw new UnauthorizedAccessException("Platform context required.");
    }

    private void EnsurePlatformAdmin(string permission)
    {
        EnsurePlatformContext();
        if (!httpContextAccessor.HttpContext?.User.HasClaim("permission", permission) ?? true)
            throw new UnauthorizedAccessException("Platform permission required.");
    }

    private Guid CurrentId() => Guid.TryParse(currentUser.RealUserId, out var id) ? id : throw new UnauthorizedAccessException("Authenticated platform user required.");
    private Guid? EffectiveId() => Guid.TryParse(currentUser.UserId, out var id) ? id : null;

    private void AddAudit(string action, string entity, Guid entityId, Guid? tenantId, Guid? impersonatedUserId = null, Guid? sessionId = null) => db.AuditLogs.Add(new AuditLog
    {
        TenantId = tenantId, UserId = EffectiveId(), ActorUserId = CurrentId(), ImpersonatedUserId = impersonatedUserId,
        ImpersonationSessionId = sessionId, Action = action, Entity = entity, EntityId = entityId,
        IpAddress = httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString(), At = DateTime.UtcNow
    });

    private string CreateImpersonationToken(User target, Guid tenantId, IReadOnlyList<string> permissions, ImpersonationSession session, DateTime now)
    {
        var signingKey = configuration["Jwt:SigningKey"] ?? throw new InvalidOperationException("Jwt:SigningKey must be configured.");
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, target.Id.ToString()), new(JwtRegisteredClaimNames.Email, target.Email),
            new(ClaimTypes.Name, target.FullName), new("user_type", "staff"), new("tenant_id", tenantId.ToString()),
            new("real_user_id", session.RealUserId.ToString()), new("impersonated_user_id", target.Id.ToString()),
            new("impersonation_session_id", session.Id.ToString()), new("impersonation", "true")
        };
        claims.AddRange(permissions.Select(x => new Claim("permission", x)));
        var token = new JwtSecurityToken(configuration["Jwt:Issuer"] ?? "CakeShop", configuration["Jwt:Audience"] ?? "CakeShop",
            claims, now, session.ExpiresAt, new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)), SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static string Csv(string value) => $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
}
