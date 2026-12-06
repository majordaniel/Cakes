"use client";

import { useEffect, useState, type FormEvent } from "react";
import { useRouter } from "next/navigation";
import Image from "next/image";
import { hubClient } from "@/lib/api/storefront-client";
import type { HubAccount, HubTenant } from "@/lib/api/customer-orders";

const inputClass = "h-11 w-full rounded-md border bg-background px-3 text-sm";
const primaryClass = "min-h-10 rounded-md bg-primary px-4 text-sm font-semibold text-primary-foreground";

export function HubHome() {
  const router = useRouter();
  const [tenants, setTenants] = useState<HubTenant[]>([]);
  const [account, setAccount] = useState<HubAccount | null>(null);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [busy, setBusy] = useState("");

  useEffect(() => {
    let current = true;
    Promise.all([hubClient.tenants(), hubClient.account()]).then(([memberships, globalAccount]) => {
      if (!current) return;
      setTenants(memberships);
      setAccount(globalAccount);
    }).catch(value => { if (current) setError(value instanceof Error ? value.message : "Could not load your Cake Shops."); });
    return () => { current = false; };
  }, []);

  async function enter(tenant: HubTenant) {
    setBusy(tenant.tenantId); setError("");
    try {
      const issued = await hubClient.issueSsoCode(tenant.tenantId);
      const target = new URL(issued.redirectUrl ?? `${window.location.protocol}//${tenant.host}/sso/exchange?code=${encodeURIComponent(issued.code)}`, window.location.origin);
      if (target.origin === window.location.origin) router.push(`${target.pathname}${target.search}`);
      else window.location.assign(target.toString());
    } catch (value) { setError(value instanceof Error ? value.message : "Could not open this cake shop."); }
    finally { setBusy(""); }
  }

  async function saveAccount(event: FormEvent<HTMLFormElement>) {
    event.preventDefault(); const form = new FormData(event.currentTarget);
    try {
      await hubClient.updateAccount({ fullName: String(form.get("name")), email: String(form.get("email")) || null, phone: String(form.get("phone")) || null });
      setNotice("Global account saved. Email and phone changes may need verification.");
    } catch (value) { setError(value instanceof Error ? value.message : "Could not save your account."); }
  }

  return <main className="mx-auto max-w-6xl space-y-8 px-4 py-10 sm:px-6">
    <header><p className="text-sm font-semibold uppercase tracking-wider text-primary">Cake Shops</p><h1 className="mt-2 text-3xl font-semibold">Your Cake Shops</h1><p className="mt-2 text-muted-foreground">Open a shop using your existing customer account.</p></header>
    {error && <p role="alert" className="rounded-lg border border-destructive/30 p-3 text-sm text-destructive">{error}</p>}
    {notice && <p role="status" className="rounded-lg border p-3 text-sm">{notice}</p>}
    <section className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">{tenants.map(tenant => <article key={tenant.tenantId} className="space-y-3 rounded-xl border bg-card p-4">
      {tenant.logoUrl ? <Image src={tenant.logoUrl} alt="" width={160} height={48} unoptimized className="h-12 max-w-40 object-contain"/> : <div className="grid h-12 w-12 place-items-center rounded-full bg-primary/10 font-bold">{tenant.tenantName.slice(0, 1)}</div>}
      <div><h2 className="text-lg font-semibold">{tenant.tenantName}</h2><p className="text-sm text-muted-foreground">{tenant.host}</p><p className="mt-1 text-xs text-muted-foreground">Joined {new Date(tenant.joinedAt).toLocaleDateString()} · {tenant.activeOrderCount} active orders</p></div>
      <button className={primaryClass} disabled={busy === tenant.tenantId} onClick={() => void enter(tenant)}>{busy === tenant.tenantId ? "Opening…" : "Open cake shop"}</button>
    </article>)}</section>
    {!tenants.length && <p className="rounded-xl border border-dashed p-5 text-sm text-muted-foreground">No cake shop memberships found.</p>}
    {account && <form onSubmit={saveAccount} className="grid gap-3 rounded-xl border bg-card p-4 sm:grid-cols-2">
      <div className="sm:col-span-2"><h2 className="text-xl font-semibold">Global account settings</h2><p className="text-sm text-muted-foreground">These identity details apply to every cake shop you use.</p></div>
      <label className="text-sm">Name<input className={inputClass} name="name" defaultValue={account.fullName} required/></label>
      <label className="text-sm">Email<input className={inputClass} name="email" type="email" defaultValue={account.email ?? ""}/><small>{account.emailVerifiedAt ? "Verified" : "Email may need verification"}</small></label>
      <label className="text-sm">Phone<input className={inputClass} name="phone" defaultValue={account.phone ?? ""}/><small>{account.phoneVerifiedAt ? "Verified" : "Phone may need verification"}</small></label>
      <button className={primaryClass}>Save account</button>
    </form>}
  </main>;
}
