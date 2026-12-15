"use client";

import { FormEvent, useEffect, useState } from "react";
import { platformApi, type PlatformPlan } from "@/lib/api/platform";

const empty = { name: "", description: "", maxBranches: 3, maxStaffUsers: 10, maxProducts: 100, featureSetJson: "{}", status: "Active" };

export default function PlansPage() {
  const [plans, setPlans] = useState<PlatformPlan[]>([]);
  const [form, setForm] = useState(empty);
  const [message, setMessage] = useState("");
  const load = () => platformApi.plans().then(setPlans).catch(error => setMessage(error.message));
  useEffect(() => { void load(); }, []);
  async function save(event: FormEvent) { event.preventDefault(); setMessage(""); try { await platformApi.savePlan(form); setForm(empty); await load(); setMessage("Plan saved."); } catch (error) { setMessage(error instanceof Error ? error.message : "Unable to save plan."); } }
  return <section className="space-y-6"><div><p className="text-sm font-semibold uppercase tracking-widest text-primary">Entitlements</p><h1 className="mt-2 font-serif text-3xl">Plans</h1><p className="mt-2 text-muted-foreground">Define limits and the feature set available to each tenant.</p></div>
    <div className="grid gap-6 lg:grid-cols-[minmax(0,1fr)_360px]"><div className="overflow-x-auto rounded-2xl border border-border bg-card"><table className="w-full text-left text-sm"><thead className="border-b bg-secondary/40"><tr><th className="p-4">Name</th><th className="p-4">Branches</th><th className="p-4">Staff</th><th className="p-4">Products</th><th className="p-4">Status</th></tr></thead><tbody>{plans.map(plan => <tr key={plan.id} className="border-b last:border-0"><td className="p-4 font-medium">{plan.name}<div className="text-xs text-muted-foreground">{plan.description}</div></td><td className="p-4">{plan.maxBranches}</td><td className="p-4">{plan.maxStaffUsers}</td><td className="p-4">{plan.maxProducts}</td><td className="p-4">{plan.status}</td></tr>)}</tbody></table></div>
      <form onSubmit={save} className="space-y-4 rounded-2xl border border-border bg-card p-5"><h2 className="font-serif text-xl">New plan</h2>{[["name","Name"],["description","Description"]].map(([key,label]) => <label key={key} className="block text-sm font-medium">{label}<input required={key === "name"} value={form[key as keyof typeof form] as string} onChange={event => setForm({ ...form, [key]: event.target.value })} className="mt-1 min-h-11 w-full rounded-xl border border-border bg-background px-3" /></label>)}{[["maxBranches","Branches"],["maxStaffUsers","Staff users"],["maxProducts","Products"]].map(([key,label]) => <label key={key} className="block text-sm font-medium">{label}<input type="number" min="0" required value={form[key as keyof typeof form] as number} onChange={event => setForm({ ...form, [key]: Number(event.target.value) })} className="mt-1 min-h-11 w-full rounded-xl border border-border bg-background px-3" /></label>)}<button className="min-h-11 w-full rounded-xl bg-primary px-4 text-sm font-semibold text-primary-foreground">Save plan</button>{message && <p className="text-sm text-muted-foreground">{message}</p>}</form></div></section>;
}
