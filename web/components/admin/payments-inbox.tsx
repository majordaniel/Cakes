"use client";

import Link from "next/link";
import Image from "next/image";
import { useCallback, useEffect, useState } from "react";
import { adminApi, ApiError } from "@/lib/api/admin";
import type { PaymentResponse } from "@/lib/api/admin-types";
import { DataState, Notice, buttonClass, inputClass, secondaryButtonClass } from "@/components/admin/data-state";

const money = (value: number) => new Intl.NumberFormat("en-NG", { style: "currency", currency: "NGN", maximumFractionDigits: 0 }).format(value);

export function PaymentsInbox({ canConfirm }: { canConfirm: boolean }) {
  const [payments, setPayments] = useState<PaymentResponse[]>([]); const [loading, setLoading] = useState(true); const [error, setError] = useState<string | null>(null);
  const [busyId, setBusyId] = useState<string | null>(null); const [notes, setNotes] = useState<Record<string, string>>({}); const [notice, setNotice] = useState<{ text: string; kind: "success" | "error" } | null>(null);
  const load = useCallback(async () => { setLoading(true); setError(null); try { const result = await adminApi.pendingBankTransfers(); setPayments(result.items ?? []); } catch (cause) { setError(cause instanceof ApiError ? cause.message : "Could not load pending transfers."); } finally { setLoading(false); } }, []);
  useEffect(() => { const timer = setTimeout(() => void load(), 0); return () => clearTimeout(timer); }, [load]);
  const review = async (payment: PaymentResponse, approve: boolean) => { setBusyId(payment.id); setNotice(null); try { const note = notes[payment.id]?.trim() || null; if (!approve && !note) { setNotice({ text: "Add a reason before rejecting a transfer.", kind: "error" }); return; } if (approve) await adminApi.confirmBankTransfer(payment.id, { note }); else await adminApi.rejectBankTransfer(payment.id, { note }); setNotice({ text: approve ? "Transfer confirmed." : "Transfer rejected.", kind: "success" }); await load(); } catch (cause) { setNotice({ text: cause instanceof Error ? cause.message : "Payment review failed.", kind: "error" }); } finally { setBusyId(null); } };
  return <section className="grid gap-5"><header className="flex flex-wrap items-end justify-between gap-3"><div><p className="text-sm text-muted-foreground">Manual payment review</p><h1 className="text-2xl font-semibold">Payments inbox</h1></div><button type="button" className={secondaryButtonClass} onClick={() => void load()}>Refresh</button></header>
    {notice && <Notice message={notice.text} kind={notice.kind} />}
    <DataState loading={loading} error={error} empty={!loading && !error && payments.length === 0} emptyTitle="No bank transfers awaiting review">
      <div className="grid gap-3">{payments.map(payment => <article key={payment.id} className="grid gap-4 rounded-xl border bg-card p-4 md:grid-cols-[1fr_15rem]"><div className="grid content-start gap-2"><div className="flex flex-wrap items-center justify-between gap-2"><h2 className="font-semibold">{money(payment.amount)} · {payment.currency}</h2><span className="rounded-full bg-amber-100 px-2 py-1 text-xs font-medium text-amber-900">{payment.status}</span></div><p className="text-sm text-muted-foreground">{payment.method} · {payment.reference || "No reference"} · {new Date(payment.initiatedAtUtc).toLocaleString()}</p>{payment.orderId && <Link className="w-fit text-sm text-primary underline" href={`/admin/orders/${payment.orderId}`}>Open order</Link>}{payment.proofUrl ? <a href={payment.proofUrl} target="_blank" rel="noreferrer" className="mt-1 block w-fit"><Image unoptimized width={480} height={320} src={payment.proofUrl} alt="Bank transfer proof" className="max-h-72 max-w-full rounded-lg border object-contain" /><span className="text-xs text-muted-foreground">Open proof image</span></a> : <p className="text-sm text-muted-foreground">No proof image attached.</p>}</div>
        <div className="grid content-start gap-2"><label className="grid gap-1 text-sm font-medium">Review note<textarea className={inputClass} rows={3} value={notes[payment.id] ?? ""} onChange={event => setNotes(current => ({ ...current, [payment.id]: event.target.value }))} placeholder="Required when rejecting" /></label><div className="grid grid-cols-2 gap-2"><button type="button" disabled={!canConfirm || busyId === payment.id} className={buttonClass} onClick={() => void review(payment, true)}>{busyId === payment.id ? "Saving…" : "Confirm"}</button><button type="button" disabled={!canConfirm || busyId === payment.id || !notes[payment.id]?.trim()} className="inline-flex items-center justify-center rounded-md border border-destructive px-3 py-2 text-sm text-destructive disabled:opacity-50" onClick={() => void review(payment, false)}>Reject</button></div>{!canConfirm && <p className="text-xs text-muted-foreground">You can view transfers but need payments.confirm to review them.</p>}</div>
      </article>)}</div>
    </DataState>
  </section>;
}
