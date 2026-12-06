"use client";

import Link from "next/link";
import { useCallback, useEffect, useMemo, useState, type FormEvent } from "react";
import { adminApi, ApiError } from "@/lib/api/admin";
import type { AdminOrderDetail, Branch } from "@/lib/api/admin-types";
import { DataState, Notice, buttonClass, inputClass, labelClass, secondaryButtonClass } from "@/components/admin/data-state";

const terminal = new Set(["Completed", "Cancelled", "Refunded"]);
const nextStatuses: Record<string, string[]> = {
  Draft: ["PendingPayment", "Cancelled"], PendingPayment: ["PaymentReview", "Confirmed", "Cancelled"],
  PaymentReview: ["PendingPayment", "Confirmed", "Cancelled"], Confirmed: ["InProduction", "Cancelled"],
  InProduction: ["QualityCheck"], QualityCheck: ["InProduction", "ReadyForCollection"],
  ReadyForCollection: ["OutForDelivery", "Collected"], OutForDelivery: ["Delivered"],
  Delivered: ["Completed"], Collected: ["Completed"], Cancelled: ["Refunded"], Completed: ["Refunded"],
};
const readable = (value: string) => value.replace(/([a-z])([A-Z])/g, "$1 $2");
const transitionPermissions: Record<string, string[]> = {
  PendingPayment: ["orders.create"], PaymentReview: ["payments.confirm"], Confirmed: ["payments.confirm"], Cancelled: ["orders.manage"],
  InProduction: ["production.manage"], QualityCheck: ["production.manage"], ReadyForCollection: ["collection.manage"],
  OutForDelivery: ["delivery.manage"], Delivered: ["delivery.update-own", "delivery.manage"], Collected: ["collection.sign-out"],
  Completed: ["orders.manage"], Refunded: ["refunds.approve"],
};
const money = (value: number) => new Intl.NumberFormat("en-NG", { style: "currency", currency: "NGN", maximumFractionDigits: 0 }).format(value);

export function OrderDetailWorkspace({ orderId, canManage, canReassign, canTransition, permissions }: {
  orderId: string; canManage: boolean; canReassign: boolean; canTransition: boolean; permissions: string[];
}) {
  const [order, setOrder] = useState<AdminOrderDetail | null>(null);
  const [branches, setBranches] = useState<Branch[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [message, setMessage] = useState<{ text: string; kind: "success" | "error" } | null>(null);
  const [working, setWorking] = useState(false);
  const [editing, setEditing] = useState(false);
  const [reason, setReason] = useState("");
  const [targetStatus, setTargetStatus] = useState("");
  const [note, setNote] = useState("");
  const [customerVisible, setCustomerVisible] = useState(false);
  const [attachmentUrl, setAttachmentUrl] = useState("");
  const [attachmentName, setAttachmentName] = useState("");
  const [newBranchId, setNewBranchId] = useState("");
  const [reassignReason, setReassignReason] = useState("");
  const [cancelReason, setCancelReason] = useState("");
  const [edit, setEdit] = useState({ recipientName: "", recipientPhone: "", deliveryAddress: "", requestedDate: "", giftMessage: "", notes: "" });

  const load = useCallback(async () => {
    setLoading(true); setError(null);
    try {
      const [detail, branchPage] = await Promise.all([adminApi.order(orderId), adminApi.branches()]);
      setOrder(detail); setBranches(branchPage.items ?? []); setNewBranchId(detail.branchId);
      setEdit({ recipientName: detail.recipientName ?? "", recipientPhone: detail.recipientPhone ?? "", deliveryAddress: detail.deliveryAddress ?? "", requestedDate: detail.requestedDate, giftMessage: detail.giftMessage ?? "", notes: detail.notes ?? "" });
      setTargetStatus(nextStatuses[detail.status]?.[0] ?? "");
    } catch (cause) { setError(cause instanceof ApiError ? cause.message : "Could not load this order."); }
    finally { setLoading(false); }
  }, [orderId]);
  useEffect(() => { const timer = setTimeout(() => void load(), 0); return () => clearTimeout(timer); }, [load]);

  const statusOptions = useMemo(() => order ? (nextStatuses[order.status] ?? []).filter(status => (transitionPermissions[status] ?? []).some(permission => permissions.includes(permission))) : [], [order, permissions]);
  const action = async (work: () => Promise<unknown>, successText: string) => {
    setWorking(true); setMessage(null);
    try { await work(); await load(); setMessage({ text: successText, kind: "success" }); }
    catch (cause) { setMessage({ text: cause instanceof Error ? cause.message : "The change could not be saved.", kind: "error" }); }
    finally { setWorking(false); }
  };

  const submitNote = (event: FormEvent) => {
    event.preventDefault(); if (!note.trim()) return;
    void action(() => adminApi.addOrderNote(orderId, { body: note, isCustomerVisible: customerVisible }).then(() => setNote("")), "Note added.");
  };
  const submitAttachment = (event: FormEvent) => {
    event.preventDefault(); if (!attachmentUrl.trim()) return;
    void action(() => adminApi.addOrderAttachment(orderId, { orderItemId: null, url: attachmentUrl, kind: "Reference", fileName: attachmentName || null }).then(() => setAttachmentUrl("")), "Attachment added.");
  };
  const saveEdit = (event: FormEvent) => {
    event.preventDefault(); if (!order) return;
    void action(() => adminApi.editOrder(orderId, { ...edit, requestedDate: edit.requestedDate || null, timeSlotId: null,
      items: order.items.map(item => ({ orderItemId: item.id, messageOnCake: item.messageOnCake, designNotes: item.designNotes })),
      managerOverride: false, overrideReason: null }).then(() => setEditing(false)), "Order details updated.");
  };

  return <section className="grid gap-5">
    <header className="flex flex-wrap items-start justify-between gap-3">
      <div><Link href="/admin/orders" className="text-sm text-muted-foreground hover:underline">← Orders</Link><p className="mt-2 text-sm text-muted-foreground">Order detail</p><h1 className="text-2xl font-semibold">{order?.orderNumber ?? "Order"}</h1></div>
      {order && <div className="rounded-lg border bg-card px-4 py-3 text-right"><p className="text-xs text-muted-foreground">Current status</p><p className="font-semibold">{readable(order.status)}</p></div>}
    </header>
    <DataState loading={loading} error={error} empty={!order} emptyTitle="Order not found">
      {order && <>
        {message && <Notice message={message.text} kind={message.kind} />}
        <div className="grid gap-4 lg:grid-cols-[1.4fr_1fr]">
          <section className="grid gap-4">
            <div className="rounded-xl border bg-card p-4"><div className="flex flex-wrap items-start justify-between gap-3"><div><h2 className="font-semibold">Customer and fulfilment</h2><p className="mt-2">{order.customerName ?? order.recipientName ?? "Customer"}</p><p className="text-sm text-muted-foreground">{order.customerPhone ?? order.recipientPhone} · {order.customerEmail}</p><p className="mt-2 text-sm">{readable(order.fulfilmentType)} · {order.requestedDate}</p>{order.deliveryAddress && <p className="text-sm text-muted-foreground">{order.deliveryAddress}</p>}</div>
              {canManage && <button className={secondaryButtonClass} type="button" onClick={() => setEditing(value => !value)}>{editing ? "Close editor" : "Edit order"}</button>}</div>
              {editing && <form onSubmit={saveEdit} className="mt-4 grid gap-3 border-t pt-4 sm:grid-cols-2">
                <label className={labelClass}>Recipient name<input className={inputClass} value={edit.recipientName} onChange={event => setEdit({ ...edit, recipientName: event.target.value })} /></label>
                <label className={labelClass}>Phone<input className={inputClass} value={edit.recipientPhone} onChange={event => setEdit({ ...edit, recipientPhone: event.target.value })} /></label>
                {order.fulfilmentType === "delivery" && <label className={`${labelClass} sm:col-span-2`}>Delivery address<textarea className={inputClass} rows={2} value={edit.deliveryAddress} onChange={event => setEdit({ ...edit, deliveryAddress: event.target.value })} /></label>}
                <label className={labelClass}>Requested date<input type="date" className={inputClass} value={edit.requestedDate} onChange={event => setEdit({ ...edit, requestedDate: event.target.value })} /></label>
                <label className={labelClass}>Gift message<input className={inputClass} value={edit.giftMessage} onChange={event => setEdit({ ...edit, giftMessage: event.target.value })} /></label>
                <label className={`${labelClass} sm:col-span-2`}>Order notes<textarea className={inputClass} rows={2} value={edit.notes} onChange={event => setEdit({ ...edit, notes: event.target.value })} /></label>
                <button disabled={working} className={`${buttonClass} sm:col-span-2`} type="submit">Save changes</button>
              </form>}
            </div>

            <div className="rounded-xl border bg-card p-4"><h2 className="font-semibold">Items</h2><div className="mt-3 grid gap-3">{order.items.map(item => <article key={item.id} className="rounded-lg border p-3"><div className="flex justify-between gap-3"><strong>{item.quantity} × {item.productName}</strong><span>{money(item.lineTotal)}</span></div>
              {item.options.length > 0 && <p className="mt-1 text-sm text-muted-foreground">{item.options.map(option => `${option.groupName}: ${option.valueName}`).join(" · ")}</p>}
              {item.addOns.length > 0 && <p className="text-sm text-muted-foreground">Add-ons: {item.addOns.map(addOn => addOn.name).join(", ")}</p>}
              {item.messageOnCake && <p className="mt-2 text-sm">Cake message: “{item.messageOnCake}”</p>}{item.designNotes && <p className="text-sm text-muted-foreground">Design: {item.designNotes}</p>}
            </article>)}</div></div>

            <div className="rounded-xl border bg-card p-4"><h2 className="font-semibold">Status timeline</h2><ol className="mt-4 grid gap-3">{order.timeline.map((entry, index) => <li key={`${entry.changedAtUtc}-${index}`} className="relative border-l pl-4"><span className="absolute -left-1 top-1 h-2 w-2 rounded-full bg-primary"/><p className="font-medium">{readable(entry.newStatus)}</p><p className="text-xs text-muted-foreground">{new Date(entry.changedAtUtc).toLocaleString()} · {entry.actorType}</p>{entry.reason && <p className="text-sm text-muted-foreground">{entry.reason}</p>}</li>)}</ol></div>

            <div className="rounded-xl border bg-card p-4"><h2 className="font-semibold">Notes</h2><div className="mt-3 grid gap-2">{order.orderNotes.map(item => <article key={item.id} className="rounded-md bg-muted/40 p-3"><p className="whitespace-pre-wrap text-sm">{item.body}</p><p className="mt-1 text-xs text-muted-foreground">{item.isCustomerVisible ? "Visible to customer" : "Internal"} · {new Date(item.createdAt).toLocaleString()}</p></article>)}{!order.orderNotes.length && <p className="text-sm text-muted-foreground">No notes yet.</p>}</div>
              {canManage && <form onSubmit={submitNote} className="mt-3 grid gap-2"><label className="sr-only" htmlFor="order-note">Add a note</label><textarea id="order-note" className={inputClass} rows={2} value={note} onChange={event => setNote(event.target.value)} placeholder="Add context for the next shift"/><label className="flex items-center gap-2 text-sm"><input type="checkbox" checked={customerVisible} onChange={event => setCustomerVisible(event.target.checked)} />Customer-visible note</label><button disabled={working || !note.trim()} className={secondaryButtonClass} type="submit">Add note</button></form>}
            </div>

            <div className="rounded-xl border bg-card p-4"><h2 className="font-semibold">Attachments</h2><div className="mt-3 grid gap-2">{order.attachments.map(item => <a key={item.id} href={item.url} target="_blank" rel="noreferrer" className="flex items-center justify-between rounded-md border p-3 text-sm hover:bg-accent"><span>{item.fileName ?? item.url}</span><span className="text-xs text-muted-foreground">{item.kind}</span></a>)}{!order.attachments.length && <p className="text-sm text-muted-foreground">No attachments.</p>}</div>
              {canManage && <form onSubmit={submitAttachment} className="mt-3 grid gap-2 sm:grid-cols-[1fr_1fr_auto]"><label className="sr-only" htmlFor="attachment-url">Attachment URL</label><input id="attachment-url" className={inputClass} value={attachmentUrl} onChange={event => setAttachmentUrl(event.target.value)} placeholder="/uploads/tenants/..."/><label className="sr-only" htmlFor="attachment-name">File name</label><input id="attachment-name" className={inputClass} value={attachmentName} onChange={event => setAttachmentName(event.target.value)} placeholder="File name"/><button className={secondaryButtonClass} type="submit">Add link</button></form>}
            </div>
          </section>

          <aside className="grid content-start gap-4">
            <div className="rounded-xl border bg-card p-4"><h2 className="font-semibold">Payment summary</h2><dl className="mt-3 grid gap-2 text-sm"><Metric label="Subtotal" value={money(order.subtotal)} /><Metric label="Delivery" value={money(order.deliveryFee)} /><Metric label="Tax" value={money(order.taxTotal)} /><Metric label="Total" value={money(order.grandTotal)} strong /><Metric label="Paid" value={money(order.amountPaid)} /><Metric label="Balance due" value={money(order.balanceDue)} strong /></dl><p className="mt-2 text-xs text-muted-foreground">{readable(order.paymentStatus)}</p>
              <div className="mt-4 grid gap-2">{order.payments.map(payment => <div key={payment.id} className="rounded-md border p-3 text-sm"><div className="flex justify-between gap-2"><strong>{readable(payment.method)}</strong><span>{money(payment.amount)}</span></div><p className="text-xs text-muted-foreground">{payment.reference} · {readable(payment.status)}</p><p className="text-xs text-muted-foreground">{new Date(payment.initiatedAtUtc).toLocaleString()}</p></div>)}{!order.payments.length && <p className="text-sm text-muted-foreground">No payment attempts.</p>}</div>
            </div>

            {canReassign && <div className="rounded-xl border bg-card p-4"><h2 className="font-semibold">Branch</h2><p className="mt-1 text-sm text-muted-foreground">Current: {branches.find(branch => branch.id === order.branchId)?.name ?? "Assigned branch"}</p><label className={`${labelClass} mt-3`}>Reassign to<select className={inputClass} value={newBranchId} onChange={event => setNewBranchId(event.target.value)}>{branches.map(branch => <option key={branch.id} value={branch.id}>{branch.name}</option>)}</select></label><label className={`${labelClass} mt-3`}>Reason<input className={inputClass} value={reassignReason} onChange={event => setReassignReason(event.target.value)} /></label><button disabled={working || !reassignReason.trim() || newBranchId === order.branchId} className={`${secondaryButtonClass} mt-3`} onClick={() => void action(() => adminApi.reassignOrderBranch(orderId, { branchId: newBranchId, reason: reassignReason }), "Branch reassigned.")}>Reassign branch</button></div>}

            {canTransition && statusOptions.length > 0 && <div className="rounded-xl border bg-card p-4"><h2 className="font-semibold">Update status</h2><label className={`${labelClass} mt-3`}>Next status<select className={inputClass} value={targetStatus} onChange={event => setTargetStatus(event.target.value)}>{statusOptions.filter(status => status !== "OutForDelivery" || order.fulfilmentType === "delivery").filter(status => status !== "Collected" || order.fulfilmentType === "pickup").map(status => <option key={status} value={status}>{readable(status)}</option>)}</select></label><label className={`${labelClass} mt-3`}>Reason<input className={inputClass} value={reason} onChange={event => setReason(event.target.value)} /></label><button disabled={working || !targetStatus || !reason.trim()} className={`${buttonClass} mt-3`} onClick={() => void action(() => adminApi.transitionOrder(orderId, targetStatus, { reason }), `Status changed to ${readable(targetStatus)}.`)}>Save status</button></div>}

            {canManage && !terminal.has(order.status) && <div className="rounded-xl border border-destructive/20 bg-card p-4"><h2 className="font-semibold">Cancel order</h2><p className="mt-1 text-sm text-muted-foreground">Cancellation records the reason and creates any required refund record.</p><label className={`${labelClass} mt-3`}>Reason<textarea className={inputClass} rows={2} value={cancelReason} onChange={event => setCancelReason(event.target.value)} /></label><button disabled={working || !cancelReason.trim()} className="mt-3 inline-flex rounded-md bg-destructive px-4 py-2 text-sm font-medium text-white disabled:opacity-50" onClick={() => { if (window.confirm("Cancel this order?")) void action(() => adminApi.cancelOrder(orderId, { reason: cancelReason }), "Order cancelled."); }}>Cancel order</button></div>}
          </aside>
        </div>
      </>}
    </DataState>
  </section>;
}

function Metric({ label, value, strong = false }: { label: string; value: string; strong?: boolean }) {
  return <div className="flex justify-between gap-3"><dt className={strong ? "font-semibold" : "text-muted-foreground"}>{label}</dt><dd className={strong ? "font-semibold" : ""}>{value}</dd></div>;
}
