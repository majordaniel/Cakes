"use client";

export function DataState({ loading, error, empty, emptyTitle = "Nothing here yet", children }: {
  loading: boolean; error: string | null; empty: boolean; emptyTitle?: string; children?: React.ReactNode;
}) {
  if (loading) return <div className="animate-pulse rounded-xl border bg-card p-6 text-sm text-muted-foreground" role="status">Loading…</div>;
  if (error) return <div className="rounded-xl border border-destructive/30 bg-destructive/5 p-5 text-sm text-destructive" role="alert"><strong>Could not load this section.</strong><p className="mt-1">{error}</p></div>;
  if (empty) return <div className="rounded-xl border border-dashed bg-card p-8 text-center"><h3 className="font-medium">{emptyTitle}</h3><p className="mt-1 text-sm text-muted-foreground">Add an item to get started.</p></div>;
  return <>{children}</>;
}

export function Notice({ message, kind = "error" }: { message: string; kind?: "error" | "success" }) {
  return <p role="status" className={`rounded-md px-3 py-2 text-sm ${kind === "error" ? "bg-destructive/10 text-destructive" : "bg-emerald-50 text-emerald-800"}`}>{message}</p>;
}

export const inputClass = "w-full rounded-md border bg-background px-3 py-2 text-sm outline-none focus:ring-2 focus:ring-ring";
export const labelClass = "grid gap-1.5 text-sm font-medium";
export const buttonClass = "inline-flex items-center justify-center rounded-md bg-primary px-4 py-2 text-sm font-medium text-primary-foreground hover:opacity-90 disabled:opacity-50";
export const secondaryButtonClass = "inline-flex items-center justify-center rounded-md border bg-background px-3 py-2 text-sm font-medium hover:bg-accent disabled:opacity-50";
