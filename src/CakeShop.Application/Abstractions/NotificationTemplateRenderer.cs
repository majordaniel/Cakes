using System.Text.Encodings.Web;
using System.Text.RegularExpressions;

namespace CakeShop.Application.Notifications;

public static partial class NotificationTemplateRenderer
{
    [GeneratedRegex("\\{\\{(?<key>[a-zA-Z][a-zA-Z0-9_]*)\\}\\}", RegexOptions.CultureInvariant)]
    private static partial Regex PlaceholderRegex();

    public static string Render(string template, IReadOnlyDictionary<string, string?> values)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(values);
        var rendered = PlaceholderRegex().Replace(template, match =>
        {
            var key = match.Groups["key"].Value;
            if (!values.TryGetValue(key, out var value))
                throw new InvalidOperationException($"Notification template placeholder '{key}' has no value.");
            return HtmlEncoder.Default.Encode(value ?? string.Empty);
        });
        if (rendered.Contains("{{", StringComparison.Ordinal) || rendered.Contains("}}", StringComparison.Ordinal))
            throw new InvalidOperationException("Notification template contains an invalid placeholder.");
        return rendered;
    }
}
