using Microsoft.AspNetCore.Authorization;

namespace CakeShop.Api.Authorization;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
public sealed class HasAnyPermissionAttribute : AuthorizeAttribute
{
    public const string PolicyPrefix = "permission-any:";

    public HasAnyPermissionAttribute(params string[] permissionCodes)
    {
        if (permissionCodes.Length == 0 || permissionCodes.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("At least one permission code is required.", nameof(permissionCodes));
        Policy = PolicyPrefix + string.Join(',', permissionCodes.Distinct(StringComparer.Ordinal));
    }
}
