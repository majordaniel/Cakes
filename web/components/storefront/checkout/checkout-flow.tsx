"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import type { StoreBranchOption, StoreDeliveryQuote } from "@/lib/api/storefront";
import type { AvailableDay, BankInstructions, Cart, CartConflict, OrderCreated } from "@/lib/api/checkout";
import { StoreRequestError } from "@/lib/api/checkout";
import { storefrontClient } from "@/lib/api/storefront-client";
import { formatMoney } from "@/components/storefront/product-card";
import { CheckoutAuthGate } from "@/components/storefront/checkout/checkout-auth-gate";

type Step = "details" | "payment";
type Fulfilment = "pickup" | "delivery";
type PaymentMethod = "card" | "bank";

function idempotencyKey(prefix: string) {
  return `${prefix}-${crypto.randomUUID()}`;
}

function setCheckoutUrl(step: Step, withReturnTo = false) {
  const url = new URL(window.location.href);
  url.searchParams.set("step", step);
  if (withReturnTo) url.searchParams.set("returnTo", `/checkout?step=${step}`);
  else url.searchParams.delete("returnTo");
  window.history.replaceState(null, "", `${url.pathname}${url.search}`);
}

export function CheckoutFlow() {
  const router = useRouter();
  const [cart, setCart] = useState<Cart | null>(null);
  const [loading, setLoading] = useState(true);
  const [authenticated, setAuthenticated] = useState(false);
  const [step, setStep] = useState<Step>("details");
  const [conflict, setConflict] = useState<CartConflict | null>(null);
  const [branches, setBranches] = useState<StoreBranchOption[]>([]);
  const [deliveryQuote, setDeliveryQuote] = useState<StoreDeliveryQuote | null>(null);
  const [fulfilment, setFulfilment] = useState<Fulfilment>("pickup");
  const [branchId, setBranchId] = useState("");
  const [address, setAddress] = useState("");
  const [locality, setLocality] = useState("");
  const [days, setDays] = useState<AvailableDay[]>([]);
  const [requestedDate, setRequestedDate] = useState("");
  const [timeSlotId, setTimeSlotId] = useState("");
  const [notes, setNotes] = useState("");
  const [coupon, setCoupon] = useState("");
  const [order, setOrder] = useState<OrderCreated | null>(null);
  const [method, setMethod] = useState<PaymentMethod>("card");
  const [deposit, setDeposit] = useState(false);
  const [instructions, setInstructions] = useState<BankInstructions | null>(null);
  const [proof, setProof] = useState<File | null>(null);
  const [reference, setReference] = useState("");
  const [pending, setPending] = useState(false);
  const [error, setError] = useState("");
  const [notices, setNotices] = useState<string[]>([]);

  useEffect(() => {
    let active = true;
    async function load() {
      try {
        let value = await storefrontClient.getCart();
        if (!active) return;
        const query = new URLSearchParams(window.location.search);
        if (query.get("step") === "payment") setStep("payment");
        const savedOrder = sessionStorage.getItem("cakeshop-checkout-order");
        if (savedOrder) {
          try {
            const parsed = JSON.parse(savedOrder) as OrderCreated;
            if (query.get("orderId") === parsed.id || (query.get("step") === "payment" && !query.has("orderId"))) setOrder(parsed);
          } catch { sessionStorage.removeItem("cakeshop-checkout-order"); }
        }
        setCart(value); setFulfilment(value.fulfilmentType); setBranchId(value.branchId);
        setCoupon(value.couponCode ?? "");
        setAddress(value.deliveryAddress ?? ""); setNotices(value.notices.map(item => item.message));
        const session = await fetch("/api/auth/customer/session", { cache: "no-store" }).then(response => response.json()) as { authenticated?: boolean };
        if (!active) return;
        setAuthenticated(Boolean(session.authenticated));
        if (session.authenticated) {
          try { value = await storefrontClient.mergeCart(); }
          catch (reason) {
            if (reason instanceof StoreRequestError && reason.status === 409 && reason.payload && typeof reason.payload === "object") {
              setConflict(reason.payload as CartConflict);
              setLoading(false);
              return;
            }
          }
          if (!active) return;
          setCart(value); setNotices(value.notices.map(item => item.message));
        }
        await loadOptions(value, value.fulfilmentType, value.deliveryZoneId);
      } catch (reason) { if (active) setError(reason instanceof Error ? reason.message : "Checkout could not load your cart."); }
      finally { if (active) setLoading(false); }
    }
    void load();
    return () => { active = false; };
    // Initial cart/session load only; later updates use explicit handlers.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  async function loadOptions(currentCart: Cart, type: Fulfilment, zoneId?: string | null) {
    if (type === "delivery") {
      setBranches([]);
      if (!currentCart.deliveryAddress) return;
      const response = await storefrontClient.branchOptions({ fulfilmentType: type, productIds: currentCart.items.map(item => item.productId).join(","),
        zoneId: zoneId ?? undefined, address: currentCart.deliveryAddress });
      setBranches(response);
      if (response.some(branch => branch.id === currentCart.branchId)) {
        setBranchId(currentCart.branchId);
        await loadAvailability(currentCart, currentCart.branchId);
      }
      return;
    }
    const response = await storefrontClient.branchOptions({ fulfilmentType: type, productIds: currentCart.items.map(item => item.productId).join(",") });
    setBranches(response);
    const selected = response.some(branch => branch.id === currentCart.branchId) ? currentCart.branchId : response[0]?.id ?? "";
    setBranchId(selected);
    if (selected && selected !== currentCart.branchId) {
      const updated = await storefrontClient.updateCartContext({ branchId: selected, fulfilmentType: type, deliveryZoneId: null, deliveryAddress: null });
      setCart(updated); setNotices(updated.notices.map(notice => notice.message));
      await loadAvailability(updated, selected);
    } else if (selected) await loadAvailability(currentCart, selected);
  }

  async function loadAvailability(currentCart: Cart, selectedBranchId: string) {
    const result = await storefrontClient.availability({ branchId: selectedBranchId,
      productIds: currentCart.items.map(item => item.productId), optionValueIds: [...new Set(currentCart.items.flatMap(item => item.optionValueIds))] });
    setDays(result.dates);
    const firstDay = result.dates.find(day => day.timeSlots.length > 0);
    setRequestedDate(previous => previous && result.dates.some(day => day.date === previous && day.timeSlots.length > 0) ? previous : firstDay?.date ?? "");
    const slot = firstDay?.timeSlots[0]?.id ?? "";
    setTimeSlotId(previous => firstDay?.timeSlots.some(item => item.id === previous) ? previous : slot);
  }

  async function onAuthenticated() {
    setError(""); setCheckoutUrl(step, true);
    try {
      const merged = await storefrontClient.mergeCart();
      setAuthenticated(true); setConflict(null); setCart(merged); setNotices(merged.notices.map(item => item.message));
      setCheckoutUrl(step);
      await loadOptions(merged, merged.fulfilmentType, merged.deliveryZoneId);
    } catch (reason) {
      if (reason instanceof StoreRequestError && reason.status === 409 && reason.payload && typeof reason.payload === "object") {
        setAuthenticated(true); setConflict(reason.payload as CartConflict); setCheckoutUrl(step); return;
      }
      throw reason;
    }
  }

  async function chooseMerge(keep: "visitor" | "customer") {
    setPending(true); setError("");
    try {
      const merged = await storefrontClient.mergeCart(keep);
      setConflict(null); setCart(merged); setNotices(merged.notices.map(item => item.message));
      await loadOptions(merged, merged.fulfilmentType, merged.deliveryZoneId);
    } catch (reason) { setError(reason instanceof Error ? reason.message : "The carts could not be combined."); }
    finally { setPending(false); }
  }

  async function checkDelivery() {
    if (!cart) return;
    setPending(true); setError("");
    try {
      const quote = await storefrontClient.quoteDelivery({ address: address.trim(), locality: locality.trim(),
        zoneId: cart.deliveryZoneId ?? null, productIds: cart.items.map(item => item.productId), subtotal: cart.subtotal });
      setDeliveryQuote(quote); setBranches(quote.eligibleBranches);
      if (!quote.eligibleBranches.length) { setBranchId(""); setError("No branch can deliver every item to that area."); return; }
      const nextBranch = quote.eligibleBranches.some(branch => branch.id === branchId) ? branchId : quote.eligibleBranches[0].id;
      const updated = await storefrontClient.updateCartContext({ branchId: nextBranch, fulfilmentType: "delivery", deliveryZoneId: quote.zoneId,
        deliveryAddress: `${address.trim()}, ${locality.trim()}` });
      setCart(updated); setBranchId(nextBranch); setNotices(updated.notices.map(item => item.message));
      await loadAvailability(updated, nextBranch);
    } catch (reason) { setError(reason instanceof Error ? reason.message : "Delivery could not be checked."); }
    finally { setPending(false); }
  }

  async function changeFulfilment(next: Fulfilment) {
    if (!cart) return;
    setFulfilment(next); setDeliveryQuote(null); setBranches([]); setError(""); setDays([]); setTimeSlotId(""); setRequestedDate("");
    if (next === "pickup") {
      setPending(true);
      try {
        const options = await storefrontClient.branchOptions({ fulfilmentType: next, productIds: cart.items.map(item => item.productId).join(",") });
        setBranches(options);
        if (options.length) {
          const selected = options.some(branch => branch.id === cart.branchId) ? cart.branchId : options[0].id;
          const updated = await storefrontClient.updateCartContext({ branchId: selected, fulfilmentType: "pickup", deliveryZoneId: null, deliveryAddress: null });
          setCart(updated); setBranchId(selected); setNotices(updated.notices.map(item => item.message)); await loadAvailability(updated, selected);
        }
      } catch (reason) { setError(reason instanceof Error ? reason.message : "Pickup branches could not be loaded."); }
      finally { setPending(false); }
    }
  }

  async function changeBranch(next: string) {
    if (!cart || !next) return;
    setPending(true); setError("");
    try {
      const updated = await storefrontClient.updateCartContext({ branchId: next, fulfilmentType: fulfilment,
        deliveryZoneId: fulfilment === "delivery" ? deliveryQuote?.zoneId ?? cart.deliveryZoneId ?? null : null,
        deliveryAddress: fulfilment === "delivery" ? `${address.trim()}, ${locality.trim()}` : null });
      setCart(updated); setBranchId(next); setNotices(updated.notices.map(item => item.message)); await loadAvailability(updated, next);
    } catch (reason) { setError(reason instanceof Error ? reason.message : "Branch choice could not be saved."); }
    finally { setPending(false); }
  }

  async function applyCheckoutCoupon() {
    if (!coupon.trim()) return;
    setPending(true); setError("");
    try { const updated = await storefrontClient.applyCoupon(coupon); setCart(updated); setCoupon(updated.couponCode ?? ""); setNotices(updated.notices.map(x => x.message)); }
    catch (reason) { setError(reason instanceof Error ? reason.message : "Coupon could not be applied."); }
    finally { setPending(false); }
  }

  async function removeCheckoutCoupon() {
    setPending(true); setError("");
    try { const updated = await storefrontClient.removeCoupon(); setCart(updated); setCoupon(""); setNotices(updated.notices.map(x => x.message)); }
    catch (reason) { setError(reason instanceof Error ? reason.message : "Coupon could not be removed."); }
    finally { setPending(false); }
  }

  async function continueToPayment() {
    if (!cart) return;
    if (!authenticated) { setCheckoutUrl("details", true); setError("Sign in or create an account below to continue. Your checkout details are preserved."); return; }
    if (!cart.items.every(item => item.isAvailable)) { setError("One or more items are unavailable. Review the cart notices before continuing."); return; }
    if (!requestedDate || !timeSlotId) { setError("Choose an available date and time slot."); return; }
    setPending(true); setError("");
    try {
      const key = sessionStorage.getItem("cakeshop-checkout-idempotency") ?? idempotencyKey("checkout");
      sessionStorage.setItem("cakeshop-checkout-idempotency", key);
      const created = await storefrontClient.createOrder({ requestedDate, timeSlotId, notes: notes.trim() || undefined }, key);
      sessionStorage.setItem("cakeshop-checkout-order", JSON.stringify(created));
      if (created.subtotal !== cart.subtotal) setNotices(current => [...current, "Item prices were revalidated when the order was created. Review the updated order summary before paying."]);
      setOrder(created); setStep("payment"); setCheckoutUrl("payment");
    } catch (reason) {
      if (reason instanceof StoreRequestError && reason.code === "LOGIN_REQUIRED") {
        setAuthenticated(false); setCheckoutUrl("details", true); setError("Please sign in to place your order. Your checkout step has been saved.");
      } else setError(reason instanceof Error ? reason.message : "Your order could not be created. Review the cart and try again.");
    } finally { setPending(false); }
  }

  async function loadBankInstructions() {
    if (!order) return;
    setPending(true); setError("");
    try { setInstructions(await storefrontClient.bankTransferInstructions(order.id)); }
    catch (reason) { setError(reason instanceof Error ? reason.message : "Bank-transfer instructions could not be loaded."); }
    finally { setPending(false); }
  }

  async function startCardPayment() {
    if (!order) return;
    setPending(true); setError("");
    try {
      const key = sessionStorage.getItem(`cakeshop-payment-key-${order.id}`) ?? idempotencyKey("payment");
      sessionStorage.setItem(`cakeshop-payment-key-${order.id}`, key);
      const initiation = await storefrontClient.initiatePayment({ orderId: order.id, provider: "paystack",
        ...(deposit ? { amount: order.minimumDepositAmount } : {}) }, key);
      if (!initiation.paymentUrl) throw new Error("The payment provider did not return a checkout link.");
      window.location.assign(initiation.paymentUrl);
    } catch (reason) { setError(reason instanceof Error ? reason.message : "Card payment could not be started."); }
    finally { setPending(false); }
  }

  async function submitProof() {
    if (!order || !proof) { setError("Choose the transfer receipt or proof file first."); return; }
    setPending(true); setError("");
    try {
      const amount = deposit ? Math.min(order.minimumDepositAmount, order.balanceDue) : order.balanceDue;
      await storefrontClient.uploadBankProof({ orderId: order.id, amount, reference: reference.trim() || undefined, file: proof }, idempotencyKey("bank-proof"));
      router.push(`/checkout/success?orderId=${encodeURIComponent(order.id)}&orderNumber=${encodeURIComponent(order.orderNumber)}&payment=pending`);
    } catch (reason) { setError(reason instanceof Error ? reason.message : "Transfer proof could not be submitted."); }
    finally { setPending(false); }
  }

  if (loading) return <main className="mx-auto max-w-7xl px-5 py-12" aria-busy="true"><div className="h-8 w-56 animate-pulse rounded bg-muted" /><div className="mt-8 h-72 animate-pulse rounded-2xl bg-muted" /></main>;
  if (error && !cart) return <main className="mx-auto max-w-3xl px-5 py-16 text-center"><h1 className="text-3xl font-semibold">Checkout is unavailable</h1><p role="alert" className="mt-3 text-destructive">{error}</p><Link href="/cart" className="mt-6 inline-block underline">Return to cart</Link></main>;
  if (!cart || cart.items.length === 0) return <main className="mx-auto max-w-3xl px-5 py-20 text-center"><h1 className="text-3xl font-semibold">Your cart is empty</h1><p className="mt-3 text-muted-foreground">Add a cake before checking out.</p><Link href="/shop" className="mt-6 inline-block rounded-md bg-primary px-5 py-3 text-primary-foreground">Browse the shop</Link></main>;

  const selectedDay = days.find(day => day.date === requestedDate);
  const totalQuantity = cart.items.reduce((sum, item) => sum + item.quantity, 0);
  return <main className="mx-auto grid max-w-7xl gap-8 px-5 py-10 lg:grid-cols-[minmax(0,1fr)_22rem]">
    <div className="space-y-6">
      <header><p className="text-sm font-semibold uppercase tracking-wider text-primary">Checkout · {step === "details" ? "Step 1 of 2" : "Step 2 of 2"}</p><h1 className="mt-1 text-3xl font-semibold">{step === "details" ? "Delivery details" : "Payment"}</h1><p className="mt-2 text-sm text-muted-foreground">Order summary stays beside you while you complete your order.</p></header>
      {notices.length > 0 && <div role="status" className="space-y-1 rounded-xl border border-amber-300 bg-amber-50 p-4 text-sm text-amber-950">{notices.map((message, index) => <p key={`${message}-${index}`}>{message}</p>)}</div>}
      {error && <p role="alert" className="rounded-lg bg-destructive/10 p-3 text-sm text-destructive">{error}</p>}
      {conflict && <section className="space-y-3 rounded-2xl border border-amber-300 bg-amber-50 p-5"><h2 className="font-semibold">Choose which cart to keep</h2><p className="text-sm">Your saved customer cart and visitor cart use different branches or fulfilment details.</p><div className="grid gap-3 sm:grid-cols-2"><button disabled={pending} onClick={() => void chooseMerge("visitor")} className="rounded-lg border bg-card p-4 text-left"><strong>Keep this visitor cart</strong><span className="mt-1 block text-sm text-muted-foreground">{conflict.visitorCart.items.length} items · {conflict.visitorCart.fulfilmentType}</span></button><button disabled={pending} onClick={() => void chooseMerge("customer")} className="rounded-lg border bg-card p-4 text-left"><strong>Keep my saved cart</strong><span className="mt-1 block text-sm text-muted-foreground">{conflict.customerCart.items.length} items · {conflict.customerCart.fulfilmentType}</span></button></div></section>}
      {!authenticated && step === "details" && !conflict && <CheckoutAuthGate returnTo="/checkout?step=details" onAuthenticated={onAuthenticated} />}

      {step === "details" && !conflict && <>
        <section className="space-y-4 rounded-2xl border bg-card p-5"><div><h2 className="text-xl font-semibold">Fulfilment</h2><p className="mt-1 text-sm text-muted-foreground">Choose one branch and fulfilment type for this cart.</p></div>
          <div className="grid grid-cols-2 gap-2"><button aria-pressed={fulfilment === "pickup"} onClick={() => void changeFulfilment("pickup")} className={`min-h-11 rounded-md border text-sm font-medium ${fulfilment === "pickup" ? "border-primary bg-primary/5 text-primary" : ""}`}>Pickup</button><button aria-pressed={fulfilment === "delivery"} onClick={() => void changeFulfilment("delivery")} className={`min-h-11 rounded-md border text-sm font-medium ${fulfilment === "delivery" ? "border-primary bg-primary/5 text-primary" : ""}`}>Delivery by rider</button></div>
          {fulfilment === "delivery" && <div className="space-y-3"><label className="block space-y-1 text-sm">Delivery address<input value={address} onChange={event => setAddress(event.target.value)} autoComplete="street-address" className="h-11 w-full rounded-md border bg-background px-3" /></label><label className="block space-y-1 text-sm">Area / locality<input value={locality} onChange={event => setLocality(event.target.value)} className="h-11 w-full rounded-md border bg-background px-3" /></label><button disabled={pending || !address.trim() || !locality.trim()} onClick={() => void checkDelivery()} className="min-h-10 rounded-md border px-4 text-sm disabled:opacity-50">{pending ? "Checking…" : "Check delivery and branches"}</button>{deliveryQuote && <p className="text-sm">{deliveryQuote.zoneName} · delivery {formatMoney(deliveryQuote.fee, "NGN")}</p>}</div>}
          {fulfilment === "pickup" && branches.length === 0 && <p className="text-sm text-muted-foreground">No pickup branches are currently available for these products.</p>}
          {branches.length > 0 && <label className="block space-y-1 text-sm font-medium">{fulfilment === "pickup" ? "Pickup branch" : "Dispatching branch"}<select value={branchId} onChange={event => void changeBranch(event.target.value)} disabled={pending} className="h-12 w-full rounded-md border bg-background px-3"><option value="">Choose a branch</option>{branches.map(branch => <option key={branch.id} value={branch.id}>{branch.name}{branch.address ? ` · ${branch.address}` : ""}</option>)}</select></label>}
          {branchId && <p className="text-sm text-muted-foreground">{fulfilment === "pickup" ? "PICKUP at" : "DELIVERY from"} {branches.find(branch => branch.id === branchId)?.name ?? "selected branch"}</p>}
        </section>
        <section className="space-y-4 rounded-2xl border bg-card p-5"><div><h2 className="text-xl font-semibold">Date and time</h2><p className="mt-1 text-sm text-muted-foreground">Available dates and slots account for lead time, opening hours and capacity.</p></div>
          <label className="block space-y-1 text-sm">Available date<select value={requestedDate} onChange={event => { setRequestedDate(event.target.value); setTimeSlotId(""); }} disabled={!days.length || pending} className="h-11 w-full rounded-md border bg-background px-3"><option value="">Choose a date</option>{days.filter(day => day.timeSlots.length).map(day => <option key={day.date} value={day.date}>{new Date(`${day.date}T12:00:00`).toLocaleDateString("en-NG", { weekday: "long", day: "numeric", month: "long" })}</option>)}</select></label>
          <label className="block space-y-1 text-sm">Time slot<select value={timeSlotId} onChange={event => setTimeSlotId(event.target.value)} disabled={!selectedDay?.timeSlots.length || pending} className="h-11 w-full rounded-md border bg-background px-3"><option value="">Choose a time</option>{selectedDay?.timeSlots.map(slot => <option key={slot.id} value={slot.id}>{slot.startsAt.slice(0, 5)}–{slot.endsAt.slice(0, 5)} · {slot.remainingOrders} spaces</option>)}</select></label>
          {!days.length && <p role="status" className="text-sm text-muted-foreground">Choose an eligible branch to load available slots.</p>}
        </section>
        <section className="space-y-4 rounded-2xl border bg-card p-5"><h2 className="text-xl font-semibold">Order notes</h2><label className="block space-y-1 text-sm">Notes for the bakery<textarea value={notes} onChange={event => setNotes(event.target.value)} maxLength={2000} rows={3} className="w-full rounded-md border bg-background p-3" placeholder="Any details we should know?" /></label>
          <div className="space-y-2 border-t pt-4"><label htmlFor="checkout-coupon" className="text-sm font-medium">Discount code</label><div className="flex gap-2"><input id="checkout-coupon" value={coupon} onChange={event => setCoupon(event.target.value)} disabled={pending || Boolean(cart.couponCode)} className="h-11 min-w-0 flex-1 rounded-md border bg-background px-3" placeholder="Enter a coupon"/><button type="button" onClick={() => void applyCheckoutCoupon()} disabled={pending || !coupon.trim() || Boolean(cart.couponCode)} className="min-h-11 rounded-md border px-4 text-sm disabled:opacity-50">Apply</button></div>{cart.couponCode && <p className="text-sm">{cart.couponCode} applied <button type="button" onClick={() => void removeCheckoutCoupon()} disabled={pending} className="ml-2 underline">Remove</button></p>}{cart.couponBannerText && <p role="status" className="rounded-md bg-primary/5 p-2 text-xs text-primary">{cart.couponBannerText}</p>}{cart.discountTotal > 0 && <p className="text-sm font-medium text-primary">Coupon discount: −{formatMoney(cart.discountTotal, "NGN")}</p>}</div></section>
        <button disabled={pending || !branchId || !timeSlotId || !authenticated} onClick={() => void continueToPayment()} className="min-h-12 w-full rounded-md bg-primary px-5 font-semibold text-primary-foreground disabled:opacity-50">{pending ? "Preparing order…" : "Continue to payment"}</button>
        {!authenticated && <p className="text-center text-xs text-muted-foreground">Sign in above to continue. Your cart and selected checkout step stay saved.</p>}
      </>}

      {step === "payment" && order && <section className="space-y-5 rounded-2xl border bg-card p-5">
        <div><p className="text-sm text-muted-foreground">Order {order.orderNumber}</p><h2 className="mt-1 text-2xl font-semibold">Choose how to pay</h2></div>
        <div className="grid grid-cols-2 gap-2"><button aria-pressed={method === "card"} onClick={() => setMethod("card")} className={`min-h-12 rounded-md border text-sm font-medium ${method === "card" ? "border-primary bg-primary/5 text-primary" : ""}`}>Card</button><button aria-pressed={method === "bank"} onClick={() => { setMethod("bank"); if (!instructions) void loadBankInstructions(); }} className={`min-h-12 rounded-md border text-sm font-medium ${method === "bank" ? "border-primary bg-primary/5 text-primary" : ""}`}>Bank transfer</button></div>
        <fieldset className="space-y-2"><legend className="text-sm font-semibold">Payment amount</legend><label className="flex items-center gap-3 rounded-lg border p-3 text-sm"><input type="radio" checked={!deposit} onChange={() => setDeposit(false)} />Pay in full · {formatMoney(order.balanceDue, "NGN")}</label><label className="flex items-center gap-3 rounded-lg border p-3 text-sm"><input type="radio" checked={deposit} onChange={() => setDeposit(true)} disabled={order.minimumDepositAmount <= 0 || order.minimumDepositAmount >= order.balanceDue} />Pay deposit · {formatMoney(Math.min(order.minimumDepositAmount, order.balanceDue), "NGN")}{order.minimumDepositAmount <= 0 && <span className="text-xs text-muted-foreground">Full payment required</span>}</label></fieldset>
        {method === "card" && <button disabled={pending} onClick={() => void startCardPayment()} className="min-h-12 w-full rounded-md bg-primary px-4 font-semibold text-primary-foreground disabled:opacity-50">{pending ? "Opening secure checkout…" : `Pay ${formatMoney(deposit ? Math.min(order.minimumDepositAmount, order.balanceDue) : order.balanceDue, "NGN")} by card`}</button>}
        {method === "bank" && <div className="space-y-4">{pending && !instructions && <p role="status" className="text-sm text-muted-foreground">Loading bank details…</p>}{instructions && <div className="space-y-3 rounded-xl bg-muted/60 p-4"><p className="text-sm">Transfer <strong>{formatMoney(deposit ? instructions.minimumPayment : instructions.amountDue, instructions.currency)}</strong> using the account details below. Proof is checked by the store team.</p>{instructions.accounts.map(account => <article key={account.id} className="rounded-lg border bg-card p-3 text-sm"><strong>{account.bankName}</strong><p>{account.accountName}</p><p className="font-mono">{account.accountNumber}</p>{account.instructions && <p className="mt-1 text-muted-foreground">{account.instructions}</p>}</article>)}</div>}
          <label className="block space-y-1 text-sm">Transfer reference<input value={reference} onChange={event => setReference(event.target.value)} className="h-11 w-full rounded-md border bg-background px-3" /></label>
          <label className="block space-y-1 text-sm">Upload transfer proof<input type="file" accept=".pdf,.png,.jpg,.jpeg" onChange={event => setProof(event.target.files?.[0] ?? null)} className="block w-full rounded-md border bg-background p-2 text-sm" /></label>
          <button disabled={pending || !instructions || !proof} onClick={() => void submitProof()} className="min-h-12 w-full rounded-md bg-primary px-4 font-semibold text-primary-foreground disabled:opacity-50">{pending ? "Submitting proof…" : "Submit transfer proof"}</button>
        </div>}
        <button type="button" onClick={() => { setStep("details"); setCheckoutUrl("details"); }} className="text-sm text-muted-foreground underline">Back to delivery details</button>
      </section>}
    </div>
    <aside className="h-fit space-y-4 rounded-2xl border bg-card p-5 lg:sticky lg:top-6"><div><h2 className="text-xl font-semibold">Order summary</h2><p className="mt-1 text-sm text-muted-foreground">{totalQuantity} item{totalQuantity === 1 ? "" : "s"}</p></div><ul className="space-y-3">{cart.items.map(item => <li key={item.id} className="flex justify-between gap-3 text-sm"><span>{item.quantity} × {item.name}</span><span className="shrink-0">{formatMoney(item.lineTotal, "NGN")}</span></li>)}</ul><div className="flex justify-between border-t pt-4 text-sm"><span>Items subtotal</span><span>{formatMoney(cart.subtotal, "NGN")}</span></div>{cart.discountTotal > 0 && <div className="flex justify-between text-sm text-primary"><span>{cart.couponCode} discount</span><span>−{formatMoney(cart.discountTotal, "NGN")}</span></div>}{deliveryQuote && fulfilment === "delivery" && <div className="flex justify-between text-sm"><span>Delivery</span><span>{cart.freeDelivery ? "Free" : formatMoney(deliveryQuote.fee, "NGN")}</span></div>}{order && <><div className="flex justify-between text-sm"><span>Tax</span><span>{formatMoney(order.taxTotal, "NGN")}</span></div><div className="flex justify-between border-t pt-4 font-semibold"><span>Total</span><span>{formatMoney(order.grandTotal, "NGN")}</span></div>{order.minimumDepositAmount > 0 && <p className="text-xs text-muted-foreground">Minimum deposit {formatMoney(order.minimumDepositAmount, "NGN")}</p>}</>}
      <p className="rounded-lg bg-muted p-3 text-xs font-medium">{fulfilment === "pickup" ? "PICKUP" : "DELIVERY"} {fulfilment === "pickup" ? "at" : "from"} {branches.find(branch => branch.id === branchId)?.name ?? "branch to be confirmed"}</p><Link href="/cart" className="block text-center text-sm text-muted-foreground underline">Back to cart</Link></aside>
  </main>;
}
