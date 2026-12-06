"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { adminApi, ApiError } from "@/lib/api/admin";
import type { Branch, BranchRequest } from "@/lib/api/admin-types";
import { buttonClass, DataState, inputClass, labelClass, Notice, secondaryButtonClass } from "@/components/admin/data-state";

const blank: BranchRequest = { name: "", code: "", address: "", latitude: null, longitude: null, phone: "", email: "", isActive: true, acceptsPickup: true, acceptsDelivery: true };

export function BranchList() {
  const [branches, setBranches] = useState<Branch[]>([]); const [loading, setLoading] = useState(true); const [error, setError] = useState<string | null>(null);
  const [form, setForm] = useState(false); const [draft, setDraft] = useState(blank); const [saving, setSaving] = useState(false); const [notice, setNotice] = useState("");
  const load = async () => { setLoading(true); try { setBranches((await adminApi.branches()).items); setError(null); } catch (e) { setError(e instanceof Error ? e.message : "Request failed"); } finally { setLoading(false); } };
  useEffect(() => { let live = true; void adminApi.branches().then(result => { if (live) { setBranches(result.items); setError(null); } }).catch(e => { if (live) setError(e instanceof Error ? e.message : "Request failed"); }).finally(() => { if (live) setLoading(false); }); return () => { live = false; }; }, []);
  const save = async (event: React.FormEvent) => { event.preventDefault(); setSaving(true); setNotice(""); try { const branch = await adminApi.saveBranch(null, draft); setDraft(blank); setForm(false); setNotice(`${branch.name} was created.`); await load(); } catch (e) { setNotice(e instanceof ApiError ? e.message : "Could not save branch."); } finally { setSaving(false); } };
  return <section className="space-y-6">
    <div className="flex flex-wrap items-end justify-between gap-3"><div><p className="text-sm font-medium text-primary">Business setup</p><h1 className="mt-1 text-3xl font-semibold">Branches</h1><p className="mt-2 text-sm text-muted-foreground">Manage locations and their operating schedules.</p></div><button className={buttonClass} onClick={() => setForm(x => !x)}>{form ? "Close form" : "Add branch"}</button></div>
    {notice && <Notice message={notice} kind={notice.includes("created") ? "success" : "error"} />}
    {form && <form onSubmit={save} className="grid gap-4 rounded-xl border bg-card p-5 sm:grid-cols-2">
      <label className={labelClass}>Branch name<input required className={inputClass} value={draft.name} onChange={e => setDraft({ ...draft, name: e.target.value })} /></label>
      <label className={labelClass}>Code<input required className={inputClass} value={draft.code} onChange={e => setDraft({ ...draft, code: e.target.value.toUpperCase() })} /></label>
      <label className={`${labelClass} sm:col-span-2`}>Address<input className={inputClass} value={draft.address ?? ""} onChange={e => setDraft({ ...draft, address: e.target.value })} /></label>
      <label className={labelClass}>Phone<input className={inputClass} value={draft.phone ?? ""} onChange={e => setDraft({ ...draft, phone: e.target.value })} /></label>
      <label className={labelClass}>Email<input type="email" className={inputClass} value={draft.email ?? ""} onChange={e => setDraft({ ...draft, email: e.target.value })} /></label>
      <div className="flex flex-wrap gap-5 sm:col-span-2"><label className="flex items-center gap-2 text-sm"><input type="checkbox" checked={draft.acceptsPickup} onChange={e => setDraft({ ...draft, acceptsPickup: e.target.checked })} />Pickup</label><label className="flex items-center gap-2 text-sm"><input type="checkbox" checked={draft.acceptsDelivery} onChange={e => setDraft({ ...draft, acceptsDelivery: e.target.checked })} />Delivery</label></div>
      <div className="flex gap-2 sm:col-span-2"><button className={buttonClass} disabled={saving}>{saving ? "Saving…" : "Create branch"}</button><button type="button" className={secondaryButtonClass} onClick={() => setForm(false)}>Cancel</button></div>
    </form>}
    <DataState loading={loading} error={error} empty={branches.length === 0} emptyTitle="No branches yet">
      <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-3">{branches.map(branch => <Link key={branch.id} href={`/admin/branches/${branch.id}`} className="group rounded-xl border bg-card p-5 transition hover:border-primary/50 hover:shadow-sm"><div className="flex justify-between gap-3"><div><h2 className="font-semibold group-hover:text-primary">{branch.name}</h2><p className="mt-1 text-sm text-muted-foreground">{branch.code}{branch.address ? ` · ${branch.address}` : ""}</p></div><span className={`h-fit rounded-full px-2.5 py-1 text-xs ${branch.isActive ? "bg-emerald-100 text-emerald-800" : "bg-muted text-muted-foreground"}`}>{branch.isActive ? "Active" : "Inactive"}</span></div><p className="mt-4 text-xs text-muted-foreground">{[branch.acceptsPickup && "Pickup", branch.acceptsDelivery && "Delivery"].filter(Boolean).join(" · ")}</p></Link>)}</div>
    </DataState>
  </section>;
}
