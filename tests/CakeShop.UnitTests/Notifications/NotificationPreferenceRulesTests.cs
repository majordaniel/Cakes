using CakeShop.Application.Notifications;

namespace CakeShop.UnitTests.Notifications;

public sealed class NotificationPreferenceRulesTests
{
    [Fact]
    public void RequiredMessagesKeepAtLeastOneAvailableChannelEnabled()
    {
        var result = NotificationPreferenceRules.RequiredChannels(false, false, false, true, true);
        Assert.True(result.Email);
        Assert.False(result.Sms);
        Assert.False(result.WhatsApp);
    }

    [Fact]
    public void DisabledTenantChannelsCannotBeSelectedByUser()
    {
        var result = NotificationPreferenceRules.RequiredChannels(false, true, false, false, false);
        Assert.True(result.Email);
        Assert.False(result.Sms);
        Assert.False(result.WhatsApp);
    }

    [Fact]
    public void EnabledAlternativeChannelCanRemainTheOnlyRequiredChannel()
    {
        var result = NotificationPreferenceRules.RequiredChannels(false, true, false, true, false);
        Assert.False(result.Email);
        Assert.True(result.Sms);
        Assert.False(result.WhatsApp);
    }
}
