"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import type { ReactNode } from "react";
import { usePlatformPermissions } from "@/lib/platform/use-platform-permissions";
import { ImpersonationBanner } from "@/components/platform/impersonation-banner";

const actualNavigation = [
  { href: "/platform", label: "Dashboard", permission: "platform.dashboard.view" },
  { href: "/platform/tenants", label: "Tenants", permission: "platform.tenants.view" },
  { href: "/platform/domains", label: "Domains", permission: "platform.domains.view" },
  { href: "/platform/users", label: "Platform users", permission: "platform.users.view" },
  { href: "/platform/impersonation", label: "Impersonation", permission: "platform.impersonation.start" },
  { href: "/platform/audit-logs", label: "Audit logs", permission: "platform.audit.view" },
  { href: "/platform/plans", label: "Plans", permission: "platform.plans.view" },
  { href: "/platform/feature-flags", label: "Feature flags", permission: "platform.flags.view" },
];
const futureNavigation = ["System health", "Settings"];

export function PlatformShell({ children, isLogin }: { children: ReactNode; isLogin: boolean }) {
  const pathname = usePathname();
  const router = useRouter();
  const { permissions } = usePlatformPermissions();

  async function signOut() {
    await fetch("/api/auth/staff/logout", { method: "POST" });
    router.replace("/");
  }

  return <div className="min-h-screen bg-background">
    <header className="flex min-h-[4.5rem] items-center justify-between border-b border-border bg-card px-4 sm:px-7">
      <Link href="/platform" className="flex items-center gap-3 font-semibold tracking-tight"><span className="grid h-10 w-10 place-items-center rounded-xl bg-secondary font-serif text-lg text-primary">C</span><span className="font-serif text-lg">CakeShop <span className="font-sans text-xs font-medium text-muted-foreground">Platform</span></span></Link>
      {!isLogin && <button onClick={signOut} className="min-h-11 rounded-xl border border-border px-4 text-sm font-medium hover:bg-secondary">Sign out</button>}
    </header>
    {isLogin ? <main className="mx-auto flex min-h-[calc(100vh-4.5rem)] w-full max-w-7xl items-center justify-center px-4 py-10">{children}</main> : <><ImpersonationBanner /><div className="mx-auto grid max-w-[1500px] gap-6 px-4 py-6 sm:px-6 lg:grid-cols-[250px_minmax(0,1fr)] lg:px-8 lg:py-8">
      <aside className="h-fit rounded-2xl border border-border bg-card p-3 shadow-[var(--shadow-soft)] lg:sticky lg:top-6">
        <nav aria-label="Platform navigation" className="flex gap-2 overflow-x-auto lg:flex-col">
          {actualNavigation.filter(item => permissions.includes(item.permission)).map(item => <Link key={item.href} href={item.href} aria-current={pathname === item.href ? "page" : undefined} className="min-h-11 whitespace-nowrap rounded-xl px-3 py-2 text-sm font-medium text-muted-foreground hover:bg-secondary hover:text-primary aria-[current=page]:bg-secondary aria-[current=page]:font-semibold aria-[current=page]:text-primary">{item.label}</Link>)}
          <div className="hidden border-t pt-2 lg:block">
            <p className="px-3 py-2 text-xs font-semibold uppercase tracking-wider text-muted-foreground">Later</p>
            {futureNavigation.map(item => <span key={item} className="flex items-center justify-between gap-2 px-3 py-2 text-sm text-muted-foreground"><span>{item}</span><span className="shrink-0 text-[10px]">Coming in Phase 6</span></span>)}
          </div>
        </nav>
      </aside>
      <main className="min-w-0">{children}</main>
    </div></>}
  </div>;
}
