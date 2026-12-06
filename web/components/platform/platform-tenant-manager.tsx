"use client";

import { useCallback, useEffect, useState, type FormEvent } from "react";
import { platformApi, type PlatformTenant } from "@/lib/api/platform";
import { usePlatformPermissions } from "@/lib/platform/use-platform-permissions";

export function PlatformTenantManager() {
  const { can, loading: permissionsLoading } = usePlatformPermissions();
  const [tenants, setTenants] = useState<PlatformTenant[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [formOpen, setFormOpen] = useState(false);
  const [editing, setEditing] = useState<PlatformTenant | null>(null);

  const refresh = useCallback(async () => {
    setLoading(true);
    try { setTenants(await platformApi.tenants()); setError(""); }
    catch (reason) { setError(reason instanceof Error ? reason.message : "Could not load tenants."); }
    finally { setLoading(false); }
  }, []);
  useEffect(() => {
    let active = true;
    platformApi.tenants().then(value => { if (active) { setTenants(value); setError(""); } })
      .catch(reason => { if (active) setError(reason instanceof Error ? reason.message : "Could not load tenants."); })
      .finally(() => { if (active) setLoading(false); });
    return () => { active = false; };
  }, []);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault(); setError(""); setNotice("");
    const values = new FormData(event.currentTarget);
    try {
      if (editing) {
        await platformApi.updateTenant(editing.id, {
          name: String(values.get("tenantName")),
          timeZone: String(values.get("timeZone")),
          currency: String(values.get("currency")),
        });
        setNotice("Tenant details updated.");
      } else {
        const created = await platformApi.createTenant({
          tenantName: String(values.get("tenantName")),
          slug: String(values.get("slug")),
          primaryHost: String(values.get("primaryHost")),
          ownerFullName: String(values.get("ownerFullName")),
          ownerEmail: String(values.get("ownerEmail")),
          ownerPassword: String(values.get("ownerPassword")),
          ownerPhone: String(values.get("ownerPhone")) || null,
          timeZone: String(values.get("timeZone")),
          currency: String(values.get("currency")),
        });
        setNotice(`Created ${created.tenantName}. Its storefront is available at http://${created.primaryHost}:3000.`);
      }
      setFormOpen(false); setEditing(null); await refresh();
    } catch (reason) { setError(reason instanceof Error ? reason.message : "Could not save tenant."); }
  }

  async function toggleStatus(tenant: PlatformTenant) {
    setError(""); setNotice("");
    try {
      await platformApi.setSuspended(tenant.id, tenant.status !== "Suspended");
      setNotice(tenant.status === "Suspended" ? `${tenant.name} reactivated.` : `${tenant.name} suspended.`);
      await refresh();
    } catch (reason) { setError(reason instanceof Error ? reason.message : "Could not update tenant status."); }
  }

  function startEdit(tenant: PlatformTenant) { setEditing(tenant); setFormOpen(true); setNotice(""); setError(""); }
  function closeForm() { setFormOpen(false); setEditing(null); }
  const canCreate = can("platform.tenants.create");
  const canEdit = can("platform.tenants.update");
  const canChangeStatus = can("platform.tenants.status");

  return <section className="space-y-6">
    <div className="flex flex-wrap items-end justify-between gap-3"><div><p className="text-sm font-medium text-primary">Platform administration</p><h1 className="mt-1 text-3xl font-semibold tracking-tight">Tenants</h1><p className="mt-2 text-sm text-muted-foreground">Create and manage the businesses using CakeShop.</p></div>
      {canCreate && <button onClick={() => { setEditing(null); setFormOpen(true); setNotice(""); }} className="rounded-md bg-primary px-4 py-2.5 text-sm font-semibold text-primary-foreground">Create tenant</button>}
    </div>
    {notice && <p role="status" className="rounded-lg border border-emerald-700/20 bg-emerald-50 p-3 text-sm text-emerald-900">{notice}</p>}
    {error && <p role="alert" className="rounded-lg border border-destructive/40 bg-card p-3 text-sm text-destructive">{error}</p>}

    {formOpen && <form key={editing?.id ?? "new-tenant"} onSubmit={submit} className="grid gap-4 rounded-xl border bg-card p-5 sm:grid-cols-2">
      <h2 className="text-lg font-semibold sm:col-span-2">{editing ? `Edit ${editing.name}` : "Create a tenant"}</h2>
      <label className="space-y-1 text-sm">Business name<input name="tenantName" required maxLength={200} defaultValue={editing?.name} className="h-10 w-full rounded-md border bg-background px-3" /></label>
      <label className="space-y-1 text-sm">Slug<input name="slug" required disabled={Boolean(editing)} pattern="[a-z0-9]+(?:-[a-z0-9]+)*" placeholder="sweet-shop" defaultValue={editing?.slug} className="h-10 w-full rounded-md border bg-background px-3 disabled:opacity-60" /></label>
      {!editing && <label className="space-y-1 text-sm">Primary domain<input name="primaryHost" required pattern="[a-zA-Z0-9.-]+\.localhost" placeholder="sweet-shop.localhost" className="h-10 w-full rounded-md border bg-background px-3" /></label>}
      <label className="space-y-1 text-sm">Time zone<input name="timeZone" required defaultValue={editing?.timeZone ?? "Africa/Lagos"} className="h-10 w-full rounded-md border bg-background px-3" /></label>
      <label className="space-y-1 text-sm">Currency<input name="currency" required minLength={3} maxLength={3} defaultValue={editing?.currency ?? "NGN"} className="h-10 w-full rounded-md border bg-background px-3 uppercase" /></label>
      {!editing && <>
        <label className="space-y-1 text-sm">Owner full name<input name="ownerFullName" required className="h-10 w-full rounded-md border bg-background px-3" /></label>
        <label className="space-y-1 text-sm">Owner email<input name="ownerEmail" required type="email" className="h-10 w-full rounded-md border bg-background px-3" /></label>
        <label className="space-y-1 text-sm">Owner password<input name="ownerPassword" required type="password" minLength={12} autoComplete="new-password" className="h-10 w-full rounded-md border bg-background px-3" /></label>
        <label className="space-y-1 text-sm">Owner phone (optional)<input name="ownerPhone" type="tel" className="h-10 w-full rounded-md border bg-background px-3" /></label>
      </>}
      <div className="flex gap-2 sm:col-span-2"><button disabled={permissionsLoading} className="rounded-md bg-primary px-4 py-2 text-sm font-semibold text-primary-foreground">{editing ? "Save changes" : "Create tenant"}</button><button type="button" onClick={closeForm} className="rounded-md border px-4 py-2 text-sm">Cancel</button></div>
    </form>}

    <div className="overflow-hidden rounded-xl border bg-card">
      <div className="border-b px-4 py-3"><h2 className="font-semibold">Business tenants</h2></div>
      {loading && <p role="status" className="p-5 text-sm text-muted-foreground">Loading tenants…</p>}
      {!loading && tenants.length === 0 && <p className="p-8 text-center text-sm text-muted-foreground">No tenants yet. Create the first business to get started.</p>}
      {!loading && tenants.length > 0 && <div className="divide-y">{tenants.map(tenant => <article key={tenant.id} className="flex flex-col gap-3 p-4 sm:flex-row sm:items-center sm:justify-between">
        <div className="min-w-0"><div className="flex flex-wrap items-center gap-2"><h3 className="font-semibold">{tenant.name}</h3><span className={`rounded-full px-2 py-0.5 text-xs ${tenant.status === "Suspended" ? "bg-amber-100 text-amber-900" : "bg-emerald-100 text-emerald-900"}`}>{tenant.status}</span></div><p className="mt-1 break-all text-sm text-muted-foreground">{tenant.primaryHost ? `http://${tenant.primaryHost}:3000` : tenant.slug}</p><p className="text-xs text-muted-foreground">{tenant.currency} · {tenant.timeZone}</p></div>
        {(canEdit || canChangeStatus) && <div className="flex shrink-0 gap-2">{canEdit && <button onClick={() => startEdit(tenant)} className="rounded-md border px-3 py-2 text-sm">Edit</button>}{canChangeStatus && <button onClick={() => void toggleStatus(tenant)} className="rounded-md border px-3 py-2 text-sm">{tenant.status === "Suspended" ? "Reactivate" : "Suspend"}</button>}</div>}
      </article>)}</div>}
    </div>
  </section>;
}
