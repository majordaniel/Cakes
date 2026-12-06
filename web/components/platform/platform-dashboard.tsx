"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { platformApi, type PlatformDashboard as DashboardData } from "@/lib/api/platform";

export function PlatformDashboard() {
  const [data, setData] = useState<DashboardData | null>(null);
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(true);
  useEffect(() => {
    platformApi.dashboard().then(setData).catch(reason => setError(reason instanceof Error ? reason.message : "Could not load platform status."))
      .finally(() => setLoading(false));
  }, []);

  return <section className="space-y-6">
    <div><p className="text-sm font-medium text-primary">Master tenant</p><h1 className="mt-1 text-3xl font-semibold tracking-tight">Platform dashboard</h1><p className="mt-2 text-sm text-muted-foreground">A quick view of your CakeShop tenants and local API health.</p></div>
    {loading && <p role="status" className="rounded-xl border bg-card p-5 text-sm text-muted-foreground">Loading platform status…</p>}
    {error && <div role="alert" className="rounded-xl border border-destructive/40 bg-card p-5 text-sm text-destructive">{error}<button onClick={() => window.location.reload()} className="ml-3 underline">Try again</button></div>}
    {data && <>
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
        <article className="rounded-xl border bg-card p-5"><p className="text-sm text-muted-foreground">Active tenants</p><p className="mt-2 text-3xl font-semibold">{data.activeTenants}</p></article>
        <article className="rounded-xl border bg-card p-5"><p className="text-sm text-muted-foreground">Suspended tenants</p><p className="mt-2 text-3xl font-semibold">{data.suspendedTenants}</p></article>
        <article className="rounded-xl border bg-card p-5"><p className="text-sm text-muted-foreground">Database</p><p className={`mt-2 text-lg font-semibold ${data.databaseReachable ? "text-emerald-700" : "text-destructive"}`}>{data.databaseReachable ? "Connected" : "Unreachable"}</p><p className="mt-1 text-xs text-muted-foreground">API version {data.apiVersion}</p></article>
      </div>
      <div className="flex flex-wrap gap-3"><Link className="rounded-md bg-primary px-4 py-2.5 text-sm font-semibold text-primary-foreground" href="/platform/tenants">Manage tenants</Link><Link className="rounded-md border bg-card px-4 py-2.5 text-sm font-semibold" href="/platform/domains">Manage domains</Link></div>
    </>}
  </section>;
}
