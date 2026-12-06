using Microsoft.Extensions.Hosting;

namespace CakeShop.Infrastructure.Seeding;

public static class DemoSeedGuard
{
    public static void RequireDevelopment(IHostEnvironment environment)
    {
        if (!environment.IsDevelopment())
            throw new InvalidOperationException("Demo data seeding is permitted only in the Development environment.");
    }
}
