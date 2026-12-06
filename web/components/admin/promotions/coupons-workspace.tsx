"use client";

import { useEffect, useState } from "react";
import { adminApi, type Coupon, type CouponRequest, type CouponScopeInput } from "@/lib/api/admin";
import { ClientCan } from "@/components/admin/client-can";

const money = (value: number) => new Intl.NumberFormat("en-NG", { style: "currency", currency: "NGN", maximumFractionDigits: 2 }).format(value);
const localDate = (offsetDays: number) => { const date = new Date(Date.now() + offsetDays * 86400000); date.setMinutes(date.getMinutes() - date.getTimezoneOffset()); return date.toISOString().slice(0, 16); };

export function CouponsWorkspace() {
  const [rows, setRows] = useState<Coupon[]>([]);
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [editingId, setEditingId] = useState<string | null>(null);
  const [error, setError] = useState("");
  const [scopes, setScopes] = useState<{ products: string; categories: string; branches: string }>({ products: "", categories: "", branches: "" });
  const [form, setForm] = useState({ code: "", name: "", type: "Percentage" as CouponRequest["type"], value: "10", maximumDiscount: "", minimumOrder: "0", startsAtUtc: localDate(0), endsAtUtc: localDate(30), globalUsageLimit: "", perCustomerUsageLimit: "1", isActive: true, isAutoApply: false, bannerText: "" });

  async function load() {
    setLoading(true); setError("");
    try { setRows((await adminApi.coupons()).items); }
    catch (reason) { setError(reason instanceof Error ? reason.message : "Coupons could not be loaded."); }
    finally { setLoading(false); }
  }
  useEffect(() => {
    let active = true;
    adminApi.coupons().then(result => { if (active) setRows(result.items); })
      .catch(reason => { if (active) setError(reason instanceof Error ? reason.message : "Coupons could not be loaded."); })
      .finally(() => { if (active) setLoading(false); });
    return () => { active = false; };
  }, []);

  function parseScopes(): CouponScopeInput[] {
    const result: CouponScopeInput[] = [];
    for (const [type, values] of [["Product", scopes.products], ["Category", scopes.categories], ["Branch", scopes.branches]] as const) {
      for (const raw of values.split(/[\s,;]+/).filter(Boolean)) result.push({ type, id: raw.trim() });
    }
    return result;
  }

  async function createCoupon(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault(); setSaving(true); setError("");
    try {
      const body: CouponRequest = { code: form.code.trim().toUpperCase(), name: form.name.trim(), type: form.type,
        value: form.type === "FreeDelivery" ? 0 : Number(form.value), maximumDiscount: form.maximumDiscount ? Number(form.maximumDiscount) : null,
        minimumOrder: Number(form.minimumOrder), startsAtUtc: new Date(form.startsAtUtc).toISOString(), endsAtUtc: new Date(form.endsAtUtc).toISOString(),
        globalUsageLimit: form.globalUsageLimit ? Number(form.globalUsageLimit) : null, perCustomerUsageLimit: form.perCustomerUsageLimit ? Number(form.perCustomerUsageLimit) : null,
        isActive: form.isActive, isAutoApply: form.isAutoApply, bannerText: form.isAutoApply ? form.bannerText.trim() || null : null, scopes: parseScopes() };
      if (editingId) await adminApi.updateCoupon(editingId, body); else await adminApi.createCoupon(body);
      setEditingId(null); setForm(current => ({ ...current, code: "", name: "", bannerText: "" })); setScopes({ products: "", categories: "", branches: "" }); await load();
    } catch (reason) { setError(reason instanceof Error ? reason.message : "Coupon could not be saved."); }
    finally { setSaving(false); }
  }

  async function toggle(coupon: Coupon) {
    setError("");
    try { await adminApi.setCouponActive(coupon.id, !coupon.isActive); await load(); }
    catch (reason) { setError(reason instanceof Error ? reason.message : "Coupon status could not be changed."); }
  }

  function edit(coupon: Coupon) {
    const toLocal = (value: string) => { const date = new Date(value); date.setMinutes(date.getMinutes() - date.getTimezoneOffset()); return date.toISOString().slice(0, 16); };
    setEditingId(coupon.id);
    setForm({ code: coupon.code, name: coupon.name, type: coupon.type, value: String(coupon.value), maximumDiscount: coupon.maximumDiscount === null ? "" : String(coupon.maximumDiscount),
      minimumOrder: String(coupon.minimumOrder), startsAtUtc: toLocal(coupon.startsAtUtc), endsAtUtc: toLocal(coupon.endsAtUtc),
      globalUsageLimit: coupon.globalUsageLimit === null ? "" : String(coupon.globalUsageLimit), perCustomerUsageLimit: coupon.perCustomerUsageLimit === null ? "" : String(coupon.perCustomerUsageLimit),
      isAutoApply: coupon.isAutoApply, bannerText: coupon.bannerText ?? "" });
    setForm(current => ({ ...current, isActive: coupon.isActive }));
    setScopes({ products: coupon.scopes.filter(x => x.type === "Product").map(x => x.id).join(", "), categories: coupon.scopes.filter(x => x.type === "Category").map(x => x.id).join(", "), branches: coupon.scopes.filter(x => x.type === "Branch").map(x => x.id).join(", ") });
    window.scrollTo({ top: 0, behavior: "smooth" });
  }

  return <div className="mx-auto max-w-7xl space-y-7 px-4 py-6 sm:px-6 lg:px-8">
    <header><p className="text-sm font-semibold uppercase tracking-wide text-primary">Marketing</p><h1 className="mt-1 text-3xl font-semibold">Coupons</h1><p className="mt-2 max-w-2xl text-sm text-muted-foreground">Create scoped offers, set usage limits, and compare coupon order value with non-coupon sales during the same campaign window.</p></header>
    {error && <p role="alert" className="rounded-lg border border-destructive/30 bg-destructive/5 p-3 text-sm text-destructive">{error}</p>}
    <ClientCan permission="promotions.manage">
      <form onSubmit={event => void createCoupon(event)} className="grid gap-4 rounded-2xl border bg-card p-5 md:grid-cols-2 xl:grid-cols-4">
        <div className="md:col-span-2 xl:col-span-4"><h2 className="text-xl font-semibold">{editingId ? "Edit coupon" : "Create a coupon"}</h2><p className="mt-1 text-sm text-muted-foreground">Scope fields accept comma-separated IDs. Leave them empty to apply to all eligible items or branches.</p></div>
        <label className="space-y-1 text-sm">Code<input required maxLength={64} value={form.code} onChange={e => setForm({ ...form, code: e.target.value })} className="h-11 w-full rounded-md border bg-background px-3 uppercase" /></label>
        <label className="space-y-1 text-sm">Campaign name<input required maxLength={160} value={form.name} onChange={e => setForm({ ...form, name: e.target.value })} className="h-11 w-full rounded-md border bg-background px-3" /></label>
        <label className="space-y-1 text-sm">Discount type<select value={form.type} onChange={e => setForm({ ...form, type: e.target.value as CouponRequest["type"] })} className="h-11 w-full rounded-md border bg-background px-3"><option value="Percentage">Percentage</option><option value="Fixed">Fixed amount</option><option value="FreeDelivery">Free delivery</option></select></label>
        {form.type !== "FreeDelivery" && <label className="space-y-1 text-sm">{form.type === "Percentage" ? "Percent" : "Amount (NGN)"}<input required type="number" min="0" max={form.type === "Percentage" ? 100 : undefined} step="0.01" value={form.value} onChange={e => setForm({ ...form, value: e.target.value })} className="h-11 w-full rounded-md border bg-background px-3" /></label>}
        <label className="space-y-1 text-sm">Maximum discount (optional)<input type="number" min="0" step="0.01" value={form.maximumDiscount} onChange={e => setForm({ ...form, maximumDiscount: e.target.value })} className="h-11 w-full rounded-md border bg-background px-3" /></label>
        <label className="space-y-1 text-sm">Minimum order (NGN)<input required type="number" min="0" step="0.01" value={form.minimumOrder} onChange={e => setForm({ ...form, minimumOrder: e.target.value })} className="h-11 w-full rounded-md border bg-background px-3" /></label>
        <label className="space-y-1 text-sm">Starts<input required type="datetime-local" value={form.startsAtUtc} onChange={e => setForm({ ...form, startsAtUtc: e.target.value })} className="h-11 w-full rounded-md border bg-background px-3" /></label>
        <label className="space-y-1 text-sm">Ends<input required type="datetime-local" value={form.endsAtUtc} onChange={e => setForm({ ...form, endsAtUtc: e.target.value })} className="h-11 w-full rounded-md border bg-background px-3" /></label>
        <label className="space-y-1 text-sm">Global use limit<input type="number" min="0" value={form.globalUsageLimit} onChange={e => setForm({ ...form, globalUsageLimit: e.target.value })} placeholder="Unlimited" className="h-11 w-full rounded-md border bg-background px-3" /></label>
        <label className="space-y-1 text-sm">Per-customer use limit<input type="number" min="0" value={form.perCustomerUsageLimit} onChange={e => setForm({ ...form, perCustomerUsageLimit: e.target.value })} placeholder="Unlimited" className="h-11 w-full rounded-md border bg-background px-3" /></label>
        <label className="space-y-1 text-sm">Product IDs<input value={scopes.products} onChange={e => setScopes({ ...scopes, products: e.target.value })} className="h-11 w-full rounded-md border bg-background px-3" /></label>
        <label className="space-y-1 text-sm">Category IDs<input value={scopes.categories} onChange={e => setScopes({ ...scopes, categories: e.target.value })} className="h-11 w-full rounded-md border bg-background px-3" /></label>
        <label className="space-y-1 text-sm">Branch IDs<input value={scopes.branches} onChange={e => setScopes({ ...scopes, branches: e.target.value })} className="h-11 w-full rounded-md border bg-background px-3" /></label>
        <div className="space-y-3 rounded-lg border p-3 text-sm md:col-span-2"><label className="flex min-h-11 items-center gap-3"><input type="checkbox" checked={form.isActive} onChange={e => setForm({ ...form, isActive: e.target.checked })} className="size-4 accent-primary" />Coupon is active</label><label className="flex min-h-11 items-center gap-3"><input type="checkbox" checked={form.isAutoApply} onChange={e => setForm({ ...form, isAutoApply: e.target.checked })} className="size-4 accent-primary" />Show this campaign as an automatic offer banner</label>{form.isAutoApply && <label className="block space-y-1">Banner text<input maxLength={300} value={form.bannerText} onChange={e => setForm({ ...form, bannerText: e.target.value })} className="h-11 w-full rounded-md border bg-background px-3" /></label>}</div>
        <div className="flex items-end gap-2 md:col-span-2"><button type="submit" disabled={saving} className="min-h-11 rounded-md bg-primary px-5 font-semibold text-primary-foreground disabled:opacity-50">{saving ? "Saving…" : editingId ? "Save changes" : "Create coupon"}</button>{editingId && <button type="button" onClick={() => setEditingId(null)} className="min-h-11 rounded-md border px-4 text-sm">Cancel edit</button>}</div>
      </form>
    </ClientCan>
    <section className="space-y-4"><div><h2 className="text-xl font-semibold">Campaign performance</h2><p className="mt-1 text-sm text-muted-foreground">Sales uplift is an estimate against average non-coupon order value in each coupon&apos;s validity window.</p></div>
      {loading ? <div className="h-32 animate-pulse rounded-xl bg-muted" aria-busy="true" /> : rows.length === 0 ? <p className="rounded-xl border p-8 text-center text-sm text-muted-foreground">No coupons yet. Create a campaign to start tracking usage.</p> : <div className="grid gap-4">{rows.map(coupon => <article key={coupon.id} className="rounded-2xl border bg-card p-5"><div className="flex flex-col justify-between gap-3 sm:flex-row sm:items-start"><div><div className="flex flex-wrap items-center gap-2"><h3 className="text-lg font-semibold">{coupon.name}</h3><span className="rounded-full bg-muted px-2.5 py-1 text-xs font-medium">{coupon.code}</span><span className={`rounded-full px-2.5 py-1 text-xs ${coupon.isActive ? "bg-primary/10 text-primary" : "bg-muted text-muted-foreground"}`}>{coupon.isActive ? "Active" : "Paused"}</span>{coupon.isAutoApply && <span className="rounded-full bg-accent px-2.5 py-1 text-xs">Auto banner</span>}</div><p className="mt-2 text-sm text-muted-foreground">{coupon.type === "Percentage" ? `${coupon.value}% off` : coupon.type === "Fixed" ? `${money(coupon.value)} off` : "Free delivery"} · Minimum {money(coupon.minimumOrder)} · {new Date(coupon.startsAtUtc).toLocaleDateString()}–{new Date(coupon.endsAtUtc).toLocaleDateString()}</p>{coupon.bannerText && <p className="mt-2 rounded-lg bg-muted/70 p-3 text-sm">{coupon.bannerText}</p>}</div><ClientCan permission="promotions.manage"><div className="flex gap-2"><button type="button" onClick={() => edit(coupon)} className="min-h-10 rounded-md border px-4 text-sm font-medium">Edit</button><button type="button" onClick={() => void toggle(coupon)} className="min-h-10 rounded-md border px-4 text-sm font-medium">{coupon.isActive ? "Pause" : "Reactivate"}</button></div></ClientCan></div>
          <dl className="mt-5 grid grid-cols-2 gap-3 sm:grid-cols-4"><div className="rounded-lg bg-muted/50 p-3"><dt className="text-xs text-muted-foreground">Redemptions</dt><dd className="mt-1 text-lg font-semibold">{coupon.usageCount}{coupon.globalUsageLimit !== null && ` / ${coupon.globalUsageLimit}`}</dd></div><div className="rounded-lg bg-muted/50 p-3"><dt className="text-xs text-muted-foreground">Coupon sales</dt><dd className="mt-1 text-lg font-semibold">{money(coupon.sales)}</dd></div><div className="rounded-lg bg-muted/50 p-3"><dt className="text-xs text-muted-foreground">Discount issued</dt><dd className="mt-1 text-lg font-semibold">{money(coupon.discountIssued)}</dd></div><div className="rounded-lg bg-muted/50 p-3"><dt className="text-xs text-muted-foreground">Estimated sales uplift</dt><dd className="mt-1 text-lg font-semibold">{money(coupon.estimatedSalesUplift)}</dd></div></dl>
        </article>)}</div>}
    </section>
  </div>;
}

