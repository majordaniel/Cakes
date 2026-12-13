"use client";

import { useCallback, useEffect, useState, type FormEvent } from "react";
import { platformApi, type PlatformDomain, type PlatformTenant } from "@/lib/api/platform";
import { usePlatformPermissions } from "@/lib/platform/use-platform-permissions";

export function PlatformDomainManager() {
  const { can, loading: permissionsLoading } = usePlatformPermissions();
  const [domains, setDomains] = useState<PlatformDomain[]>([]);
  const [tenants, setTenants] = useState<PlatformTenant[]>([]);
  const [selectedTenant, setSelectedTenant] = useState("");
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");

  const refresh = useCallback(async () => {
    setLoading(true);
    try {
      const [nextDomains, nextTenants] = await Promise.all([platformApi.domains(), platformApi.tenants()]);
      setDomains(nextDomains); setTenants(nextTenants);
      if (!selectedTenant && nextTenants.length) setSelectedTenant(nextTenants[0].id);
      setError("");
    } catch (reason) { setError(reason instanceof Error ? reason.message : "Could not load domains."); }
    finally { setLoading(false); }
  }, [selectedTenant]);
  useEffect(() => {
    let active = true;
    Promise.all([platformApi.domains(), platformApi.tenants()]).then(([nextDomains, nextTenants]) => {
      if (!active) return;
      setDomains(nextDomains); setTenants(nextTenants);
      if (nextTenants.length) setSelectedTenant(nextTenants[0].id);
      setError("");
    }).catch(reason => { if (active) setError(reason instanceof Error ? reason.message : "Could not load domains."); })
      .finally(() => { if (active) setLoading(false); });
    return () => { active = false; };
  }, []);

  async function addDomain(event: FormEvent<HTMLFormElement>) {
    event.preventDefault(); if (!selectedTenant) return;
    const values = new FormData(event.currentTarget);
    setBusy(true); setError(""); setNotice("");
    try {
      const domain = await platformApi.attachDomain(selectedTenant, String(values.get("host")), values.get("isPrimary") === "on");
      setNotice(domain.isVerified ? `${domain.host} is attached and ready.` : `${domain.host} is attached. Verify it after configuring DNS.`);
      event.currentTarget.reset(); await refresh();
    } catch (reason) { setError(reason instanceof Error ? reason.message : "Could not attach domain."); }
    finally { setBusy(false); }
  }

  async function verify(domain: PlatformDomain) {
    setBusy(true); setError(""); setNotice("");
    try {
      const token = window.prompt(`Enter the verification token configured for ${domain.host}.`, domain.verificationToken ?? "");
      if (!token) return;
      await platformApi.verifyDomain(domain.id, token);
      setNotice(`${domain.host} verified.`); await refresh();
    }
    catch (reason) { setError(reason instanceof Error ? reason.message : "Could not verify domain."); }
    finally { setBusy(false); }
  }

  return <section className="space-y-6">
    <div><p className="text-sm font-medium text-primary">Platform administration</p><h1 className="mt-1 text-3xl font-semibold tracking-tight">Domains</h1><p className="mt-2 text-sm text-muted-foreground">Attach business hosts and confirm domains used by the storefront.</p></div>
    {notice && <p role="status" className="rounded-lg border border-emerald-700/20 bg-emerald-50 p-3 text-sm text-emerald-900">{notice}</p>}
    {error && <p role="alert" className="rounded-lg border border-destructive/40 bg-card p-3 text-sm text-destructive">{error}</p>}
    {can("platform.domains.manage") && <form onSubmit={addDomain} className="grid gap-4 rounded-xl border bg-card p-5 sm:grid-cols-[1fr_1fr_auto] sm:items-end">
      <label className="space-y-1 text-sm">Tenant<select required value={selectedTenant} onChange={event => setSelectedTenant(event.target.value)} className="h-10 w-full rounded-md border bg-background px-3"><option value="" disabled>Select a tenant</option>{tenants.map(tenant => <option key={tenant.id} value={tenant.id}>{tenant.name}</option>)}</select></label>
      <label className="space-y-1 text-sm">Domain<input name="host" required pattern="[a-zA-Z0-9.-]+" placeholder="shop.example.com" className="h-10 w-full rounded-md border bg-background px-3" /></label>
      <div className="flex flex-wrap items-center gap-3"><label className="flex items-center gap-2 text-sm"><input name="isPrimary" type="checkbox" />Primary</label><button disabled={busy || permissionsLoading || tenants.length === 0} className="h-10 rounded-md bg-primary px-4 text-sm font-semibold text-primary-foreground">Attach domain</button></div>
    </form>}
    <div className="overflow-hidden rounded-xl border bg-card">
      <div className="border-b px-4 py-3"><h2 className="font-semibold">Attached domains</h2></div>
      {loading && <p role="status" className="p-5 text-sm text-muted-foreground">Loading domains…</p>}
      {!loading && domains.length === 0 && <p className="p-8 text-center text-sm text-muted-foreground">No domains are attached to a tenant yet.</p>}
      {!loading && domains.length > 0 && <div className="divide-y">{domains.map(domain => <article key={domain.id} className="flex flex-col gap-3 p-4 sm:flex-row sm:items-center sm:justify-between"><div><h3 className="font-medium">{domain.host}</h3><p className="text-sm text-muted-foreground">{domain.tenantName}{domain.isPrimary ? " · Primary" : ""} · SSL {domain.sslStatus}</p>{!domain.isVerified && domain.verificationToken && <p className="mt-1 break-all text-xs text-muted-foreground">Challenge token: {domain.verificationToken}</p>}</div><div className="flex items-center gap-3"><span className={`text-sm ${domain.isVerified ? "text-emerald-700" : "text-amber-800"}`}>{domain.isVerified ? "Verified" : `Pending ${domain.verificationMethod} verification`}</span>{!domain.isVerified && can("platform.domains.manage") && <button disabled={busy} onClick={() => void verify(domain)} className="rounded-md border px-3 py-2 text-sm">Verify</button>}</div></article>)}</div>}
    </div>
  </section>;
}
