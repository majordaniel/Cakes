"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import type { StoreBranchOption, StoreDeliveryQuote } from "@/lib/api/storefront";
import type { Cart } from "@/lib/api/checkout";
import { StoreRequestError } from "@/lib/api/checkout";
import { storefrontClient } from "@/lib/api/storefront-client";
import { formatMoney } from "@/components/storefront/product-card";

export function CartPage() {
  const [cart, setCart] = useState<Cart | null>(null);
  const [branches, setBranches] = useState<StoreBranchOption[]>([]);
  const [fulfilment, setFulfilment] = useState<"pickup" | "delivery">("pickup");
  const [branchId, setBranchId] = useState("");
  const [address, setAddress] = useState("");
  const [locality, setLocality] = useState("");
  const [deliveryQuote, setDeliveryQuote] = useState<StoreDeliveryQuote | null>(null);
  const [loading, setLoading] = useState(true);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState<string[]>([]);
  const [coupon, setCoupon] = useState("");

  useEffect(() => {
    let active = true;
    storefrontClient.getCart().then(value => {
      if (!active) return;
      setCart(value); setFulfilment(value.fulfilmentType); setBranchId(value.branchId);
      setCoupon(value.couponCode ?? "");
      setAddress(value.deliveryAddress ?? ""); setNotice(value.notices.map(item => item.message));
      void storefrontClient.branchOptions({ fulfilmentType: value.fulfilmentType,
        productIds: value.items.map(item => item.productId).join(","), zoneId: value.deliveryZoneId ?? undefined,
        address: value.deliveryAddress ?? undefined }).then(options => { if (active) setBranches(options); });
    }).catch(reason => {
      if (active && !(reason instanceof StoreRequestError && reason.code === "CART_NOT_FOUND"))
        setError(reason instanceof Error ? reason.message : "Your cart could not be loaded.");
    }).finally(() => { if (active) setLoading(false); });
    return () => { active = false; };
  }, []);

  async function loadFulfilmentOptions(next: "pickup" | "delivery") {
    if (!cart) return;
    setFulfilment(next); setError(""); setBranches([]); setDeliveryQuote(null);
    try {
      if (next === "pickup") {
        const options = await storefrontClient.branchOptions({ fulfilmentType: "pickup", productIds: cart.items.map(item => item.productId).join(",") });
        setBranches(options);
      } else if (address.trim() && locality.trim()) {
        await checkDelivery(next);
      }
    } catch (reason) { setError(reason instanceof Error ? reason.message : "Fulfilment options could not be loaded."); }
  }

  async function checkDelivery(next: "pickup" | "delivery" = fulfilment) {
    if (!cart) return;
    setPending(true); setError("");
    try {
      const quote = await storefrontClient.quoteDelivery({ address: address.trim(),
        locality: locality.trim(), zoneId: next === "delivery" ? cart.deliveryZoneId ?? null : null,
        productIds: cart.items.map(item => item.productId), subtotal: cart.subtotal });
      setDeliveryQuote(quote); setBranches(quote.eligibleBranches);
      if (!quote.eligibleBranches.length) setError("No branch can deliver every item to this address.");
    } catch (reason) { setError(reason instanceof Error ? reason.message : "We could not check delivery for that address."); }
    finally { setPending(false); }
  }

  async function saveContext(selectedBranchId = branchId) {
    if (!cart || !selectedBranchId) return;
    setPending(true); setError("");
    try {
      const updated = await storefrontClient.updateCartContext({ branchId: selectedBranchId, fulfilmentType: fulfilment,
        deliveryZoneId: fulfilment === "delivery" ? deliveryQuote?.zoneId ?? cart.deliveryZoneId ?? null : null,
        deliveryAddress: fulfilment === "delivery" ? `${address.trim()}, ${locality.trim()}` : null });
      setCart(updated); setBranchId(updated.branchId); setNotice(updated.notices.map(item => item.message));
      window.dispatchEvent(new Event("cart-updated"));
    } catch (reason) { setError(reason instanceof Error ? reason.message : "Your fulfilment choice could not be saved."); }
    finally { setPending(false); }
  }

  async function updateQuantity(itemId: string, quantity: number) {
    if (!cart) return;
    const item = cart.items.find(row => row.id === itemId); if (!item) return;
    setPending(true); setError("");
    try {
      const updated = await storefrontClient.updateCartItem(itemId, { optionValueIds: item.optionValueIds, addOnIds: item.addOnIds,
        messageOnCake: item.messageOnCake, referenceImageUrl: item.referenceImageUrl, quantity });
      setCart(updated); setNotice(updated.notices.map(item => item.message));
    }
    catch (reason) { setError(reason instanceof Error ? reason.message : "The item could not be updated."); }
    finally { setPending(false); }
  }

  async function removeItem(itemId: string) {
    setPending(true); setError("");
    try { setCart(await storefrontClient.removeCartItem(itemId)); window.dispatchEvent(new Event("cart-updated")); }
    catch (reason) { setError(reason instanceof Error ? reason.message : "The item could not be removed."); }
    finally { setPending(false); }
  }

  async function applyCoupon() {
    setPending(true); setError("");
    try { const updated = await storefrontClient.applyCoupon(coupon); setCart(updated); setCoupon(updated.couponCode ?? ""); setNotice(updated.notices.map(item => item.message)); }
    catch (reason) { setError(reason instanceof Error ? reason.message : "Coupon could not be applied."); }
    finally { setPending(false); }
  }

  async function removeCoupon() {
    setPending(true); setError("");
    try { const updated = await storefrontClient.removeCoupon(); setCart(updated); setCoupon(""); setNotice(updated.notices.map(item => item.message)); }
    catch (reason) { setError(reason instanceof Error ? reason.message : "Coupon could not be removed."); }
    finally { setPending(false); }
  }

  if (loading) return <main className="mx-auto max-w-7xl px-5 py-12" aria-busy="true"><div className="h-8 w-56 animate-pulse rounded bg-muted" /><div className="mt-8 h-64 animate-pulse rounded-2xl bg-muted" /></main>;
  if (error && !cart) return <main className="mx-auto max-w-3xl px-5 py-16 text-center"><h1 className="text-3xl font-semibold">We couldn’t load your cart</h1><p role="alert" className="mt-3 text-destructive">{error}</p><button onClick={() => location.reload()} className="mt-6 rounded-md bg-primary px-5 py-3 text-primary-foreground">Try again</button></main>;
  if (!cart || cart.items.length === 0) return <main className="mx-auto max-w-3xl px-5 py-20 text-center"><h1 className="text-3xl font-semibold">Your cart is empty</h1><p className="mt-3 text-muted-foreground">Choose something lovely from the shop and it will appear here.</p><Link href="/shop" className="mt-7 inline-flex rounded-md bg-primary px-5 py-3 font-semibold text-primary-foreground">Browse the shop</Link></main>;

  const branch = branches.find(value => value.id === cart.branchId);
  return <main className="mx-auto grid max-w-7xl gap-10 px-5 py-10 lg:grid-cols-[minmax(0,1fr)_22rem]">
    <div className="space-y-8">
      <header><p className="text-sm font-semibold uppercase tracking-wider text-primary">Your order</p><h1 className="mt-1 text-3xl font-semibold">Shopping cart</h1><p className="mt-2 text-sm text-muted-foreground">Prices and availability are checked again before checkout.</p></header>
      {notice.length > 0 && <div role="status" className="space-y-1 rounded-xl border border-amber-300 bg-amber-50 p-4 text-sm text-amber-950">{notice.map((line, index) => <p key={`${line}-${index}`}>{line}</p>)}</div>}
      {error && <p role="alert" className="rounded-lg bg-destructive/10 p-3 text-sm text-destructive">{error}</p>}
      <ul className="divide-y rounded-2xl border bg-card">{cart.items.map(item => <li key={item.id} className="grid gap-4 p-4 sm:grid-cols-[1fr_auto] sm:items-center">
        <div><Link href={`/product/${encodeURIComponent(item.slug)}`} className="font-semibold hover:underline">{item.name}</Link>
          {item.optionValueIds.length > 0 && <p className="mt-1 text-xs text-muted-foreground">Options selected</p>}
          {item.messageOnCake && <p className="mt-1 text-xs text-muted-foreground">Cake message: {item.messageOnCake}</p>}
          {!item.isAvailable && <p className="mt-1 text-sm text-destructive">This item is currently unavailable at the selected branch.</p>}
        </div>
        <div className="flex flex-wrap items-center justify-between gap-4 sm:justify-end"><div className="inline-flex h-10 items-center rounded-md border"><button aria-label={`Decrease ${item.name} quantity`} disabled={pending || item.quantity <= 1} onClick={() => void updateQuantity(item.id, item.quantity - 1)} className="h-10 w-10">−</button><span className="w-8 text-center text-sm">{item.quantity}</span><button aria-label={`Increase ${item.name} quantity`} disabled={pending || item.quantity >= 99} onClick={() => void updateQuantity(item.id, item.quantity + 1)} className="h-10 w-10">+</button></div><strong className="min-w-24 text-right">{formatMoney(item.lineTotal, "NGN")}</strong><button onClick={() => void removeItem(item.id)} disabled={pending} className="text-sm text-destructive underline">Remove</button></div>
      </li>)}</ul>

      <section className="space-y-4 rounded-2xl border bg-card p-5"><div><h2 className="text-xl font-semibold">Pickup or delivery?</h2><p className="mt-1 text-sm text-muted-foreground">Your cart uses one branch and one fulfilment type.</p></div>
        <div className="grid grid-cols-2 gap-2"><button type="button" aria-pressed={fulfilment === "pickup"} onClick={() => void loadFulfilmentOptions("pickup")} className={`min-h-11 rounded-lg border text-sm font-semibold ${fulfilment === "pickup" ? "border-primary bg-primary/5 text-primary" : ""}`}>Pickup</button><button type="button" aria-pressed={fulfilment === "delivery"} onClick={() => void loadFulfilmentOptions("delivery")} className={`min-h-11 rounded-lg border text-sm font-semibold ${fulfilment === "delivery" ? "border-primary bg-primary/5 text-primary" : ""}`}>Delivery by rider</button></div>
        {fulfilment === "delivery" && <div className="space-y-3"><label className="block space-y-1 text-sm">Delivery address<input value={address} onChange={event => setAddress(event.target.value)} className="h-11 w-full rounded-md border bg-background px-3" autoComplete="street-address" /></label><label className="block space-y-1 text-sm">Area / locality<input value={locality} onChange={event => setLocality(event.target.value)} className="h-11 w-full rounded-md border bg-background px-3" /></label><button type="button" disabled={pending || !address.trim() || !locality.trim()} onClick={() => void checkDelivery()} className="min-h-10 rounded-md border px-4 text-sm disabled:opacity-50">{pending ? "Checking…" : "Check delivery availability"}</button>{deliveryQuote && <p className="text-sm">Delivery to {deliveryQuote.zoneName}: <strong>{formatMoney(deliveryQuote.fee, "NGN")}</strong></p>}</div>}
        {branches.length > 0 && <label className="block space-y-1 text-sm font-medium">{fulfilment === "pickup" ? "Pickup branch" : "Dispatching branch"}<select value={branchId} onChange={event => { setBranchId(event.target.value); void saveContext(event.target.value); }} className="h-12 w-full rounded-md border bg-background px-3"><option value="">Choose a branch</option>{branches.map(option => <option key={option.id} value={option.id}>{option.name}{option.address ? ` · ${option.address}` : ""}</option>)}</select></label>}
        {fulfilment === "pickup" && branches.length === 0 && <button type="button" disabled={pending} onClick={() => void loadFulfilmentOptions("pickup")} className="min-h-10 rounded-md border px-4 text-sm">Find pickup branches</button>}
        {branch && <p className="text-sm text-muted-foreground">{fulfilment === "pickup" ? `Pickup at ${branch.name}` : `Delivery from ${branch.name}`}</p>}
      </section>
    </div>
    <aside className="h-fit space-y-4 rounded-2xl border bg-card p-5 lg:sticky lg:top-6"><h2 className="text-xl font-semibold">Order summary</h2><div className="flex justify-between text-sm"><span>Items ({cart.items.reduce((sum, item) => sum + item.quantity, 0)})</span><span>{formatMoney(cart.subtotal, "NGN")}</span></div>
      <section className="space-y-2 border-y py-4"><label htmlFor="cart-coupon" className="text-sm font-medium">Discount code</label><div className="flex gap-2"><input id="cart-coupon" value={coupon} onChange={event => setCoupon(event.target.value)} disabled={pending || Boolean(cart.couponCode)} className="h-11 min-w-0 flex-1 rounded-md border bg-background px-3 text-sm" placeholder="Enter code"/><button type="button" onClick={() => void applyCoupon()} disabled={pending || !coupon.trim() || Boolean(cart.couponCode)} className="min-h-11 rounded-md border px-3 text-sm font-medium disabled:opacity-50">Apply</button></div>{cart.couponCode && <div className="flex items-center justify-between text-sm"><span>{cart.couponCode} applied</span><button type="button" onClick={() => void removeCoupon()} disabled={pending} className="underline">Remove</button></div>}{cart.couponBannerText && <p role="status" className="rounded-md bg-primary/5 p-2 text-xs text-primary">{cart.couponBannerText}</p>}{cart.freeDelivery && <p className="text-xs text-muted-foreground">Free delivery coupon applied.</p>}</section>
      {deliveryQuote && fulfilment === "delivery" && !cart.freeDelivery && <div className="flex justify-between text-sm"><span>Delivery</span><span>{formatMoney(deliveryQuote.fee, "NGN")}</span></div>}{cart.discountTotal > 0 && <div className="flex justify-between text-sm text-primary"><span>Coupon discount</span><span>−{formatMoney(cart.discountTotal, "NGN")}</span></div>}<div className="flex justify-between border-t pt-4 font-semibold"><span>Items total</span><span>{formatMoney(Math.max(0, cart.subtotal - (cart.freeDelivery ? 0 : cart.discountTotal)), "NGN")}</span></div><Link href="/checkout" className="flex min-h-12 items-center justify-center rounded-md bg-primary px-4 text-sm font-semibold text-primary-foreground">Continue to checkout</Link><Link href="/shop" className="block text-center text-sm text-muted-foreground underline">Continue shopping</Link></aside>
  </main>;
}
