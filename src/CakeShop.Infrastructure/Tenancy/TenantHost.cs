namespace CakeShop.Infrastructure.Tenancy;

public static class TenantHost
{
    public static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;

        var candidate = value.Trim().Split(',', 2)[0].Trim();
        if (candidate.Contains("://", StringComparison.Ordinal) && Uri.TryCreate(candidate, UriKind.Absolute, out var uri))
        {
            candidate = uri.Host;
        }
        else
        {
            var pathStart = candidate.IndexOf('/');
            if (pathStart >= 0) candidate = candidate[..pathStart];

            if (candidate.StartsWith("[", StringComparison.Ordinal))
            {
                var closingBracket = candidate.IndexOf(']');
                if (closingBracket < 0) return null;
                candidate = candidate[1..closingBracket];
            }
            else
            {
                var colon = candidate.LastIndexOf(':');
                if (colon > 0 && candidate[(colon + 1)..].All(char.IsDigit))
                    candidate = candidate[..colon];
            }
        }

        candidate = candidate.Trim().TrimEnd('.').ToLowerInvariant();
        return candidate.Length is > 0 and <= 253 ? candidate : null;
    }
}
