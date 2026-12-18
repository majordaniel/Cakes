import type { ReactNode } from "react";
import Link from "next/link";
import { Can, CanAny } from "@/components/admin/can";
import { SessionSignOutButton } from "@/components/auth/session-sign-out-button";

const links: ({ label: string; href: string; permission: string; permissions?: never } | { label: string; href: string; permission?: never; permissions: string[] })[] = [
  { label: "Overview", href: "/admin", permission: "orders.view" },
  { label: "Orders", href: "/admin/orders", permission: "orders.view" },
  { label: "Assisted Order Entry", href: "/admin/orders/new", permission: "orders.create" },
  { label: "Payments", href: "/admin/payments", permission: "payments.view" },
  { label: "Refunds", href: "/admin/refunds", permissions: ["refunds.request", "refunds.approve"] },
  { label: "Expenses", href: "/admin/expenses", permissions: ["expenses.view", "expenses.manage", "expenses.approve", "finance.view", "finance.view-branch"] },
  { label: "Cash-up", href: "/admin/cash-ups", permissions: ["cash-ups.view", "cash-ups.close", "cash-ups.approve", "finance.view", "finance.view-branch"] },
  { label: "Ledger", href: "/admin/ledger", permissions: ["ledger.view", "finance.view", "finance.view-branch"] },
  { label: "Reconciliation", href: "/admin/reconciliation", permissions: ["reconciliation.view", "reconciliation.manage", "finance.view"] },
  { label: "Tax summary", href: "/admin/tax", permissions: ["finance.reports", "finance.view", "finance.view-branch"] },
  { label: "Outstanding balances", href: "/admin/outstanding", permissions: ["finance.reports", "finance.view", "finance.view-branch"] },
  { label: "Period close", href: "/admin/periods", permissions: ["finance.period.close", "finance.period.reopen", "finance.view"] },
  { label: "Reports", href: "/admin/reports", permissions: ["reports.view", "reports.view-branch", "reports.view-limited", "reports.view-production", "reports.view-delivery", "reports.view-stock", "reports.view-marketing", "finance.reports"] },
  { label: "Customer requests", href: "/admin/order-requests", permission: "orders.manage" },
  { label: "Production", href: "/admin/production", permissions: ["production.view", "production.manage", "production.update-own"] },
  { label: "Collection", href: "/admin/collection", permissions: ["collection.view", "collection.manage", "collection.sign-out"] },
  { label: "Logistics", href: "/admin/logistics", permissions: ["delivery.view", "delivery.manage"] },
  { label: "My Rider Route", href: "/admin/rider", permission: "delivery.update-own" },
  { label: "Branches", href: "/admin/branches", permission: "branches.manage" },
  { label: "Categories", href: "/admin/categories", permission: "catalog.manage" },
  { label: "Products", href: "/admin/products", permission: "catalog.view" },
  { label: "Coupons", href: "/admin/coupons", permission: "promotions.manage" },
  { label: "Storefront content", href: "/admin/cms", permission: "cms.manage" },
  { label: "Inventory", href: "/admin/inventory", permissions: ["inventory.view", "inventory.manage"] },
  { label: "Customers", href: "/admin/customers", permission: "customers.view" },
  { label: "Customer care", href: "/admin/customer-care", permission: "customers.view" },
  { label: "Reviews", href: "/admin/reviews", permission: "reviews.view" },
  { label: "Notifications", href: "/admin/notifications", permissions: ["notifications.view", "notifications.manage", "notifications.preferences"] },
  { label: "Team & roles", href: "/admin/users", permission: "staff.manage" },
];

export async function AdminShell({ children }: { children: ReactNode }) {
  return <div className="min-h-screen bg-background md:grid md:grid-cols-[16rem_minmax(0,1fr)]">
    <aside className="admin-sidebar border-b border-border bg-card md:sticky md:top-0 md:h-screen md:overflow-y-auto md:border-b-0 md:border-r">
      <div className="flex items-center justify-between gap-3 px-4 py-4 md:block md:px-5 md:pb-5 md:pt-7">
        <Link href="/admin" className="flex items-center gap-3 text-lg font-semibold"><span className="grid h-10 w-10 place-items-center rounded-xl bg-secondary font-serif text-lg text-primary">C</span><span className="font-serif">CakeShop <span className="font-sans text-xs font-medium text-muted-foreground">Workspace</span></span></Link>
        <div className="flex items-center gap-2">
          <Link href="/" className="inline-flex min-h-10 items-center rounded-xl border border-border px-3 text-xs font-semibold text-muted-foreground hover:text-primary md:hidden">View shop</Link>
          <SessionSignOutButton sessionPath="/api/auth/admin/session" logoutPath="/api/auth/staff/logout" redirectPath="/admin/login" className="inline-flex min-h-10 items-center rounded-xl border border-border px-3 text-xs font-semibold text-muted-foreground hover:text-primary md:hidden" />
        </div>
      </div>
      <nav className="flex gap-1 overflow-x-auto px-3 pb-3 md:mt-3 md:grid md:overflow-visible md:px-3 md:pb-0" aria-label="Admin navigation">
        {links.map(link => link.permission ? <Can key={link.href} permission={link.permission}><Link href={link.href} className="min-h-10 shrink-0 rounded-xl px-3 py-2 text-sm font-medium text-muted-foreground hover:bg-secondary hover:text-primary md:w-full">{link.label}</Link></Can> : <CanAny key={link.href} permissions={link.permissions!}><Link href={link.href} className="min-h-10 shrink-0 rounded-xl px-3 py-2 text-sm font-medium text-muted-foreground hover:bg-secondary hover:text-primary md:w-full">{link.label}</Link></CanAny>)}
        <Can permission="tenant.settings.view"><Link href="/admin/settings" className="min-h-10 shrink-0 rounded-xl px-3 py-2 text-sm font-medium text-muted-foreground hover:bg-secondary hover:text-primary md:w-full">Settings</Link></Can>
      </nav>
      <div className="hidden items-center justify-between gap-3 px-5 py-6 md:flex">
        <p className="text-xs leading-5 text-muted-foreground">Your workspace is tailored to your role and assigned permissions.</p>
        <SessionSignOutButton sessionPath="/api/auth/admin/session" logoutPath="/api/auth/staff/logout" redirectPath="/admin/login" className="shrink-0 rounded-lg border border-border px-3 py-2 text-xs font-semibold text-muted-foreground hover:text-primary" />
      </div>
    </aside>
    <div className="min-w-0"><header className="hidden h-[4.5rem] items-center justify-between border-b border-border bg-background/90 px-6 backdrop-blur md:flex lg:px-8"><span className="text-xs font-semibold uppercase tracking-[0.16em] text-muted-foreground">Business workspace</span><Link className="inline-flex min-h-10 items-center rounded-xl border border-border bg-card px-4 text-sm font-medium hover:border-primary hover:text-primary" href="/">View shop</Link></header><main className="mx-auto w-full max-w-[1600px] p-4 sm:p-6 lg:p-8">{children}</main></div>
  </div>;
}
