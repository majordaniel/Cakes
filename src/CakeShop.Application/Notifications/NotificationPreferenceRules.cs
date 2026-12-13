namespace CakeShop.Application.Notifications;

public static class NotificationPreferenceRules
{
    public static (bool Email, bool Sms, bool WhatsApp) RequiredChannels(bool email, bool sms, bool whatsApp,
        bool smsAvailable, bool whatsAppAvailable)
    {
        sms &= smsAvailable;
        whatsApp &= whatsAppAvailable;
        if (!email && !sms && !whatsApp) email = true;
        return (email, sms, whatsApp);
    }
}
