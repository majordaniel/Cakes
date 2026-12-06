"use client";

import { useEffect, useState, type FormEvent } from "react";
import { useSearchParams } from "next/navigation";
import { postCustomerLogin, postCustomerRegister } from "@/lib/api/client";
import { Button } from "@/components/ui/button";

export function CustomerAuthForm({ mode }: { mode: "login" | "register" }) {
  const [error, setError] = useState(""); const [pending, setPending] = useState(false); const [ready, setReady] = useState(false);
  const search = useSearchParams();
  useEffect(() => {
    const frame = window.requestAnimationFrame(() => setReady(true));
    return () => window.cancelAnimationFrame(frame);
  }, []);
  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault(); setError(""); setPending(true);
    const form = new FormData(event.currentTarget);
    if (mode === "register" && !String(form.get("email") || "").trim() && !String(form.get("phone") || "").trim()) {
      setPending(false); setError("Enter an email address or phone number to create your account."); return;
    }
    const response = mode === "login"
      ? await postCustomerLogin({ identifier: String(form.get("identifier")), password: String(form.get("password")) })
      : await postCustomerRegister({ email: String(form.get("email")) || null, phone: String(form.get("phone")) || null, password: String(form.get("password")), fullName: String(form.get("fullName")), marketingConsent: form.get("marketingConsent") === "on" });
    setPending(false);
    if (!response.ok) { setError(mode === "login" ? "We couldn’t sign you in. Check your details or create an account." : "We couldn’t create your account. The email or phone may already be in use."); return; }
    const returnTo = search.get("returnTo");
    window.location.assign(returnTo?.startsWith("/") && !returnTo.startsWith("//") ? returnTo : "/account");
  }
  return <form method="post" onSubmit={submit} className="space-y-4">
    {mode === "register" && <label className="block space-y-1 text-sm">Full name<input required name="fullName" autoComplete="name" className="h-11 w-full rounded-md border bg-background px-3" /></label>}
    {mode === "login" ? <label className="block space-y-1 text-sm">Email or phone<input required name="identifier" autoComplete="username" className="h-11 w-full rounded-md border bg-background px-3" /></label> : <>
      <label className="block space-y-1 text-sm">Email<input type="email" name="email" autoComplete="email" className="h-11 w-full rounded-md border bg-background px-3" /></label>
      <label className="block space-y-1 text-sm">Phone<input type="tel" name="phone" autoComplete="tel" className="h-11 w-full rounded-md border bg-background px-3" /></label>
    </>}
    <label className="block space-y-1 text-sm">Password<input required minLength={mode === "register" ? 12 : undefined} type="password" name="password" autoComplete={mode === "login" ? "current-password" : "new-password"} className="h-11 w-full rounded-md border bg-background px-3" /></label>
    {mode === "register" && <label className="flex items-center gap-2 text-sm"><input type="checkbox" name="marketingConsent" />Send me occasional offers and cake news</label>}
    {error && <p role="alert" className="text-sm text-destructive">{error}</p>}
    <Button className="w-full" disabled={!ready || pending}>{pending ? "Please wait…" : mode === "login" ? "Sign in" : "Create account"}</Button>
  </form>;
}
