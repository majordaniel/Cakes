"use client";

import { useEffect, useState } from "react";
import type { FormEvent } from "react";
import { useRouter } from "next/navigation";
import { platformApi, type PlatformTenant, type TenantAdmin } from "@/lib/api/platform";

export default function ImpersonationPage() {
  const router = useRouter();
  const [tenants, setTenants] = useState<PlatformTenant[]>([]); const [admins, setAdmins] = useState<TenantAdmin[]>([]); const [tenantId, setTenantId] = useState(""); const [targetUserId, setTargetUserId] = useState(""); const [reason, setReason] = useState(""); const [message, setMessage] = useState("");
  useEffect(() => { platformApi.tenants().then(setTenants).catch(() => setTenants([])); }, []);
  useEffect(() => { if (tenantId) platformApi.tenantAdmins(tenantId).then(setAdmins).catch(() => setAdmins([])); }, [tenantId]);
  async function start(event: FormEvent) { event.preventDefault(); try { const result = await platformApi.startImpersonation(tenantId, targetUserId, reason, 30); setMessage(`Session started for ${result.impersonatedUserName}; expires ${new Date(result.expiresAt).toLocaleString()}.`); router.push("/admin"); } catch (error) { setMessage(error instanceof Error ? error.message : "Could not start session."); } }
  return <section className="max-w-2xl space-y-6"><div><p className="text-sm font-medium text-primary">Audited support access</p><h1 className="mt-1 text-3xl font-semibold">Impersonation</h1><p className="mt-2 text-sm text-muted-foreground">Only tenant Business Owners can be selected. Sessions expire after 30 minutes and every action records both identities.</p></div><form onSubmit={start} className="space-y-4 rounded-xl border bg-card p-6"><label className="block text-sm font-medium">Tenant<select required value={tenantId} onChange={event => setTenantId(event.target.value)} className="mt-2 min-h-11 w-full rounded-lg border bg-background px-3"><option value="">Select tenant</option>{tenants.map(tenant => <option key={tenant.id} value={tenant.id}>{tenant.name}</option>)}</select></label><label className="block text-sm font-medium">Tenant admin<select required value={targetUserId} onChange={event => setTargetUserId(event.target.value)} className="mt-2 min-h-11 w-full rounded-lg border bg-background px-3"><option value="">Select admin</option>{admins.map(admin => <option key={admin.id} value={admin.id}>{admin.fullName} — {admin.email}</option>)}</select></label><label className="block text-sm font-medium">Reason (minimum 10 characters)<textarea required minLength={10} value={reason} onChange={event => setReason(event.target.value)} className="mt-2 min-h-28 w-full rounded-lg border bg-background p-3" /></label><button type="submit" className="rounded-lg bg-primary px-4 py-3 text-sm font-semibold text-primary-foreground">Start 30-minute session</button>{message && <p role="status" className="text-sm">{message}</p>}</form></section>;
}
