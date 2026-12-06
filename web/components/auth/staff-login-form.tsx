"use client";

import { useEffect, useState, type FormEvent } from "react";
import { useSearchParams } from "next/navigation";
import { postStaffLogin } from "@/lib/api/client";
import { Button } from "@/components/ui/button";

export function StaffLoginForm({ successPath = "/admin" }: { successPath?: string }) {
  const [error, setError] = useState("");
  const [pending, setPending] = useState(false);
  const [ready, setReady] = useState(false);
  const search = useSearchParams();
  useEffect(() => {
    const frame = window.requestAnimationFrame(() => setReady(true));
    return () => window.cancelAnimationFrame(frame);
  }, []);
  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault(); setError(""); setPending(true);
    const form = new FormData(event.currentTarget);
    try {
      const response = await postStaffLogin({ email: String(form.get("email")), password: String(form.get("password")) });
      if (!response.ok) { setError("Check your email and password and try again."); return; }
      const returnTo = search.get("returnTo");
      const isLocalPath = returnTo?.startsWith("/") && !returnTo.startsWith("//");
      const isAllowedPath = successPath === "/platform"
        ? returnTo === "/platform" || returnTo?.startsWith("/platform/")
        : true;
      window.location.assign(isLocalPath && isAllowedPath ? returnTo : successPath);
    } catch {
      setError("Sign-in is temporarily unavailable. Please try again.");
    } finally {
      setPending(false);
    }
  }
  return <form method="post" onSubmit={submit} className="space-y-4">
    <label className="block space-y-1 text-sm">Work email<input required type="email" name="email" autoComplete="username" className="h-11 w-full rounded-md border bg-background px-3" /></label>
    <label className="block space-y-1 text-sm">Password<input required type="password" name="password" autoComplete="current-password" className="h-11 w-full rounded-md border bg-background px-3" /></label>
    {error && <p role="alert" className="text-sm text-destructive">{error}</p>}
    <Button className="w-full" disabled={!ready || pending}>{pending ? "Signing in…" : "Sign in"}</Button>
  </form>;
}
