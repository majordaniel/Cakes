"use client";

import { useCallback, useEffect, useState } from "react";
import Image from "next/image";
import { adminApi, ApiError } from "@/lib/api/admin";
import type { Branch, DailyBakeSheetLine, ProductionAssignee, ProductionCapacity, ProductionStatus, ProductionTicket } from "@/lib/api/admin-types";
import { DataState, Notice, buttonClass, inputClass, secondaryButtonClass } from "@/components/admin/data-state";

type BranchOption = Branch & { id: string; name: string };
const next: Record<ProductionStatus, ProductionStatus[]> = {
  Queued: ["Baking", "OnHold"], Baking: ["Cooling", "OnHold", "Remake"], Cooling: ["Decorating", "OnHold", "Remake"],
  Decorating: ["Ready", "OnHold", "Remake"], Ready: ["OnHold", "Remake"], OnHold: ["Queued", "Baking", "Cooling", "Decorating", "Remake"], Remake: ["Queued", "OnHold"],
};
const readable = (value: string) => value.replace(/([a-z])([A-Z])/g, "$1 $2");
const today = () => new Date().toISOString().slice(0, 10);

export function ProductionBoard({ canManage, canSelectBranch }: { canManage: boolean; canSelectBranch: boolean }) {
  const [branches, setBranches] = useState<BranchOption[]>([]); const [branchId, setBranchId] = useState(""); const [date, setDate] = useState(today());
  const [tickets, setTickets] = useState<ProductionTicket[]>([]); const [assignees, setAssignees] = useState<ProductionAssignee[]>([]);
  const [sheet, setSheet] = useState<DailyBakeSheetLine[]>([]); const [capacity, setCapacity] = useState<ProductionCapacity | null>(null);
  const [loading, setLoading] = useState(true); const [error, setError] = useState<string | null>(null); const [message, setMessage] = useState<{ text: string; kind: "success" | "error" } | null>(null);
  const [saving, setSaving] = useState<string | null>(null); const [assignment, setAssignment] = useState<Record<string, { baker: string; decorator: string }>>({});
  const load = useCallback(async (selectedBranch = branchId, selectedDate = date) => {
    if (!selectedBranch && canSelectBranch) return;
    setLoading(true); setError(null);
    try {
      const [ticketPage, bakeSheet, cap, staff] = await Promise.all([
        adminApi.productionTickets({ branchId: selectedBranch || undefined, dueDate: selectedDate, pageSize: 100 }),
        selectedBranch ? adminApi.dailyBakeSheet(selectedBranch, selectedDate) : Promise.resolve([]),
        selectedBranch ? adminApi.productionCapacity(selectedBranch, selectedDate) : Promise.resolve(null),
        canManage && selectedBranch ? adminApi.productionAssignees(selectedBranch) : Promise.resolve([]),
      ]);
      setTickets(ticketPage.items ?? []); setSheet(bakeSheet); setCapacity(cap); setAssignees(staff);
      setAssignment(Object.fromEntries((ticketPage.items ?? []).map(ticket => [ticket.id, { baker: ticket.assignedBakerUserId ?? "", decorator: ticket.assignedDecoratorUserId ?? "" }])));
    } catch (cause) { setError(cause instanceof ApiError ? cause.message : "Could not load production work."); }
    finally { setLoading(false); }
  }, [branchId, date, canManage, canSelectBranch]);
  useEffect(() => { if (!canSelectBranch) return; let alive = true; void adminApi.branches().then(page => { if (!alive) return; const list = (page.items ?? []).filter((b): b is BranchOption => Boolean(b.id && b.name)); setBranches(list); if (list[0]?.id) setBranchId(list[0].id); }).catch(cause => { if (alive) setError(cause instanceof Error ? cause.message : "Could not load branches."); }).finally(() => { if (alive) setLoading(false); }); return () => { alive = false; }; }, [canSelectBranch]);
  useEffect(() => { if (branchId || !canSelectBranch) { const timer = setTimeout(() => void load(branchId, date), 0); return () => clearTimeout(timer); } }, [branchId, date, load, canSelectBranch]);
  const run = async (key: string, action: () => Promise<unknown>, success: string) => { setSaving(key); setMessage(null); try { await action(); await load(); setMessage({ text: success, kind: "success" }); } catch (cause) { setMessage({ text: cause instanceof Error ? cause.message : "The change could not be saved.", kind: "error" }); } finally { setSaving(null); } };
  const changeStatus = (ticket: ProductionTicket, status: ProductionStatus) => {
    const reason = status === "OnHold" || status === "Remake" ? window.prompt(`Reason for ${readable(status).toLowerCase()}:`) : null;
    if ((status === "OnHold" || status === "Remake") && !reason?.trim()) return;
    void run(ticket.id, () => adminApi.updateProductionTicket(ticket.id, status, reason), `${ticket.orderNumber}: ${readable(status)}.`);
  };
  const assign = (ticket: ProductionTicket) => { const value = assignment[ticket.id] ?? { baker: "", decorator: "" }; void run(ticket.id, () => adminApi.assignProductionTicket(ticket.id, value.baker || null, value.decorator || null), "Ticket assignment saved."); };
  const printSheet = () => { if (!branchId) return; document.body.dataset.printTarget = "bake-sheet"; window.addEventListener("afterprint", () => { delete document.body.dataset.printTarget; }, { once: true }); window.print(); };

  return <section className="grid gap-5"><header className="flex flex-wrap items-end justify-between gap-3"><div><p className="text-sm text-muted-foreground">Production · tablet workspace</p><h1 className="text-2xl font-semibold">Production board</h1></div><div className="flex flex-wrap gap-2">{canSelectBranch && <><label className="sr-only" htmlFor="production-branch">Branch</label><select id="production-branch" aria-label="Branch" className={inputClass} value={branchId} onChange={event => setBranchId(event.target.value)}>{branches.map(branch => <option key={branch.id} value={branch.id}>{branch.name}</option>)}</select></> }<input aria-label="Production date" className={inputClass} type="date" value={date} onChange={event => setDate(event.target.value)} />{branchId && <button type="button" className={secondaryButtonClass} onClick={printSheet}>Print Daily Bake Sheet</button>}</div></header>
    {message && <Notice message={message.text} kind={message.kind} />}
    {capacity && <section className="grid grid-cols-3 gap-3 rounded-xl border bg-card p-4" aria-label="Capacity summary"><Metric label="Capacity" value={capacity.capacityUnits} /><Metric label="Booked" value={capacity.bookedUnits} /><Metric label="Available" value={capacity.availableUnits} /></section>}
    <DataState loading={loading} error={error} empty={!loading && tickets.length === 0} emptyTitle="No production tickets for this branch and date">
      <div className="grid gap-4" aria-label="Production tickets">{tickets.map(ticket => {
        const selected = assignment[ticket.id] ?? { baker: "", decorator: "" };
        return <article key={ticket.id} className="grid gap-4 rounded-xl border bg-card p-4 xl:grid-cols-[1fr_18rem]"><div className="grid content-start gap-3"><header className="flex flex-wrap items-start justify-between gap-3"><div><p className="text-xs text-muted-foreground">Due {ticket.dueDate} · {ticket.dueTime}</p><h2 className="text-lg font-semibold">{ticket.productName} <span className="text-sm font-normal">× {ticket.quantity}</span></h2><p className="text-sm text-muted-foreground">Order {ticket.orderNumber} · {readable(ticket.status)}{ticket.isUrgent ? " · URGENT" : ""}</p></div>{canManage && <button disabled={saving === ticket.id} className={secondaryButtonClass} onClick={() => void run(ticket.id, () => adminApi.setProductionUrgency(ticket.id, !ticket.isUrgent), ticket.isUrgent ? "Urgency removed." : "Ticket marked urgent.")}>{ticket.isUrgent ? "Remove urgent" : "Mark urgent"}</button>}</header>
          <div className="flex flex-wrap gap-2">{ticket.options.map((option, i) => <span key={`${option.group}-${i}`} className="rounded-full bg-muted px-2.5 py-1 text-xs">{option.group}: {option.value}</span>)}</div>
          {ticket.messageOnCake && <p className="rounded-md bg-pink-50 p-3 text-sm"><strong>Message:</strong> {ticket.messageOnCake}</p>}{ticket.designNotes && <p className="text-sm"><strong>Design notes:</strong> {ticket.designNotes}</p>}{ticket.allergens && <p className="text-sm text-amber-800"><strong>Allergens:</strong> {ticket.allergens}</p>}
          {ticket.referenceImages.length > 0 && <div className="flex gap-2 overflow-x-auto">{ticket.referenceImages.map(url => <a key={url} href={url} target="_blank" rel="noreferrer"><Image unoptimized width={96} height={96} src={url} alt="Cake reference" className="h-24 w-24 rounded-md border object-cover" /></a>)}</div>}
          <div className="flex flex-wrap gap-2">{(next[ticket.status] ?? []).map(status => <button key={status} type="button" disabled={saving === ticket.id} className={status === "Ready" ? buttonClass : secondaryButtonClass} onClick={() => changeStatus(ticket, status)}>{status === "Baking" ? "Start baking" : `Move to ${readable(status)}`}</button>)}</div>
        </div>
        {canManage && <aside className="grid content-start gap-3 rounded-lg bg-muted/40 p-3"><h3 className="font-medium">Assignment</h3><label className="grid gap-1 text-sm">Baker<select aria-label="Baker assignment" className={inputClass} value={selected.baker} onChange={event => setAssignment(current => ({ ...current, [ticket.id]: { ...selected, baker: event.target.value } }))}><option value="">Unassigned</option>{assignees.map(user => <option key={user.id} value={user.id}>{user.fullName}</option>)}</select></label><label className="grid gap-1 text-sm">Decorator<select aria-label="Decorator assignment" className={inputClass} value={selected.decorator} onChange={event => setAssignment(current => ({ ...current, [ticket.id]: { ...selected, decorator: event.target.value } }))}><option value="">Unassigned</option>{assignees.map(user => <option key={user.id} value={user.id}>{user.fullName}</option>)}</select></label><button className={secondaryButtonClass} disabled={saving === ticket.id} onClick={() => assign(ticket)}>Save assignment</button></aside>}
        </article>;
      })}</div>
    </DataState>
    {branchId && <section className="printable-bake-sheet rounded-xl border bg-card p-5"><header className="flex items-center justify-between"><div><h2 className="text-lg font-semibold">Daily Bake Sheet</h2><p className="text-sm text-muted-foreground">{branches.find(branch => branch.id === branchId)?.name} · {date}</p></div><button className={`${secondaryButtonClass} no-print`} onClick={printSheet}>Print</button></header><div className="mt-4 overflow-x-auto"><table className="w-full min-w-[600px] text-left text-sm"><thead><tr className="border-b text-muted-foreground"><th className="py-2">Product</th><th>Size</th><th>Variety / flavour</th><th>Tickets</th><th>Quantity</th><th>Priority</th></tr></thead><tbody>{sheet.map((line, index) => <tr key={`${line.productId}-${line.size}-${line.variety}-${index}`} className="border-b"><td className="py-2 font-medium">{line.productName}</td><td>{line.size ?? "—"}</td><td>{line.variety ?? "—"}</td><td>{line.ticketCount}</td><td>{line.totalQuantity}</td><td>{line.hasUrgentTicket ? "Urgent" : "Normal"}</td></tr>)}</tbody></table>{sheet.length === 0 && <p className="py-4 text-sm text-muted-foreground">No bake sheet rows for this date.</p>}</div></section>}
  </section>;
}

function Metric({ label, value }: { label: string; value: number }) { return <div><p className="text-xs text-muted-foreground">{label}</p><p className="text-xl font-semibold">{value}</p></div>; }
