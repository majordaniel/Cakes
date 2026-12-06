"use client";

import { useState, type FormEvent } from "react";
import { postCustomerLogin, postCustomerRegister } from "@/lib/api/client";

type Mode = "login" | "register";

export function CheckoutAuthGate({ returnTo, onAuthenticated }: { returnTo: string; onAuthenticated: () => Promise<void> }) {
  const [mode, setMode] = useState<Mode>("login");
  const [useOtp, setUseOtp] = useState(false);
  const [otpSent, setOtpSent] = useState(false);
  const [devCode, setDevCode] = useState("");
  const [error, setError] = useState("");
  const [pending, setPending] = useState(false);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault(); setPending(true); setError("");
    const returnUrl = new URL(window.location.href);
    returnUrl.searchParams.set("returnTo", returnTo);
    window.history.replaceState(null, "", `${returnUrl.pathname}${returnUrl.search}`);
    const form = new FormData(event.currentTarget);
    const identifier = String(form.get("identifier") ?? "").trim();
    if (mode === "login" && useOtp && !otpSent) {
      try {
        const response = await fetch("/api/auth/customer/otp", { method: "POST", headers: { "content-type": "application/json" },
          body: JSON.stringify({ identifier, purpose: "login" }) });
        const payload = await response.json() as { message?: string; developmentCode?: string };
        if (!response.ok) throw new Error(payload.message ?? "A sign-in code could not be sent.");
        setOtpSent(true); setDevCode(payload.developmentCode ?? "");
      } catch (reason) { setError(reason instanceof Error ? reason.message : "A sign-in code could not be sent."); }
      finally { setPending(false); }
      return;
    }
    const response = mode === "login"
      ? await postCustomerLogin({ identifier, password: useOtp ? null : String(form.get("password") ?? ""), otpCode: useOtp ? String(form.get("otpCode") ?? "") : null })
      : await postCustomerRegister({ email: String(form.get("email") ?? "").trim() || null, phone: String(form.get("phone") ?? "").trim() || null,
          password: String(form.get("password") ?? ""), fullName: String(form.get("fullName") ?? "").trim(), marketingConsent: false });
    setPending(false);
    if (!response.ok) { setError(mode === "login" ? "We couldn’t sign you in. Check your details or try the other sign-in method." : "We couldn’t create your account. Check the details or sign in if you already have an account."); return; }
    try { await onAuthenticated(); }
    catch (reason) { setError(reason instanceof Error ? reason.message : `Your account is signed in, but the cart needs attention. Return target: ${returnTo}`); }
  }

  return <section className="space-y-4 rounded-2xl border border-primary/20 bg-card p-5" aria-labelledby="checkout-auth-heading">
    <div><p className="text-xs font-semibold uppercase tracking-wider text-primary">Your cart is saved</p><h2 id="checkout-auth-heading" className="mt-1 text-xl font-semibold">Sign in or create an account to complete your order</h2><p className="mt-1 text-sm text-muted-foreground">Your selected cakes and checkout step will be kept while you sign in.</p></div>
    <div className="grid grid-cols-2 gap-2"><button type="button" onClick={() => { setMode("login"); setError(""); }} aria-pressed={mode === "login"} className={`min-h-10 rounded-md border text-sm font-medium ${mode === "login" ? "border-primary bg-primary/5 text-primary" : ""}`}>Sign in</button><button type="button" onClick={() => { setMode("register"); setError(""); }} aria-pressed={mode === "register"} className={`min-h-10 rounded-md border text-sm font-medium ${mode === "register" ? "border-primary bg-primary/5 text-primary" : ""}`}>Create account</button></div>
    <form onSubmit={submit} className="space-y-3">
      {mode === "login" ? <>
        <label className="block space-y-1 text-sm">Email or phone<input name="identifier" required autoComplete="username" className="h-11 w-full rounded-md border bg-background px-3" /></label>
        <div className="flex items-center justify-between text-xs"><button type="button" onClick={() => { setUseOtp(value => !value); setOtpSent(false); setError(""); }} className="text-primary underline">{useOtp ? "Use password instead" : "Sign in with a one-time code"}</button>{otpSent && <span role="status">Code sent</span>}</div>
        {useOtp ? otpSent && <label className="block space-y-1 text-sm">One-time code<input name="otpCode" required autoComplete="one-time-code" defaultValue={devCode} className="h-11 w-full rounded-md border bg-background px-3" /></label>
          : <label className="block space-y-1 text-sm">Password<input name="password" required type="password" autoComplete="current-password" className="h-11 w-full rounded-md border bg-background px-3" /></label>}
      </> : <>
        <label className="block space-y-1 text-sm">Full name<input name="fullName" required autoComplete="name" className="h-11 w-full rounded-md border bg-background px-3" /></label>
        <label className="block space-y-1 text-sm">Email<input name="email" type="email" autoComplete="email" className="h-11 w-full rounded-md border bg-background px-3" /></label>
        <label className="block space-y-1 text-sm">Phone<input name="phone" type="tel" autoComplete="tel" className="h-11 w-full rounded-md border bg-background px-3" /></label>
        <label className="block space-y-1 text-sm">Password<input name="password" required minLength={12} type="password" autoComplete="new-password" className="h-11 w-full rounded-md border bg-background px-3" /></label>
      </>}
      {error && <p role="alert" className="text-sm text-destructive">{error}</p>}
      <button disabled={pending} className="min-h-11 w-full rounded-md bg-primary px-4 text-sm font-semibold text-primary-foreground disabled:opacity-60">{pending ? "Please wait…" : mode === "register" ? "Create account and continue" : useOtp && !otpSent ? "Send sign-in code" : "Sign in and continue"}</button>
    </form>
  </section>;
}
