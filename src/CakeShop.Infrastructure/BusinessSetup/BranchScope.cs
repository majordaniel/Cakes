using System.Security.Claims;
using System.Linq.Expressions;
using CakeShop.Application.Abstractions;
using CakeShop.Domain.Common;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.BusinessSetup;

public sealed class BranchScope(AppDbContext db, ICurrentUser currentUser, IHttpContextAccessor httpContextAccessor)
{
    private HashSet<string> Permissions => httpContextAccessor.HttpContext?.User
        .FindAll("permission").Select(claim => claim.Value).ToHashSet(StringComparer.Ordinal) ?? [];

    public bool CanViewAll => Permissions.Contains("branches.view-all");
    public bool CanManageAll => Permissions.Contains("branches.manage-all") ||
        (Permissions.Contains("branches.manage") && !Permissions.Contains("branches.view-assigned"));
    public bool IsAssignedBranchOnly => Permissions.Contains("branches.view-assigned") && !CanViewAll && !CanManageAll;

    public bool HasPermission(string permission) => Permissions.Contains(permission);
    public bool HasAnyPermission(params string[] permissions) => permissions.Any(Permissions.Contains);

    /// <summary>Applies the A5 assigned-branch restriction to a tenant-filtered query.</summary>
    public IQueryable<T> ForUserBranches<T>(IQueryable<T> query) where T : class, IBranchScoped
    {
        if (CanViewAll || CanManageAll) return query;
        if ((!Permissions.Contains("branches.view") && !Permissions.Contains("branches.manage")) ||
            !Guid.TryParse(currentUser.UserId, out var userId)) return query.Where(_ => false);
        return query.Where(entity => db.UserBranches.Any(assignment =>
            assignment.UserId == userId && assignment.BranchId == entity.BranchId));
    }

    public IQueryable<Branch> Apply(IQueryable<Branch> query)
    {
        if (CanViewAll || CanManageAll) return query;
        if ((!Permissions.Contains("branches.view") && !Permissions.Contains("branches.manage")) || !Guid.TryParse(currentUser.UserId, out var userId))
            return query.Where(_ => false);
        return query.Where(branch => db.UserBranches.Any(assignment => assignment.UserId == userId && assignment.BranchId == branch.Id));
    }

    public async Task<bool> CanAccessAsync(Guid branchId, CancellationToken ct)
    {
        if (CanViewAll || CanManageAll) return await db.Branches.AnyAsync(branch => branch.Id == branchId, ct);
        if ((!Permissions.Contains("branches.view") && !Permissions.Contains("branches.manage")) || !Guid.TryParse(currentUser.UserId, out var userId)) return false;
        return await db.UserBranches.AnyAsync(assignment => assignment.UserId == userId && assignment.BranchId == branchId, ct);
    }

    public async Task<bool> CanManageBranchAsync(Guid branchId, CancellationToken ct)
    {
        if (!Permissions.Contains("branches.manage")) return false;
        if (CanManageAll) return await db.Branches.AnyAsync(branch => branch.Id == branchId, ct);
        if (!Permissions.Contains("branches.view") || !Guid.TryParse(currentUser.UserId, out var userId)) return false;
        return await db.UserBranches.AnyAsync(assignment => assignment.UserId == userId && assignment.BranchId == branchId, ct);
    }

    public Task<bool> CanAccessOrderBranchAsync(Guid branchId, CancellationToken ct) => CanAccessAsync(branchId, ct);
}
