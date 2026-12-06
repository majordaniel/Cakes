using CakeShop.Application.Notifications;

namespace CakeShop.UnitTests;

public sealed class NotificationTemplateRendererTests
{
    [Fact]
    public void RendersPlaceholdersAndEncodesValues()
    {
        var html = NotificationTemplateRenderer.Render("<p>Hello {{name}}</p>", new Dictionary<string, string?> { ["name"] = "<Amy>" });
        Assert.Equal("<p>Hello &lt;Amy&gt;</p>", html);
    }

    [Fact]
    public void MissingPlaceholderValueIsRejected() =>
        Assert.Throws<InvalidOperationException>(() => NotificationTemplateRenderer.Render("{{orderNumber}}", new Dictionary<string, string?>()));

    [Fact]
    public void MalformedPlaceholderIsRejected() =>
        Assert.Throws<InvalidOperationException>(() => NotificationTemplateRenderer.Render("{{bad-name}}", new Dictionary<string, string?>()));
}
