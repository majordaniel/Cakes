"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import Link from "next/link";
import { adminApi } from "@/lib/api/admin";
import { financeApi } from "@/lib/api/finance";
import type { Branch } from "@/lib/api/admin-types";
import { reportsApi, type ReportResult, type ReportRow } from "@/lib/api/reports";
import { ReportChart } from "@/components/admin/reports/report-charts";

type View = "owner" | "finance" | "branch";
type DashboardData = Record<string, ReportResult>;
const money = (value: number) => new Intl.NumberFormat("en-NG", { style: "currency", currency: "NGN", maximumFractionDigits: 0 }).format(value);

function MetricCard({ title, value, detail, href }: { title: string; value: string; detail?: string; href?: string }) {
  const content = <><p className="text-sm text-muted-foreground">{title}</p><p className="mt-2 text-2xl font-semibold tabular-nums">{value}</p>{detail && <p className="mt-1 text-xs text-muted-foreground">{detail}</p>}</>;
  return href ? <Link href={href} className="rounded-xl border bg-card p-4 hover:border-primary">{content}</Link> : <article className="rounded-xl border bg-card p-4">{content}</article>;
}

function Panel({ title, rows, error }: { title: string; rows?: ReportRow[]; error?: string }) {
  return <article className="space-y-4 rounded-2xl border bg-card p-5"><h2 className="text-lg font-semibold">{title}</h2>{error ? <p role="alert" className="text-sm text-destructive">{error}</p> : !rows ? <div className="h-32 animate-pulse rounded-lg bg-muted" aria-busy="true"/> : <ReportChart rows={rows}/>}</article>;
}

export function RoleDashboard({ permissions }: { permissions: string[] }) {
  const view: View = permissions.includes("reports.view") ? "owner" : permissions.includes("finance.reports") ? "finance" : "branch";
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const [branches, setBranches] = useState<Branch[]>([]);
  const [branchId, setBranchId] = useState("");
  const [data, setData] = useState<DashboardData>({});
  const [pending, setPending] = useState<{ refunds: number; expenses: number } | null>(null);
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    const timer = window.setTimeout(() => {
      const end = new Date();
      const start = new Date(end);
      start.setDate(start.getDate() - 29);
      setFrom(start.toISOString().slice(0, 10));
      setTo(end.toISOString().slice(0, 10));
    }, 0);
    return () => window.clearTimeout(timer);
  }, []);

  useEffect(() => { let live = true; adminApi.branches(1).then(result => { if (live) { const values = result.items ?? []; setBranches(values); if (view === "branch" && values[0]) setBranchId(values[0].id); } }).catch(() => { if (live) setBranches([]); }); return () => { live = false; }; }, [view]);

  const load = useCallback(async () => {
    if (!from || !to) { setLoading(false); return; }
    if (view === "branch" && !branchId && branches.length === 0) { setLoading(true); return; }
    setLoading(true); setError("");
    const branch = view === "branch" ? branchId || branches[0]?.id : undefined;
    try {
      const queries: [string, ReturnType<typeof reportsApi.report>][] = view === "owner" ? [
        ["sales", reportsApi.report("sales", { from, to, metric: "branch" })],
        ["orders", reportsApi.report("orders", { from, to, metric: "pipeline" })],
        ["late", reportsApi.report("orders", { from, to, metric: "late" })],
        ["products", reportsApi.report("sales", { from, to, metric: "top-products" })],
      ] : view === "finance" ? [
        ["pnl", reportsApi.report("finance", { from, to, metric: "pnl" })],
        ["outstanding", reportsApi.report("finance", { from, to, metric: "outstanding" })],
        ["refunds", reportsApi.report("finance", { from, to, metric: "refunds" })],
        ["variances", reportsApi.report("finance", { from, to, metric: "cash-up-variance" })],
      ] : [
        ["sales", reportsApi.report("sales", { from, to, branchId: branch, metric: "day" })],
        ["orders", reportsApi.report("orders", { from, to, branchId: branch, metric: "pipeline" })],
        ["production", reportsApi.report("production", { from, to, branchId: branch, metric: "throughput" })],
        ["delivery", reportsApi.report("collection-logistics", { from, to, branchId: branch, metric: "delivery-success" })],
      ];
      const values = await Promise.all(queries.map(async ([key, promise]) => [key, await promise] as const));
      setData(Object.fromEntries(values));
      if (view === "finance") {
        const [refundRows, expenseRows] = await Promise.all([financeApi.refunds("Requested"), financeApi.expenses({ status: "Pending" })]);
        setPending({ refunds: refundRows.items.length, expenses: expenseRows.items.length });
      }
    } catch (cause) { setError(cause instanceof Error ? cause.message : "Dashboard data could not be loaded."); }
    finally { setLoading(false); }
  }, [view, from, to, branchId, branches]);

  useEffect(() => { void Promise.resolve().then(() => load()); }, [load]);
  const branchNames = useMemo(() => new Map(branches.map(branch => [branch.id, branch.name])), [branches]);
  const labelRows = useCallback((key: string) => (data[key]?.items ?? []).map(row => ({ ...row, label: row.branchId ? branchNames.get(row.branchId) ?? row.label ?? row.key : row.label })), [branchNames, data]);
  const salesTotal = data.sales?.items.reduce((sum, row) => sum + row.value, 0) ?? 0;
  const orderTotal = data.orders?.items.reduce((sum, row) => sum + row.count, 0) ?? 0;
  const pnl = data.pnl?.items ?? [];
  const revenue = pnl.filter(row => /sales|revenue/i.test(row.key)).reduce((sum, row) => sum + row.value, 0);
  const expenseTotal = Math.abs(pnl.filter(row => /expense/i.test(row.key) || /expense/i.test(row.label ?? "")).reduce((sum, row) => sum + row.value, 0));
  const outstanding = data.outstanding?.items.reduce((sum, row) => sum + row.value, 0) ?? 0;

  const title = view === "owner" ? "Owner dashboard" : view === "finance" ? "Finance dashboard" : "Branch dashboard";
  return <section className="space-y-6">
    <header className="flex flex-wrap items-end justify-between gap-3"><div><p className="text-sm text-muted-foreground">Business performance</p><h1 className="mt-1 text-3xl font-semibold">{title}</h1><p className="mt-2 text-sm text-muted-foreground">{from} to {to}{view === "branch" && branchId ? ` · ${branchNames.get(branchId) ?? "Assigned branch"}` : ""}</p></div><Link href="/admin/reports" className="rounded-md border px-4 py-2 text-sm font-medium hover:bg-accent">Open reports</Link></header>
    <div className="grid gap-3 rounded-2xl border bg-card p-4 sm:grid-cols-2 lg:grid-cols-4"><label className="grid gap-1 text-sm">From<input className="h-10 rounded-md border bg-background px-3" type="date" value={from} onChange={event => setFrom(event.target.value)}/></label><label className="grid gap-1 text-sm">To<input className="h-10 rounded-md border bg-background px-3" type="date" value={to} onChange={event => setTo(event.target.value)}/></label>{view === "branch" && <label className="grid gap-1 text-sm">Assigned branch<select className="h-10 rounded-md border bg-background px-3" value={branchId} onChange={event => setBranchId(event.target.value)}>{branches.map(branch => <option key={branch.id} value={branch.id}>{branch.name}</option>)}</select></label>}<div className="flex items-end"><button type="button" onClick={() => void load()} disabled={loading || from > to} className="h-10 rounded-md bg-primary px-4 text-sm font-medium text-primary-foreground disabled:opacity-50">{loading ? "Updating…" : "Update dashboard"}</button></div></div>
    {error && <p role="alert" className="rounded-xl border border-destructive/30 bg-destructive/5 p-3 text-sm text-destructive">{error}</p>}
    {view === "owner" && <><div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4"><MetricCard title="Sales in period" value={money(salesTotal)} detail="Across permitted branches"/><MetricCard title="Orders in pipeline" value={orderTotal.toLocaleString()} detail="Orders created in period"/><MetricCard title="Late / at risk" value={String(data.late?.items.find(row => row.key === "late-open")?.count ?? 0)} href="/admin/reports"/><MetricCard title="Active branches" value={String(branches.length)} detail="Configured locations"/></div><div className="grid gap-4 xl:grid-cols-2"><Panel title="Sales by branch" rows={labelRows("sales")}/><Panel title="Orders by status" rows={labelRows("orders")}/><Panel title="Late order indicators" rows={labelRows("late")}/><Panel title="Top products" rows={labelRows("products")}/></div></>}
    {view === "finance" && <><div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4"><MetricCard title="Revenue" value={money(revenue)} detail="Ledger sales revenue"/><MetricCard title="Expenses" value={money(expenseTotal)} detail="Approved expenses posted to ledger"/><MetricCard title="Outstanding balances" value={money(outstanding)} href="/admin/outstanding"/><MetricCard title="Awaiting finance review" value={`${pending?.refunds ?? "—"} refunds · ${pending?.expenses ?? "—"} expenses`} href="/admin/refunds"/></div><div className="grid gap-4 xl:grid-cols-2"><Panel title="Revenue versus expenses" rows={pnl}/><Panel title="Outstanding balance ageing" rows={labelRows("outstanding")}/><Panel title="Pending and paid refunds" rows={labelRows("refunds")}/><Panel title="Cash-up variances" rows={labelRows("variances")}/></div><div className="flex flex-wrap gap-2"><Link className="rounded-md border px-3 py-2 text-sm" href="/admin/expenses">Review expenses</Link><Link className="rounded-md border px-3 py-2 text-sm" href="/admin/refunds">Review refunds</Link><Link className="rounded-md border px-3 py-2 text-sm" href="/admin/cash-ups">Cash-ups</Link></div></>}
    {view === "branch" && <><div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4"><MetricCard title="Sales in period" value={money(salesTotal)} detail="Assigned branch only"/><MetricCard title="Orders by status" value={orderTotal.toLocaleString()} detail="Assigned branch only"/><MetricCard title="Production tickets" value={String(data.production?.items.reduce((sum, row) => sum + row.count, 0) ?? 0)} href="/admin/production"/><MetricCard title="Delivery success" value={`${data.delivery?.items.find(row => row.key === "delivery-success-percent")?.value ?? 0}%`} href="/admin/logistics"/></div><div className="grid gap-4 xl:grid-cols-2"><Panel title="Sales trend" rows={labelRows("sales")}/><Panel title="Orders by status" rows={labelRows("orders")}/><Panel title="Production throughput" rows={labelRows("production")}/><Panel title="Delivery success" rows={labelRows("delivery")}/></div><p className="text-xs text-muted-foreground">The report API limits these results to your assigned branch permissions.</p></>}
    {loading && <div className="sr-only" role="status">Refreshing dashboard data</div>}
  </section>;
}
