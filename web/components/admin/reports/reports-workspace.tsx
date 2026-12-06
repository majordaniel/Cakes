"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import { adminApi } from "@/lib/api/admin";
import type { Branch } from "@/lib/api/admin-types";
import { REPORT_METRICS, reportsApi, type ReportResult, type ReportType, type SavedReport } from "@/lib/api/reports";
import { ReportChart, ReportTable } from "@/components/admin/reports/report-charts";

type Choice = { label: string; value: ReportType };
const types: Choice[] = [{ label: "Sales", value: "sales" }, { label: "Orders", value: "orders" }, { label: "Production", value: "production" }, { label: "Collection & logistics", value: "collection-logistics" }, { label: "Finance", value: "finance" }, { label: "Customers", value: "customers" }, { label: "Inventory", value: "inventory" }];
const INVENTORY_METRICS = [{ label: "Stock valuation", value: "valuation" }, { label: "Production usage", value: "usage" }, { label: "Wastage", value: "wastage" }, { label: "Reorder list", value: "reorder-list" }];
const today = () => new Date().toISOString().slice(0, 10);
const monthAgo = () => { const date = new Date(); date.setDate(date.getDate() - 29); return date.toISOString().slice(0, 10); };
const scheduledAt = () => { const date = new Date(Date.now() + 24 * 60 * 60 * 1000); date.setMinutes(date.getMinutes() - date.getTimezoneOffset()); return date.toISOString().slice(0, 16); };
const formatMoney = (value: number) => new Intl.NumberFormat("en-NG", { style: "currency", currency: "NGN", maximumFractionDigits: 0 }).format(value);

function allowed(type: ReportType, permissions: string[]) {
  if (permissions.includes("reports.view") || permissions.includes("finance.reports")) return true;
  if (permissions.includes("reports.view-branch")) return type !== "inventory";
  if (permissions.includes("reports.view-limited")) return ["sales", "orders", "customers"].includes(type);
  if (permissions.includes("reports.view-production")) return type === "production";
  if (permissions.includes("reports.view-delivery")) return type === "collection-logistics";
  if (permissions.includes("reports.view-stock")) return type === "inventory";
  if (permissions.includes("reports.view-marketing")) return type === "customers";
  return false;
}

export function ReportsWorkspace({ permissions }: { permissions: string[] }) {
  const visibleTypes = useMemo(() => types.filter(item => allowed(item.value, permissions)), [permissions]);
  const [type, setType] = useState<ReportType>(visibleTypes[0]?.value ?? "sales");
  const [metric, setMetric] = useState("day");
  const [from, setFrom] = useState(monthAgo);
  const [to, setTo] = useState(today);
  const [branchId, setBranchId] = useState("");
  const [branches, setBranches] = useState<Branch[]>([]);
  const [report, setReport] = useState<ReportResult | null>(null);
  const [saved, setSaved] = useState<SavedReport[]>([]);
  const [page, setPage] = useState(1);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [exporting, setExporting] = useState("");
  const [scheduleEmail, setScheduleEmail] = useState("");
  const [deliverAt, setDeliverAt] = useState("");
  const [minimumDeliverAt, setMinimumDeliverAt] = useState("");
  const [scheduleFormat, setScheduleFormat] = useState<"csv" | "xlsx" | "pdf">("xlsx");
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    const timer = window.setTimeout(() => {
      const minimum = scheduledAt();
      setMinimumDeliverAt(minimum);
      setDeliverAt(minimum);
    }, 0);
    return () => window.clearTimeout(timer);
  }, []);
  const availableMetrics = type === "inventory" ? INVENTORY_METRICS : REPORT_METRICS[type];
  const effectiveMetric = availableMetrics.some(item => item.value === metric) ? metric : availableMetrics[0]?.value ?? "";

  useEffect(() => { let live = true; adminApi.branches(1).then(result => { if (live) setBranches(result.items ?? []); }).catch(() => { if (live) setBranches([]); });
    reportsApi.saved().then(result => { if (live) setSaved(result); }).catch(() => { if (live) setSaved([]); });
    return () => { live = false; }; }, []);

  const load = useCallback(async (targetPage = 1) => {
    setLoading(true); setError("");
    try { const result = await reportsApi.report(type, { from, to, branchId: branchId || undefined, metric: effectiveMetric, page: targetPage, pageSize: 50 }); setReport(result); setPage(targetPage); }
    catch (cause) { setReport(null); setError(cause instanceof Error ? cause.message : "The report could not be loaded."); }
    finally { setLoading(false); }
  }, [type, from, to, branchId, effectiveMetric]);

  useEffect(() => { void Promise.resolve().then(() => load(1)); }, [load]);

  async function download(format: "csv" | "xlsx" | "pdf") {
    setExporting(format); setError("");
    try { const blob = await reportsApi.export(type, { from, to, branchId: branchId || undefined, metric: effectiveMetric }, format);
      const url = URL.createObjectURL(blob); const anchor = document.createElement("a"); anchor.href = url; anchor.download = `${type}-${from}-${to}.${format}`; anchor.click(); URL.revokeObjectURL(url);
    } catch (cause) { setError(cause instanceof Error ? cause.message : "The export could not be downloaded."); }
    finally { setExporting(""); }
  }

  async function schedule(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault(); setSaving(true); setError(""); setNotice("");
    try { const newReport = await reportsApi.createSaved({ reportType: type, from, to, branchId: branchId || undefined, metric: effectiveMetric, format: scheduleFormat, email: scheduleEmail, deliverAtUtc: new Date(deliverAt).toISOString() });
      setSaved(current => [newReport, ...current]); setNotice("Report scheduled for email delivery.");
    } catch (cause) { setError(cause instanceof Error ? cause.message : "The report could not be scheduled."); }
    finally { setSaving(false); }
  }

  async function cancelScheduled(id: string) { try { await reportsApi.cancelSaved(id); setSaved(current => current.map(item => item.id === id ? { ...item, status: "Cancelled" } : item)); }
    catch (cause) { setError(cause instanceof Error ? cause.message : "Could not cancel the scheduled report."); } }

  const metrics = availableMetrics;
  const selectedMetric = metrics.find(item => item.value === effectiveMetric)?.label ?? "Report";
  return <section className="space-y-6">
    <header className="flex flex-wrap items-end justify-between gap-3"><div><p className="text-sm font-semibold uppercase tracking-wide text-primary">Insights</p><h1 className="mt-1 text-3xl font-semibold">Reports</h1><p className="mt-2 text-sm text-muted-foreground">Compare activity by period and branch. Your access scope is enforced by the server.</p></div></header>
    <div className="grid gap-4 rounded-2xl border bg-card p-4 md:grid-cols-2 xl:grid-cols-5">
      <label className="grid gap-1 text-sm">Report<select className="h-10 rounded-md border bg-background px-3" value={type} onChange={event => { const selected = event.target.value as ReportType; setType(selected); setMetric(selected === "inventory" ? INVENTORY_METRICS[0].value : REPORT_METRICS[selected]?.[0]?.value ?? ""); }}>{visibleTypes.map(item => <option key={item.value} value={item.value}>{item.label}</option>)}</select></label>
      <label className="grid gap-1 text-sm">Measure<select className="h-10 rounded-md border bg-background px-3" value={effectiveMetric} onChange={event => setMetric(event.target.value)}>{metrics.map(item => <option key={item.value} value={item.value}>{item.label}</option>)}</select></label>
      <label className="grid gap-1 text-sm">From<input className="h-10 rounded-md border bg-background px-3" type="date" value={from} onChange={event => setFrom(event.target.value)} /></label>
      <label className="grid gap-1 text-sm">To<input className="h-10 rounded-md border bg-background px-3" type="date" value={to} onChange={event => setTo(event.target.value)} /></label>
      <label className="grid gap-1 text-sm">Branch<select className="h-10 rounded-md border bg-background px-3" value={branchId} onChange={event => setBranchId(event.target.value)}><option value="">All permitted branches</option>{branches.map(branch => <option key={branch.id} value={branch.id}>{branch.name}</option>)}</select></label>
      <div className="flex flex-wrap items-end gap-2 md:col-span-2 xl:col-span-5"><button type="button" onClick={() => void load(1)} disabled={loading || from > to} className="min-h-10 rounded-md bg-primary px-4 text-sm font-medium text-primary-foreground disabled:opacity-50">{loading ? "Loading…" : "Apply filters"}</button>{(["csv", "xlsx", "pdf"] as const).map(format => <button key={format} type="button" onClick={() => void download(format)} disabled={loading || Boolean(exporting)} className="min-h-10 rounded-md border px-3 text-sm hover:bg-accent disabled:opacity-50">{exporting === format ? "Preparing…" : `Export ${format.toUpperCase()}`}</button>)}</div>
    </div>
    {error && <div role="alert" className="rounded-xl border border-destructive/40 bg-destructive/5 p-4 text-sm">{error}</div>}
    {notice && <div role="status" className="rounded-xl border border-primary/30 bg-primary/5 p-4 text-sm">{notice}</div>}
    {type === "inventory" && report?.message && <div className="rounded-xl border bg-card p-5 text-sm text-muted-foreground">{report.message}</div>}
    {loading ? <div aria-busy="true" className="grid gap-4"><div className="h-28 animate-pulse rounded-xl bg-muted"/><div className="h-72 animate-pulse rounded-xl bg-muted"/></div> : report && <>
      <section className="grid gap-3 sm:grid-cols-3" aria-label="Report summary">{Object.entries(report.summary).map(([key, value]) => <article key={key} className="rounded-xl border bg-card p-4"><p className="text-xs uppercase text-muted-foreground">{key.replace(/([A-Z])/g, " $1")}</p><p className="mt-2 text-xl font-semibold">{key.toLowerCase().includes("count") ? value.toLocaleString() : formatMoney(value)}</p></article>)}{!Object.keys(report.summary).length && <article className="rounded-xl border bg-card p-4 text-sm text-muted-foreground">No summary values for this report.</article>}</section>
      <section className="grid gap-4 xl:grid-cols-[minmax(0,1.15fr)_minmax(20rem,.85fr)]"><article className="rounded-2xl border bg-card p-5"><h2 className="mb-5 text-lg font-semibold">{type === "inventory" ? "Inventory" : selectedMetric}</h2><ReportChart rows={report.items} /></article><article className="rounded-2xl border bg-card p-5"><h2 className="mb-4 text-lg font-semibold">Report details</h2><p className="mb-4 text-sm text-muted-foreground">{report.totalCount.toLocaleString()} result(s), {report.from} to {report.to}</p><ReportTable rows={report.items} /></article></section>
      {report.totalCount > report.pageSize && <div className="flex justify-end gap-2"><button type="button" onClick={() => void load(Math.max(1, page - 1))} disabled={page <= 1 || loading} className="rounded-md border px-3 py-2 text-sm disabled:opacity-40">Previous</button><span className="self-center text-sm text-muted-foreground">Page {page}</span><button type="button" onClick={() => void load(page + 1)} disabled={loading || page * report.pageSize >= report.totalCount} className="rounded-md border px-3 py-2 text-sm disabled:opacity-40">Next</button></div>}
    </>}
    <section className="grid gap-5 rounded-2xl border bg-card p-5 lg:grid-cols-[minmax(0,1fr)_minmax(20rem,.8fr)]"><div><h2 className="text-xl font-semibold">Saved and scheduled reports</h2><p className="mt-1 text-sm text-muted-foreground">Email this report with the current date, branch and measure filters.</p>
      <form onSubmit={event => void schedule(event)} className="mt-4 grid gap-3 sm:grid-cols-2"><label className="grid gap-1 text-sm">Send to<input required type="email" value={scheduleEmail} onChange={event => setScheduleEmail(event.target.value)} className="h-10 rounded-md border bg-background px-3" placeholder="finance@example.com" /></label><label className="grid gap-1 text-sm">Deliver at<input required type="datetime-local" min={minimumDeliverAt || undefined} value={deliverAt} onChange={event => setDeliverAt(event.target.value)} className="h-10 rounded-md border bg-background px-3" /></label><label className="grid gap-1 text-sm">Attachment format<select value={scheduleFormat} onChange={event => setScheduleFormat(event.target.value as "csv" | "xlsx" | "pdf")} className="h-10 rounded-md border bg-background px-3"><option value="xlsx">Excel</option><option value="csv">CSV</option><option value="pdf">PDF</option></select></label><button type="submit" disabled={saving || !report || type === "inventory"} className="self-end rounded-md bg-primary px-4 py-2 text-sm font-medium text-primary-foreground disabled:opacity-50">{saving ? "Scheduling…" : "Schedule email"}</button></form>
    </div><div><h3 className="font-semibold">Scheduled delivery queue</h3>{saved.length ? <ul className="mt-3 divide-y">{saved.map(item => <li key={item.id} className="flex flex-wrap items-center justify-between gap-3 py-3 text-sm"><span><strong>{item.reportType}</strong><span className="block text-xs text-muted-foreground">{item.email} · {new Date(item.deliverAtUtc).toLocaleString()} · {item.status}</span>{item.lastError && <span className="block text-xs text-destructive">{item.lastError}</span>}</span>{!["Sent", "Cancelled"].includes(item.status) && <button type="button" onClick={() => void cancelScheduled(item.id)} className="rounded-md border px-3 py-1.5 text-xs hover:bg-accent">Cancel</button>}</li>)}</ul> : <p className="mt-3 text-sm text-muted-foreground">No scheduled reports yet.</p>}</div></section>
  </section>;
}
