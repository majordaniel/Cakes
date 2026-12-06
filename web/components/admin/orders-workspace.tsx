"use client";

import Link from "next/link";
import { useCallback, useEffect, useState } from "react";
import { adminApi, ApiError } from "@/lib/api/admin";
import type { AdminOrderListItem, AdminOrderQuery, Branch } from "@/lib/api/admin-types";
import { DataState, inputClass, secondaryButtonClass } from "@/components/admin/data-state";

const lanes = ["PendingPayment", "PaymentReview", "Confirmed", "InProduction", "QualityCheck", "ReadyForCollection", "OutForDelivery", "Delivered", "Collected", "Completed", "Cancelled"];
const humanize = (value: string) => value.replace(/([a-z])([A-Z])/g, "$1 $2");
const money = (value: number) => new Intl.NumberFormat("en-NG", { style: "currency", currency: "NGN", maximumFractionDigits: 0 }).format(value);

export function OrdersWorkspace({ canCreate }: { canCreate: boolean }) {
  const [rows, setRows] = useState<AdminOrderListItem[]>([]);
  const [branches, setBranches] = useState<Branch[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [view, setView] = useState<"board" | "table">("board");
  const [filters, setFilters] = useState<AdminOrderQuery>({ page: 1, pageSize: 100 });

  const load = useCallback(async () => {
    setLoading(true); setError(null);
    try {
      const [page, branchPage] = await Promise.all([adminApi.orders(filters), branches.length ? Promise.resolve(null) : adminApi.branches()]);
      setRows(page.items ?? []);
      if (branchPage) setBranches(branchPage.items ?? []);
    } catch (cause) { setError(cause instanceof ApiError ? cause.message : "Please check your connection and try again."); }
    finally { setLoading(false); }
  }, [filters, branches.length]);

  useEffect(() => { const timer = setTimeout(() => void load(), 0); return () => clearTimeout(timer); }, [load]);
  const update = (key: keyof AdminOrderQuery, value: string) => setFilters(current => ({ ...current, [key]: value || undefined, page: 1 }));

  return <section className="grid gap-5">
    <header className="flex flex-wrap items-start justify-between gap-3">
      <div><p className="text-sm text-muted-foreground">Daily operations</p><h1 className="text-2xl font-semibold">Orders</h1></div>
      <div className="flex gap-2">{canCreate && <Link className={secondaryButtonClass} href="/admin/orders/new">Assisted order</Link>}
        <button className={secondaryButtonClass} type="button" onClick={() => void load()}>Refresh</button>
        <button className={secondaryButtonClass} type="button" onClick={() => setView(view === "board" ? "table" : "board")}>View: {view === "board" ? "Kanban" : "Table"}</button>
      </div>
    </header>

    <div className="grid gap-3 rounded-xl border bg-card p-4 sm:grid-cols-2 lg:grid-cols-6">
      <label className="grid gap-1 text-xs font-medium">Search<input aria-label="Search orders" className={inputClass} placeholder="Order, customer, phone" value={filters.search ?? ""} onChange={event => update("search", event.target.value)} /></label>
      <label className="grid gap-1 text-xs font-medium">Branch<select aria-label="Branch filter" className={inputClass} value={filters.branchId ?? ""} onChange={event => update("branchId", event.target.value)}><option value="">All available branches</option>{branches.map(branch => <option key={branch.id} value={branch.id}>{branch.name}</option>)}</select></label>
      <label className="grid gap-1 text-xs font-medium">Status<select aria-label="Status filter" className={inputClass} value={filters.status ?? ""} onChange={event => update("status", event.target.value)}><option value="">All statuses</option>{lanes.map(status => <option key={status} value={status}>{humanize(status)}</option>)}</select></label>
      <label className="grid gap-1 text-xs font-medium">From<input aria-label="From date" type="date" className={inputClass} value={filters.from ?? ""} onChange={event => update("from", event.target.value)} /></label>
      <label className="grid gap-1 text-xs font-medium">To<input aria-label="To date" type="date" className={inputClass} value={filters.to ?? ""} onChange={event => update("to", event.target.value)} /></label>
      <label className="grid gap-1 text-xs font-medium">Channel<select aria-label="Channel filter" className={inputClass} value={filters.channel ?? ""} onChange={event => update("channel", event.target.value)}><option value="">All channels</option>{["Web", "Phone", "WhatsApp", "Instagram", "WalkIn"].map(value => <option key={value} value={value}>{humanize(value)}</option>)}</select></label>
    </div>

    <DataState loading={loading} error={error} empty={!loading && !error && rows.length === 0} emptyTitle="No orders match these filters">
      {view === "board" ? <div className="flex gap-3 overflow-x-auto pb-3" aria-label="Orders kanban board">
        {lanes.filter(lane => !filters.status || filters.status === lane).map(lane => <section key={lane} className="min-w-64 flex-1 rounded-xl border bg-muted/30 p-3" aria-label={`${humanize(lane)} orders`}>
          <header className="mb-3 flex justify-between"><h2 className="text-sm font-semibold">{humanize(lane)}</h2><span className="text-xs text-muted-foreground">{rows.filter(row => row.status === lane).length}</span></header>
          <div className="grid gap-2">{rows.filter(row => row.status === lane).map(order => <OrderCard key={order.id} order={order} />)}</div>
        </section>)}
      </div> : <div className="overflow-x-auto rounded-xl border bg-card"><table className="w-full min-w-[850px] text-left text-sm"><thead className="bg-muted/50 text-xs uppercase text-muted-foreground"><tr>{["Order", "Customer", "Branch", "Channel", "Fulfilment", "Requested", "Status", "Payment", "Total"].map(title => <th key={title} className="px-3 py-3">{title}</th>)}</tr></thead><tbody>
        {rows.map(order => <tr key={order.id} className="border-t"><td className="px-3 py-3"><Link className="font-medium text-primary underline-offset-4 hover:underline" href={`/admin/orders/${order.id}`}>{order.orderNumber}</Link></td><td className="px-3 py-3">{order.customerName ?? "Customer"}<span className="block text-xs text-muted-foreground">{order.customerPhone}</span></td><td className="px-3 py-3">{branches.find(branch => branch.id === order.branchId)?.name ?? "Branch"}</td><td className="px-3 py-3">{humanize(order.channel)}</td><td className="px-3 py-3">{humanize(order.fulfilmentType)}</td><td className="px-3 py-3">{order.requestedDate}</td><td className="px-3 py-3">{humanize(order.status)}</td><td className="px-3 py-3">{humanize(order.paymentStatus)}</td><td className="px-3 py-3">{money(order.grandTotal)}</td></tr>)}
      </tbody></table></div>}
    </DataState>
  </section>;
}

function OrderCard({ order }: { order: AdminOrderListItem }) {
  return <Link href={`/admin/orders/${order.id}`} className="grid gap-2 rounded-lg border bg-card p-3 shadow-sm transition hover:border-primary/40">
    <span className="flex items-start justify-between gap-2"><strong className="text-sm">{order.orderNumber}</strong><span className="text-xs text-muted-foreground">{order.requestedDate}</span></span>
    <span className="text-sm">{order.customerName ?? "Customer"}</span><span className="text-xs text-muted-foreground">{order.customerPhone ?? ""} · {humanize(order.fulfilmentType)}</span>
    <span className="flex justify-between text-xs"><span>{humanize(order.paymentStatus)} · balance {money(order.balanceDue)}</span><strong>{money(order.grandTotal)}</strong></span>
  </Link>;
}
