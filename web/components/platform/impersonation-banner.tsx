"use client";

import { useEffect, useState } from "react";
import { platformApi } from "@/lib/api/platform";

type Session = { impersonating?: boolean; impersonatedUserId?: string | null; impersonationSessionId?: string | null };

export function ImpersonationBanner() {
  const [session, setSession] = useState<Session | null>(null);
  useEffect(() => { fetch("/api/auth/admin/session", { cache: "no-store" }).then(response => response.json() as Promise<Session>).then(setSession).catch(() => undefined); }, []);
  if (!session?.impersonating || !session.impersonationSessionId) return null;
  async function end() { await platformApi.endImpersonation(session!.impersonationSessionId!); window.location.reload(); }
  return <div className="sticky top-0 z-50 flex items-center justify-between gap-4 bg-amber-100 px-4 py-3 text-sm text-amber-950 shadow-sm"><span><strong>You are impersonating a tenant admin.</strong> All actions are audited.</span><button onClick={end} className="rounded-lg border border-amber-900/30 px-3 py-2 font-semibold hover:bg-amber-200">End session</button></div>;
}
