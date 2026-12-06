using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;

namespace CakeShop.Api.Authorization;

public sealed class PermissionPolicyProvider : IAuthorizationPolicyProvider
{
    private readonly DefaultAuthorizationPolicyProvider _fallback;

    public PermissionPolicyProvider(IOptions<AuthorizationOptions> options) => _fallback = new DefaultAuthorizationPolicyProvider(options);

    public Task<AuthorizationPolicy> GetDefaultPolicyAsync() => _fallback.GetDefaultPolicyAsync();

    public Task<AuthorizationPolicy?> GetFallbackPolicyAsync() => _fallback.GetFallbackPolicyAsync();

    public Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (policyName.StartsWith(HasAnyPermissionAttribute.PolicyPrefix, StringComparison.Ordinal))
        {
            var permissions = policyName[HasAnyPermissionAttribute.PolicyPrefix.Length..]
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (permissions.Length == 0) return Task.FromResult<AuthorizationPolicy?>(null);
            var anyPermissionPolicy = new AuthorizationPolicyBuilder(JwtBearerDefaults.AuthenticationScheme)
                .RequireAuthenticatedUser()
                .RequireAssertion(context => permissions.Any(permission => context.User.HasClaim("permission", permission)))
                .Build();
            return Task.FromResult<AuthorizationPolicy?>(anyPermissionPolicy);
        }
        if (!policyName.StartsWith(HasPermissionAttribute.PolicyPrefix, StringComparison.Ordinal))
            return _fallback.GetPolicyAsync(policyName);
        var permission = policyName[HasPermissionAttribute.PolicyPrefix.Length..];
        if (string.IsNullOrWhiteSpace(permission)) return Task.FromResult<AuthorizationPolicy?>(null);
        var policyBuilder = new AuthorizationPolicyBuilder(JwtBearerDefaults.AuthenticationScheme)
            .RequireAuthenticatedUser()
            .RequireClaim("permission", permission);
        if (permission.StartsWith("platform.", StringComparison.Ordinal))
            policyBuilder.RequireClaim("platform_admin", "true");
        var policy = policyBuilder.Build();
        return Task.FromResult<AuthorizationPolicy?>(policy);
    }
}
