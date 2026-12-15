using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.Seeding;

public sealed class PlansAndFeatureFlagsSeeder(AppDbContext db, TenantContext tenantContext)
{
    private static readonly (string Code, string Name, bool DefaultValue)[] Flags =
    [
        ("store-credit", "Store credit", false),
        ("guest-checkout", "Guest checkout", true),
        ("reviews", "Customer reviews", false),
        ("promotions", "Promotions", false),
        ("sms", "SMS notifications", false),
        ("whatsapp", "WhatsApp notifications", false),
        ("inventory", "Inventory management", true),
        ("customer-portal", "Customer portal", true)
    ];

    public async Task SeedAsync(CancellationToken ct)
    {
        tenantContext.Set("localhost", null, isPlatformContext: true);
        var definitions = new List<FeatureFlagDefinition>();
        foreach (var item in Flags)
        {
            var definition = await db.FeatureFlagDefinitions.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Code == item.Code, ct);
            if (definition is null)
            {
                definition = new FeatureFlagDefinition { Code = item.Code, Name = item.Name, DefaultValue = item.DefaultValue, IsActive = true };
                db.FeatureFlagDefinitions.Add(definition);
            }
            definitions.Add(definition);
        }

        var basic = await EnsurePlanAsync("Basic", "For growing bakeries", 3, 10, 100, ct);
        var pro = await EnsurePlanAsync("Pro", "For multi-branch teams", 25, 100, 5000, ct);
        await SetPlanFlagsAsync(basic, definitions, code => code is "guest-checkout" or "store-credit" or "reviews" or "promotions" or "inventory" or "customer-portal", ct);
        await SetPlanFlagsAsync(pro, definitions, _ => true, ct);

        var tenantIds = await db.Tenants.AsNoTracking().Where(x => !x.IsMaster).Select(x => x.Id).ToListAsync(ct);
        foreach (var tenantId in tenantIds)
        {
            if (!await db.TenantPlans.IgnoreQueryFilters().AnyAsync(x => x.TenantId == tenantId && x.Status == "Active", ct))
                db.TenantPlans.Add(new TenantPlan { TenantId = tenantId, PlanId = basic.Id });
        }
        await db.SaveChangesAsync(ct);
    }

    private async Task<Plan> EnsurePlanAsync(string name, string description, int branches, int staff, int products, CancellationToken ct)
    {
        var plan = await db.Plans.SingleOrDefaultAsync(x => x.Name == name, ct);
        if (plan is null)
        {
            plan = new Plan { Name = name, Description = description, MaxBranches = branches, MaxStaffUsers = staff, MaxProducts = products, Status = "Active" };
            db.Plans.Add(plan);
        }
        else
        {
            plan.Description = description; plan.MaxBranches = branches; plan.MaxStaffUsers = staff; plan.MaxProducts = products; plan.Status = "Active";
        }
        await db.SaveChangesAsync(ct);
        return plan;
    }

    private async Task SetPlanFlagsAsync(Plan plan, IReadOnlyList<FeatureFlagDefinition> definitions, Func<string, bool> enabled, CancellationToken ct)
    {
        foreach (var definition in definitions)
        {
            var value = await db.PlanFeatureFlags.SingleOrDefaultAsync(x => x.PlanId == plan.Id && x.FeatureFlagDefinitionId == definition.Id, ct);
            if (value is null) db.PlanFeatureFlags.Add(new PlanFeatureFlag { PlanId = plan.Id, FeatureFlagDefinitionId = definition.Id, IsEnabled = enabled(definition.Code) });
            else value.IsEnabled = enabled(definition.Code);
        }
        await db.SaveChangesAsync(ct);
    }
}
