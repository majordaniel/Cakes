"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { adminApi } from "@/lib/api/admin";
import type { AdminOrderListItem, CollectionQueueItem, LogisticsOrder, ProductionTicket, RiderDelivery } from "@/lib/api/admin-types";
import { DataState } from "@/components/admin/data-state";

const today = () => new Date().toISOString().slice(0, 10);
const label = (value: string) => value.replace(/([a-z])([A-Z])/g, "$1 $2");
type DashboardData = { orders: AdminOrderListItem[]; tickets: ProductionTicket[]; collection: CollectionQueueItem[]; logistics: LogisticsOrder[]; rider: RiderDelivery[]; payments: number };

export function OperationsDashboard({ permissions }: { permissions: string[] }) {
  const [data, setData] = useState<DashboardData | null>(null); const [error, setError] = useState<string | null>(null); const [loading, setLoading] = useState(true);
  useEffect(() => { let alive = true; const get = async () => {
    const requests: Promise<Partial<DashboardData>>[] = [];
    if (permissions.includes("orders.view")) requests.push(adminApi.orders({ page: 1, pageSize: 100 }).then(value => ({ orders: value.items ?? [] })));
    if (["production.view", "production.manage", "production.update-own"].some(permission => permissions.includes(permission))) requests.push(adminApi.productionTickets({ dueDate: today(), pageSize: 100 }).then(value => ({ tickets: value.items ?? [] })));
    if (["collection.view", "collection.manage"].some(permission => permissions.includes(permission))) requests.push(adminApi.collectionQueue(undefined, today()).then(value => ({ collection: value.items ?? [] })));
    if (["delivery.view", "delivery.manage"].some(permission => permissions.includes(permission))) requests.push(adminApi.logisticsOrders(undefined, today()).then(value => ({ logistics: value.items ?? [] })));
    if (permissions.includes("delivery.update-own")) requests.push(adminApi.riderDeliveries(today()).then(value => ({ rider: value.items ?? [] })));
    if (permissions.includes("payments.view")) requests.push(adminApi.pendingBankTransfers(1, 100).then(value => ({ payments: value.items?.length ?? 0 })));
    try { const result = await Promise.all(requests); if (alive) setData(Object.assign({ orders: [], tickets: [], collection: [], logistics: [], rider: [], payments: 0 }, ...result)); }
    catch (cause) { if (alive) setError(cause instanceof Error ? cause.message : "Some dashboard information could not be loaded."); }
    finally { if (alive) setLoading(false); }
  }; const timer = setTimeout(() => void get(), 0); return () => { alive = false; clearTimeout(timer); }; }, [permissions]);
  const sections = [
    permissions.includes("orders.view") && { title: "Customer Service", count: data?.orders.filter(order => !["Completed", "Cancelled", "Refunded"].includes(order.status)).length ?? 0, caption: "Open orders across your branches", href: "/admin/orders", action: "View orders" },
    ["production.view", "production.manage", "production.update-own"].some(permission => permissions.includes(permission)) && { title: "Production", count: data?.tickets.length ?? 0, caption: "Tickets due today", href: "/admin/production", action: "Open production board" },
    ["collection.view", "collection.manage"].some(permission => permissions.includes(permission)) && { title: "Collection", count: data?.collection.length ?? 0, caption: "Orders waiting for quality check", href: "/admin/collection", action: "Open collection queue" },
    ["delivery.view", "delivery.manage"].some(permission => permissions.includes(permission)) && { title: "Logistics", count: data?.logistics.filter(order => order.fulfilmentType === "delivery").length ?? 0, caption: "Signed-out delivery orders today", href: "/admin/logistics", action: "Open dispatch board" },
    permissions.includes("delivery.update-own") && { title: "Rider", count: data?.rider.length ?? 0, caption: "Your assigned deliveries", href: "/admin/rider", action: "Open my route" },
  ].filter((item): item is NonNullable<typeof item> => Boolean(item));
  const canCreate = permissions.includes("orders.create");
  const businessDate = new Intl.DateTimeFormat("en-NG", { timeZone: "Africa/Lagos" }).format(new Date());
  return <section className="grid gap-5"><header className="flex flex-wrap items-end justify-between gap-3"><div><p className="text-sm text-muted-foreground">Daily operations · {businessDate}</p><h1 className="text-3xl font-semibold">Your workspace</h1></div>{canCreate && <Link href="/admin/orders/new" className="inline-flex rounded-md bg-primary px-4 py-2 text-sm font-medium text-primary-foreground">Create assisted order</Link>}</header>
    {error && <p role="alert" className="rounded-lg border border-destructive/30 bg-destructive/5 p-3 text-sm text-destructive">{error}</p>}
    <DataState loading={loading} error={null} empty={!loading && sections.length === 0} emptyTitle="No workspaces are enabled for your role"><div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">{sections.map(section => <article key={section.title} className="grid gap-3 rounded-xl border bg-card p-5"><div className="flex items-start justify-between"><h2 className="font-semibold">{section.title}</h2><span className="text-2xl font-bold">{section.count}</span></div><p className="text-sm text-muted-foreground">{section.caption}</p><Link className="w-fit text-sm font-medium text-primary underline" href={section.href}>{section.action}</Link></article>)}</div></DataState>
    {permissions.includes("payments.view") && data && <Link href="/admin/payments" className="rounded-xl border bg-card p-4 text-sm hover:bg-accent"><strong>Payments inbox:</strong> {data.payments} bank transfer(s) awaiting review</Link>}
    {permissions.includes("orders.view") && data && <section className="grid gap-3"><h2 className="font-semibold">Recent orders</h2><div className="grid gap-2 md:grid-cols-2">{data.orders.slice(0, 6).map(order => <Link key={order.id} href={`/admin/orders/${order.id}`} className="flex items-center justify-between gap-3 rounded-lg border bg-card p-3"><span><strong>{order.orderNumber}</strong><span className="ml-2 text-sm text-muted-foreground">{order.customerName ?? "Customer"}</span></span><span className="text-xs">{label(order.status)}</span></Link>)}</div></section>}
  </section>;
}
