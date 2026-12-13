using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Persistence;

namespace CakeShop.Infrastructure.Identity;

public sealed record PermissionDefinition(string Code, string Module, string Name);
public sealed record DefaultRoleDefinition(string Code, string Name, IReadOnlyCollection<string> Permissions);

public static class TenantPermissionCatalog
{
    private static readonly string[] TenantPermissionCodes =
    [
        "tenant.settings.view", "tenant.settings.manage",
        "notifications.view", "notifications.manage", "notifications.preferences",
        "branches.view", "branches.view-assigned", "branches.view-all", "branches.manage",
        "staff.view-assigned", "staff.manage",
        "catalog.view", "catalog.manage", "catalog.manage-branch",
        "orders.view", "orders.view-assigned", "orders.manage", "orders.create", "orders.review", "orders.reassign-branch", "orders.override-production-edit",
        "payments.view", "payments.manage", "payments.confirm",
        "refunds.request", "refunds.approve",
        "production.view", "production.manage", "production.update-own",
        "collection.view", "collection.manage", "collection.sign-out",
        "delivery.view", "delivery.manage", "delivery.update-own",
        "inventory.view", "inventory.manage",
        "finance.view", "finance.view-branch", "finance.manage", "ledger.view", "ledger.manage",
        "expenses.view", "expenses.manage", "expenses.approve", "cash-ups.view", "cash-ups.close", "cash-ups.approve",
        "reconciliation.view", "reconciliation.manage", "finance.reports", "finance.period.close", "finance.period.reopen",
        "reports.view", "reports.view-branch", "reports.view-limited", "reports.view-production",
        "reports.view-delivery", "reports.view-stock", "reports.view-marketing",
        "promotions.manage", "cms.manage", "reviews.view", "reviews.manage",
        "customers.view", "customers.manage", "customers.view-marketing",
        "audit-log.view"
    ];

    public static IReadOnlyList<PermissionDefinition> Permissions { get; } = TenantPermissionCodes
        .Select(code => new PermissionDefinition(code, code.Split('.')[0], MakeName(code)))
        .Append(new PermissionDefinition("platform.tenants.create", "platform", "Create tenants"))
        .ToArray();

    private static string[] P(params string[] permissions) => permissions;
    private static string[] Merge(params string[][] permissions) => permissions.SelectMany(x => x).Distinct(StringComparer.Ordinal).ToArray();

    public static IReadOnlyList<DefaultRoleDefinition> DefaultRoles { get; } =
    new DefaultRoleDefinition[]
    {
        new("business-owner", "Business Owner / Tenant Admin", TenantPermissionCodes),
        new("finance-manager", "Finance Manager / Accountant", P("branches.view", "branches.view-all", "catalog.view", "orders.view", "payments.view", "payments.manage", "payments.confirm", "refunds.approve", "inventory.view", "finance.view", "finance.manage", "expenses.view", "expenses.manage", "expenses.approve", "cash-ups.view", "cash-ups.close", "cash-ups.approve", "ledger.view", "ledger.manage", "reconciliation.view", "reconciliation.manage", "finance.reports", "finance.period.close", "customers.view", "notifications.view", "audit-log.view")),
        new("branch-manager", "Branch Manager", P("branches.view", "branches.view-assigned", "staff.view-assigned", "staff.manage", "catalog.view", "catalog.manage-branch", "orders.view", "orders.manage", "orders.create", "orders.reassign-branch", "orders.override-production-edit", "payments.view", "refunds.request", "production.view", "production.manage", "collection.view", "collection.manage", "delivery.view", "delivery.manage", "inventory.view", "inventory.manage", "finance.view-branch", "expenses.view", "cash-ups.view", "reports.view-branch", "customers.view", "customers.manage")),
        new("customer-service", "Customer Service Agent", P("branches.view", "catalog.view", "orders.view", "orders.manage", "orders.create", "orders.reassign-branch", "payments.view", "payments.manage", "payments.confirm", "refunds.request", "production.view", "collection.view", "delivery.view", "reviews.view", "customers.view", "customers.manage", "reports.view-limited")),
        new("production-manager", "Production Manager / Head Baker", P("branches.view", "catalog.view", "orders.view", "production.view", "production.manage", "collection.view", "inventory.view", "reports.view-production")),
        new("production-staff", "Production Staff (Baker / Decorator)", P("catalog.view", "orders.view-assigned", "production.update-own")),
        new("collection-officer", "Collection Officer", P("branches.view", "catalog.view", "orders.view", "orders.review", "collection.view", "collection.manage", "collection.sign-out", "production.view", "delivery.view")),
        new("logistics-officer", "Logistics Officer (Dispatcher)", P("branches.view", "catalog.view", "orders.view", "collection.view", "delivery.view", "delivery.manage", "customers.view", "reports.view-delivery")),
        new("dispatch-rider", "Dispatch Rider", P("orders.view-assigned", "delivery.update-own")),
        new("store-keeper", "Store Keeper (Inventory)", P("branches.view", "catalog.view", "production.view", "inventory.view", "inventory.manage", "reports.view-stock")),
        new("marketing-content-manager", "Marketing / Content Manager", P("tenant.settings.view", "catalog.view", "catalog.manage", "promotions.manage", "cms.manage", "reviews.view", "reviews.manage", "customers.view-marketing", "notifications.view", "notifications.manage", "reports.view-marketing"))
    }.Select(role => new DefaultRoleDefinition(role.Code, role.Name, role.Permissions.Append("notifications.preferences").Distinct(StringComparer.Ordinal).ToArray())).ToArray();

    public static void AddMissingPermissions(AppDbContext db)
    {
        var existing = db.Permissions.Select(permission => permission.Code).ToHashSet(StringComparer.Ordinal);
        foreach (var permission in Permissions.Where(permission => !existing.Contains(permission.Code)))
            db.Permissions.Add(new Permission { Code = permission.Code, Module = permission.Module, Name = permission.Name });
    }

    private static string MakeName(string code) => string.Join(' ', code.Split('.', '-').Select(word => char.ToUpperInvariant(word[0]) + word[1..]));
}
