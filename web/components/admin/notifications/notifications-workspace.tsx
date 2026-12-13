"use client";

import { useEffect, useState } from "react";
import { adminApi, type NotificationChannelFlags, type NotificationLog, type NotificationTemplate, type StaffNotificationPreferences } from "@/lib/api/admin";

const box = "rounded-2xl border border-border bg-card p-5 shadow-sm";
const input = "min-h-11 w-full rounded-xl border border-border bg-background px-3 py-2 text-sm";
const button = "inline-flex min-h-11 items-center justify-center rounded-xl bg-primary px-4 py-2 text-sm font-semibold text-primary-foreground disabled:opacity-50";
const samples = { name: "Alex Customer", tenantName: "CakeShop", orderNumber: "XYZ-000123", amount: "₦25,000.00", status: "Confirmed", message: "Your order has been updated", note: "", orderUrl: "https://xyz.localhost/account/orders/demo", date: "2026-12-20", occasion: "Birthday", ingredient: "Vanilla", branch: "Central", quantity: "2" };

export function NotificationsWorkspace() {
  const [tab, setTab] = useState<"templates" | "logs" | "preferences">("templates");
  const [templates, setTemplates] = useState<NotificationTemplate[]>([]);
  const [logs, setLogs] = useState<NotificationLog[]>([]);
  const [flags, setFlags] = useState<NotificationChannelFlags>({ smsEnabled: false, whatsAppEnabled: false });
  const [staffPrefs, setStaffPrefs] = useState<StaffNotificationPreferences>({ emailEnabled: true, smsEnabled: false, whatsAppEnabled: false, inAppEnabled: true });
  const [selectedId, setSelectedId] = useState("");
  const [draft, setDraft] = useState({ eventKey: "", channel: "Email", subjectTemplate: "", bodyTemplate: "", isActive: true });
  const [recipient, setRecipient] = useState("");
  const [preview, setPreview] = useState<{ subject: string; body: string } | null>(null);
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");

  async function load() {
    setLoading(true); setError("");
    try { const [t, l, f, p] = await Promise.all([adminApi.notificationTemplates(), adminApi.notificationLogs(), adminApi.notificationChannels(), adminApi.staffNotificationPreferences()]); setTemplates(t); setLogs(l.items); setFlags(f); setStaffPrefs(p); }
    catch (e) { setError(e instanceof Error ? e.message : "Could not load notifications."); }
    finally { setLoading(false); }
  }
  useEffect(() => { const timer = window.setTimeout(() => { void load(); }, 0); return () => window.clearTimeout(timer); }, []);
  function choose(template: NotificationTemplate) { setSelectedId(template.id); setDraft({ eventKey: template.eventKey, channel: template.channel, subjectTemplate: template.subjectTemplate, bodyTemplate: template.bodyTemplate, isActive: template.isActive }); setPreview(null); }
  async function saveTemplate() {
    setBusy(true); setNotice(""); setError("");
    try { const saved = await adminApi.saveNotificationTemplate(selectedId || null, draft); setSelectedId(saved.id); setNotice("Template saved."); await load(); }
    catch (e) { setError(e instanceof Error ? e.message : "Could not save template."); }
    finally { setBusy(false); }
  }
  async function renderPreview() {
    setError(""); try { setPreview(await adminApi.previewNotification({ subjectTemplate: draft.subjectTemplate, bodyTemplate: draft.bodyTemplate, values: samples })); }
    catch (e) { setError(e instanceof Error ? e.message : "Preview failed. Check placeholder names."); }
  }
  async function testSend() {
    if (!selectedId || !recipient.trim()) { setError("Save the template and enter a test recipient first."); return; }
    setBusy(true); setError(""); try { await adminApi.testNotification({ templateId: selectedId, recipient, recipientName: "Notification test", values: samples }); setNotice("Test message queued. Check the delivery log for its result."); await load(); }
    catch (e) { setError(e instanceof Error ? e.message : "Could not queue test message."); } finally { setBusy(false); }
  }
  async function retry(id: string) { try { await adminApi.retryNotification(id); setNotice("Retry queued."); await load(); } catch (e) { setError(e instanceof Error ? e.message : "Retry failed."); } }
  async function saveFlags() { try { await adminApi.saveNotificationChannels(flags); setNotice("Tenant channel settings saved."); } catch (e) { setError(e instanceof Error ? e.message : "Could not save channel settings."); } }
  async function savePreferences() { try { const next = { ...staffPrefs, inAppEnabled: true }; if (!next.emailEnabled && !next.smsEnabled && !next.whatsAppEnabled) next.emailEnabled = true; setStaffPrefs(next); await adminApi.saveStaffNotificationPreferences(next); setNotice("Your notification preferences are saved. At least one required channel remains enabled."); } catch (e) { setError(e instanceof Error ? e.message : "Could not save preferences."); } }

  return <div className="space-y-6">
    <header><p className="text-sm font-semibold uppercase tracking-wider text-primary">Communications</p><h1 className="mt-2 text-3xl font-semibold">Notifications</h1><p className="mt-2 text-sm text-muted-foreground">Manage tenant channels, message templates, staff preferences and delivery retries.</p></header>
    {error && <div role="alert" className="rounded-xl border border-destructive/40 bg-destructive/5 p-3 text-sm">{error}</div>}{notice && <div role="status" className="rounded-xl border border-primary/30 bg-secondary p-3 text-sm">{notice}</div>}
    <nav className="flex flex-wrap gap-2" aria-label="Notification sections">{([["templates", "Templates"], ["logs", "Delivery log"], ["preferences", "Channels & preferences"]] as const).map(([key, title]) => <button key={key} className={`${button} ${tab === key ? "" : "border border-border bg-card text-foreground"}`} onClick={() => setTab(key)}>{title}</button>)}</nav>
    {loading ? <div role="status" className={box}>Loading notification settings…</div> : tab === "templates" ? <div className="grid gap-5 xl:grid-cols-[minmax(16rem,0.8fr)_minmax(0,1.5fr)]">
      <section className={`${box} space-y-3`}><div className="flex items-center justify-between"><h2 className="font-semibold">Event templates by channel</h2><button className="text-sm font-semibold text-primary underline" onClick={() => { setSelectedId(""); setDraft({ eventKey: "", channel: "Email", subjectTemplate: "", bodyTemplate: "", isActive: true }); }}>New</button></div>
        {templates.length === 0 ? <p className="text-sm text-muted-foreground">No templates yet. Create one to start.</p> : <ul className="max-h-[34rem] space-y-1 overflow-y-auto">{templates.map(t => <li key={t.id}><button onClick={() => choose(t)} className={`w-full rounded-xl p-3 text-left hover:bg-secondary ${selectedId === t.id ? "bg-secondary" : ""}`}><span className="block font-medium">{t.eventKey}</span><span className="text-xs text-muted-foreground">{t.channel} · {t.isActive ? "Active" : "Disabled"}</span></button></li>)}</ul>}
      </section>
      <section className={`${box} space-y-4`}><h2 className="font-semibold">{selectedId ? "Edit template" : "Create template"}</h2><div className="grid gap-3 sm:grid-cols-2"><label className="space-y-1 text-sm">Event key<input className={input} value={draft.eventKey} onChange={e => setDraft({ ...draft, eventKey: e.target.value })} placeholder="order-confirmed" /></label><label className="space-y-1 text-sm">Channel<select className={input} value={draft.channel} onChange={e => setDraft({ ...draft, channel: e.target.value })}><option>Email</option><option>Sms</option><option>WhatsApp</option></select></label></div><label className="block space-y-1 text-sm">Subject template<input className={input} value={draft.subjectTemplate} onChange={e => setDraft({ ...draft, subjectTemplate: e.target.value })} /></label><label className="block space-y-1 text-sm">Body template<textarea className={`${input} min-h-40`} value={draft.bodyTemplate} onChange={e => setDraft({ ...draft, bodyTemplate: e.target.value })} /></label><p className="text-xs text-muted-foreground">Available sample placeholders: {Object.keys(samples).map(x => `{{${x}}}`).join(", ")}</p><label className="flex items-center gap-2 text-sm"><input type="checkbox" checked={draft.isActive} onChange={e => setDraft({ ...draft, isActive: e.target.checked })} />Active</label><div className="flex flex-wrap gap-2"><button className={button} disabled={busy} onClick={() => void saveTemplate()}>Save template</button><button className={`${button} border border-border bg-card text-foreground`} onClick={() => void renderPreview()}>Preview</button><input className={`${input} max-w-xs`} value={recipient} onChange={e => setRecipient(e.target.value)} placeholder="Test email or phone" /><button className={`${button} border border-border bg-card text-foreground`} disabled={busy} onClick={() => void testSend()}>Test send</button></div>{preview && <div className="rounded-xl bg-secondary p-4"><h3 className="font-semibold">{preview.subject}</h3><pre className="mt-2 whitespace-pre-wrap text-sm">{preview.body}</pre></div>}</section>
        </div> : tab === "logs" ? <section className={`${box} overflow-x-auto`}><div className="mb-4 flex flex-wrap items-center justify-between gap-3"><h2 className="font-semibold">Recent deliveries</h2><button className="text-sm text-primary underline" onClick={() => void load()}>Refresh</button></div>{logs.length === 0 ? <p className="py-8 text-center text-sm text-muted-foreground">No deliveries yet.</p> : <table className="w-full min-w-[760px] text-left text-sm"><thead><tr className="border-b border-border text-muted-foreground"><th className="p-2">Event / recipient</th><th className="p-2">Channel</th><th className="p-2">Status</th><th className="p-2">Attempts</th><th className="p-2">Failure reason</th><th className="p-2">Action</th></tr></thead><tbody>{logs.map(log => <tr key={log.id} className="border-b border-border/70 align-top"><td className="p-2"><strong>{log.eventKey}</strong><span className="block text-xs text-muted-foreground">{log.recipient}</span></td><td className="p-2">{log.channel}</td><td className="p-2">{log.status}</td><td className="p-2">{log.attemptCount}/{log.maxAttempts}</td><td className="max-w-xs p-2 text-xs">{log.failureReason ?? log.lastError ?? "—"}</td><td className="p-2">{log.status === "Failed" && <button className="text-primary underline" onClick={() => void retry(log.id)}>Retry</button>}</td></tr>)}</tbody></table>}</section> : <div className="grid gap-5 lg:grid-cols-2"><section className={`${box} space-y-4`}><h2 className="font-semibold">Tenant channel availability</h2><p className="text-sm text-muted-foreground">Feature flags are scoped to this tenant. Sandbox/fake providers can be used in Development and tests.</p><label className="flex items-center gap-2"><input type="checkbox" checked={flags.smsEnabled} onChange={e => setFlags({ ...flags, smsEnabled: e.target.checked })} />Enable SMS</label><label className="flex items-center gap-2"><input type="checkbox" checked={flags.whatsAppEnabled} onChange={e => setFlags({ ...flags, whatsAppEnabled: e.target.checked })} />Enable WhatsApp</label><button className={button} onClick={() => void saveFlags()}>Save tenant channels</button></section><section className={`${box} space-y-4`}><h2 className="font-semibold">My staff channel preferences</h2><p className="text-sm text-muted-foreground">Required operational messages cannot be switched off. At least one delivery channel stays enabled.</p>{([["emailEnabled", "Email"], ["smsEnabled", "SMS"], ["whatsAppEnabled", "WhatsApp"]] as const).map(([key, label]) => <label key={key} className="flex items-center gap-2"><input type="checkbox" checked={staffPrefs[key]} disabled={(key === "smsEnabled" && !flags.smsEnabled) || (key === "whatsAppEnabled" && !flags.whatsAppEnabled)} onChange={e => setStaffPrefs({ ...staffPrefs, [key]: e.target.checked })} />{label}</label>)}<p className="text-xs text-muted-foreground">In-app alerts remain enabled for required messages.</p><button className={button} onClick={() => void savePreferences()}>Save my preferences</button></section></div>}
  </div>;
}
