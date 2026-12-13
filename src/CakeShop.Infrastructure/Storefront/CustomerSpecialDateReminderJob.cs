using CakeShop.Application.Abstractions;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CakeShop.Infrastructure.Storefront;

public sealed class CustomerSpecialDateReminderService(AppDbContext db, INotificationQueue notifications,
    CustomerPortalService portal)
{
    public async Task<int> SendCurrentTenantAsync(CancellationToken ct)
    {
        if (db.CurrentTenantId is not Guid tenantId) return 0;
        var tenant = await db.Tenants.AsNoTracking().SingleAsync(x => x.Id == tenantId, ct);
        var timezone = TimeZoneInfo.FindSystemTimeZoneById(tenant.TimeZone);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, timezone));
        var dates = await db.CustomerSpecialDates.Where(x => x.ReminderDaysBefore >= 0).ToListAsync(ct);
        var queued = 0;
        foreach (var special in dates)
        {
            var next = NextOccurrence(special, today);
            if (next is null || next.Value.DayNumber - today.DayNumber != special.ReminderDaysBefore ||
                special.LastReminderYear == next.Value.Year) continue;
            var customer = await db.Customers.SingleOrDefaultAsync(x => x.Id == special.CustomerId && x.Status == "Active", ct);
            if (customer is null) continue;
            var dedupe = $"special-date:{special.Id:N}:{next.Value.Year}";
            await portal.AddInAppAsync(customer.Id, "special-date-reminder", $"Upcoming {special.Label}",
                $"Your {special.Label} is coming up on {next.Value:MMMM d}.", null, dedupe, ct);
            var preference = await db.CustomerNotificationPreferences.AsNoTracking()
                .SingleOrDefaultAsync(x => x.CustomerId == customer.Id, ct);
            var account = customer.CustomerAccountId is Guid accountId
                ? await db.CustomerAccounts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == accountId, ct) : null;
            if (account?.Email is not null && account.EmailVerifiedAt is not null && preference?.EmailEnabled != false)
                await notifications.QueueAsync("special-date-reminder", account.Email, account.FullName,
                    new Dictionary<string, string?> { ["name"] = account.FullName, ["occasion"] = special.Label,
                        ["date"] = next.Value.ToString("MMMM d") }, ct, dedupe);
            special.LastReminderYear = next.Value.Year;
            await db.SaveChangesAsync(ct);
            queued++;
        }
        var birthdayDaysValue = await db.TenantSettings.Where(x => x.Key == "Notifications.BirthdayReminderDays")
            .Select(x => x.Value).FirstOrDefaultAsync(ct);
        var birthdayDays = int.TryParse(birthdayDaysValue, out var configuredDays) ? configuredDays : 7;
        if (birthdayDays is >= 0 and <= 90)
        {
            var birthdayCustomers = await db.Customers.Where(x => x.Status == "Active" && x.Birthday != null).ToListAsync(ct);
            foreach (var customer in birthdayCustomers)
            {
                var birthday = customer.Birthday!.Value;
                var next = new DateOnly(today.Year, birthday.Month, Math.Min(birthday.Day, DateTime.DaysInMonth(today.Year, birthday.Month)));
                if (next < today) next = new DateOnly(today.Year + 1, birthday.Month, Math.Min(birthday.Day, DateTime.DaysInMonth(today.Year + 1, birthday.Month)));
                if (next.DayNumber - today.DayNumber != birthdayDays) continue;
                var account = customer.CustomerAccountId is Guid accountId
                    ? await db.CustomerAccounts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == accountId, ct) : null;
                if (account is null) continue;
                var key = $"birthday:{customer.Id:N}:{next.Year}";
                await portal.AddInAppAsync(customer.Id, "birthday-reminder", "An upcoming birthday",
                    $"Your birthday is coming up on {next:MMMM d}.", null, key, ct);
                if (account.Email is not null && account.EmailVerifiedAt is not null)
                    await notifications.QueueAsync("birthday-reminder", account.Email, account.FullName,
                        new Dictionary<string, string?> { ["name"] = account.FullName, ["occasion"] = "birthday", ["date"] = next.ToString("MMMM d") }, ct, key);
                queued++;
            }
        }
        return queued;
    }

    private static DateOnly? NextOccurrence(Domain.Entities.CustomerSpecialDate special, DateOnly today)
    {
        if (!special.IsAnnual)
            return special.Date >= today ? special.Date : null;
        var year = today.Year;
        var candidate = SafeAnnualDate(year, special.Date.Month, special.Date.Day);
        if (candidate < today) candidate = SafeAnnualDate(year + 1, special.Date.Month, special.Date.Day);
        return candidate;
    }

    private static DateOnly SafeAnnualDate(int year, int month, int day) =>
        new(year, month, Math.Min(day, DateTime.DaysInMonth(year, month)));
}

public sealed class CustomerSpecialDateReminderJob(IServiceScopeFactory scopeFactory)
{
    public async Task<int> SendAllTenantsAsync(CancellationToken ct)
    {
        await using var firstScope = scopeFactory.CreateAsyncScope();
        var firstDb = firstScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var tenantIds = await firstDb.Tenants.AsNoTracking().Select(x => x.Id).ToListAsync(ct);
        var total = 0;
        foreach (var tenantId in tenantIds)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<TenantContext>().Set(null, tenantId);
            total += await scope.ServiceProvider.GetRequiredService<CustomerSpecialDateReminderService>().SendCurrentTenantAsync(ct);
        }
        return total;
    }
}
