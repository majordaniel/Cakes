"use client";

import Image from "next/image";
import { useEffect, useMemo, useRef, useState } from "react";
import { useRouter } from "next/navigation";
import { Check, Clock3, MapPin, ShoppingBag, Truck } from "lucide-react";
import type { StoreBranchOption, StoreDeliveryQuote, StoreProductDetail } from "@/lib/api/storefront";
import { storefrontClient } from "@/lib/api/storefront-client";
import { formatMoney } from "@/components/storefront/product-card";
import { CakePlaceholder } from "@/components/storefront/storefront-states";

type Fulfilment = "pickup" | "delivery";
type Value = StoreProductDetail["optionGroups"][number]["values"][number];

function imageUrl(path: string) {
  if (path.startsWith("/uploads/")) return `/api/store/assets${path}`;
  if (path.startsWith("http://") || path.startsWith("https://")) return path;
  const base = process.env.NEXT_PUBLIC_API_BASE_URL ?? "http://localhost:8080";
  return `${base}${path.startsWith("/") ? path : `/${path}`}`;
}

const days = ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"];

export function ProductDetail({ product, currency }: { product: StoreProductDetail; currency: string }) {
  const router = useRouter();
  const [chosen, setChosen] = useState<Record<string, string[]>>({});
  const [addOns, setAddOns] = useState<string[]>([]);
  const [fulfilment, setFulfilment] = useState<Fulfilment | null>(null);
  const [branches, setBranches] = useState<StoreBranchOption[]>([]);
  const [branchId, setBranchId] = useState("");
  const [deliveryQuote, setDeliveryQuote] = useState<StoreDeliveryQuote | null>(null);
  const [address, setAddress] = useState("");
  const [locality, setLocality] = useState("");
  const [message, setMessage] = useState("");
  const [quantity, setQuantity] = useState(1);
  const [price, setPrice] = useState(product.basePrice);
  const [priceError, setPriceError] = useState("");
  const [pendingPrice, setPendingPrice] = useState(false);
  const [branchError, setBranchError] = useState("");
  const [pendingBranches, setPendingBranches] = useState(false);
  const [cartNotice, setCartNotice] = useState("");
  const [addingToCart, setAddingToCart] = useState(false);
  const [activeImage, setActiveImage] = useState(0);
  const branchRequestId = useRef(0);

  const selectedIds = useMemo(() => Object.values(chosen).flat(), [chosen]);
  const selectedIdsKey = selectedIds.join(",");
  const addOnIdsKey = addOns.join(",");
  const selectedValues = useMemo(() => product.optionGroups.flatMap(group => group.values.filter(value => (chosen[group.id] ?? []).includes(value.id))), [product.optionGroups, chosen]);
  const requiredComplete = product.optionGroups.every(group => !group.isRequired || (chosen[group.id]?.length ?? 0) > 0);
  const mappedImage = [...selectedValues].reverse().find(value => value.imageUrl)?.imageUrl;
  const galleryImage = mappedImage ?? product.images[activeImage]?.largeUrl;

  useEffect(() => {
    if (!requiredComplete) return;
    let current = true;
    Promise.resolve().then(() => {
      if (!current) return undefined;
      setPendingPrice(true);
      setPriceError("");
      return storefrontClient.quotePrice(product.slug, { branchId: branchId || null, optionValueIds: selectedIdsKey ? selectedIdsKey.split(",") : [], addOnIds: addOnIdsKey ? addOnIdsKey.split(",") : [] });
    }).then(quote => { if (current && quote) setPrice(quote.total); })
      .catch(error => { if (current) setPriceError(error instanceof Error ? error.message : "Price could not be updated."); })
      .finally(() => { if (current) setPendingPrice(false); });
    return () => { current = false; };
  }, [product.basePrice, product.slug, requiredComplete, selectedIdsKey, addOnIdsKey, branchId]);

  async function loadPickupBranches() {
    const requestId = ++branchRequestId.current;
    setPendingBranches(true);
    setBranchError("");
    try {
      const options = await storefrontClient.branchOptions({ fulfilmentType: "pickup", productIds: product.id });
      if (requestId === branchRequestId.current) setBranches(options);
    } catch (error) {
      if (requestId === branchRequestId.current) setBranchError(error instanceof Error ? error.message : "Pickup branches could not be loaded.");
    } finally {
      if (requestId === branchRequestId.current) setPendingBranches(false);
    }
  }

  function chooseFulfilment(value: Fulfilment) {
    branchRequestId.current++;
    setFulfilment(value);
    setBranches([]);
    setBranchId("");
    setDeliveryQuote(null);
    setBranchError("");
    setPendingBranches(false);
    setPendingPrice(false);
    if (value === "pickup") void loadPickupBranches();
  }

  function toggleValue(groupId: string, valueId: string, single: boolean) {
    setChosen(previous => {
      const current = previous[groupId] ?? [];
      const next = current.includes(valueId)
        ? current.filter(id => id !== valueId)
        : single ? [valueId] : [...current, valueId];
      return { ...previous, [groupId]: next };
    });
    setCartNotice("");
    setPriceError("");
    setPendingPrice(false);
  }

  function setChosenEmpty(groupId: string) {
    setChosen(previous => ({ ...previous, [groupId]: [] }));
    setPriceError("");
    setPendingPrice(false);
  }

  async function checkDelivery() {
    const requestId = ++branchRequestId.current;
    setBranchError("");
    setPendingBranches(true);
    try {
      const quote = await storefrontClient.quoteDelivery({
        address,
        locality,
        zoneId: null,
        productIds: [product.id],
        subtotal: price * quantity,
      });
      if (requestId !== branchRequestId.current) return;
      setDeliveryQuote(quote);
      setBranches(quote.eligibleBranches);
      setBranchId("");
      if (!quote.eligibleBranches.length) setBranchError("No delivery branch can make this cake for that area right now.");
    } catch (error) {
      if (requestId !== branchRequestId.current) return;
      setDeliveryQuote(null);
      setBranches([]);
      setBranchError(error instanceof Error ? error.message : "We couldn’t check delivery for that address.");
    } finally {
      if (requestId === branchRequestId.current) setPendingBranches(false);
    }
  }

  async function addToCart() {
    if (!requiredComplete) { setCartNotice("Choose an option for each required section first."); return; }
    if (!fulfilment) { setCartNotice("Choose pickup or delivery to continue."); return; }
    if (!branchId) { setCartNotice("Choose an eligible branch to continue."); return; }
    if (product.allowCustomMessage && message.length > product.maxMessageLength) { setCartNotice("Your cake message is too long."); return; }
    setAddingToCart(true); setCartNotice("");
    try {
      await storefrontClient.addCartItem({
        branchId, fulfilmentType: fulfilment, deliveryZoneId: fulfilment === "delivery" ? deliveryQuote?.zoneId ?? null : null,
        deliveryAddress: fulfilment === "delivery" ? `${address.trim()}, ${locality.trim()}` : null,
        productId: product.id, optionValueIds: selectedIds, addOnIds: addOns,
        messageOnCake: message.trim() || null, referenceImageUrl: null, quantity,
      });
      window.dispatchEvent(new Event("cart-updated"));
      router.push("/cart");
    } catch (error) {
      setCartNotice(error instanceof Error ? error.message : "This item could not be added to your cart.");
    } finally { setAddingToCart(false); }
  }

  function renderGroup(group: StoreProductDetail["optionGroups"][number]) {
    const single = group.selectionType === "SingleSelect";
    const selectedGroup = chosen[group.id] ?? [];
    if (group.displayStyle === "Dropdown") return <label key={group.id} className="block space-y-2 text-sm font-medium">
      {group.name}{group.isRequired && <span className="ml-1 text-destructive" aria-label="required">*</span>}
      <select multiple={!single} size={single ? undefined : Math.min(5, Math.max(2, group.values.length))} value={single ? selectedGroup[0] ?? "" : selectedGroup} onChange={event => {
        if (single) {
          if (event.target.value) toggleValue(group.id, event.target.value, true);
          else setChosenEmpty(group.id);
        } else {
          const ids = Array.from(event.currentTarget.selectedOptions, option => option.value);
          setChosen(previous => ({ ...previous, [group.id]: ids }));
          setPendingPrice(false); setPriceError(""); setCartNotice("");
        }
      }} className="min-h-12 w-full rounded-md border bg-background px-3">
        {single && <option value="">Choose {group.name.toLowerCase()}</option>}{group.values.map(value => <option key={value.id} value={value.id}>{value.label}{value.priceDelta ? ` (+${formatMoney(value.priceDelta, currency)})` : ""}</option>)}
      </select>
    </label>;

    const swatches = group.kind === "Colour" || group.displayStyle === "Swatch";
    return <fieldset key={group.id} className="space-y-3"><legend className="text-sm font-semibold">{group.name}{group.isRequired && <span className="ml-1 text-destructive">*</span>}</legend>
      <div className="flex flex-wrap gap-2">{group.values.map(value => <OptionChoice key={value.id} value={value} currency={currency} selected={selectedGroup.includes(value.id)} swatch={swatches} onClick={() => toggleValue(group.id, value.id, single)} />)}</div>
      {group.isRequired && !selectedGroup.length && <p className="text-xs text-muted-foreground">Choose one to see your updated price.</p>}
    </fieldset>;
  }

  const selectedBranch = branches.find(branch => branch.id === branchId);
  const money = formatMoney((requiredComplete ? price : product.basePrice) * quantity, currency);

  return <div className="grid gap-10 lg:grid-cols-[minmax(0,1.05fr)_minmax(22rem,0.95fr)] lg:gap-14">
    <div className="space-y-4">
      <div className="relative aspect-square overflow-hidden rounded-3xl border bg-secondary/40 sm:aspect-[5/4]">
        {galleryImage ? <Image src={imageUrl(galleryImage)} alt={product.name} fill sizes="(max-width: 1024px) 100vw, 55vw" unoptimized priority className="object-cover" /> : <CakePlaceholder />}
      </div>
      {product.images.length > 1 && <div className="flex gap-3 overflow-x-auto pb-1">{product.images.map((image, index) => <button key={image.largeUrl} type="button" onClick={() => setActiveImage(index)} aria-label={`Show product image ${index + 1}`} className={`relative h-20 w-20 shrink-0 overflow-hidden rounded-xl border-2 ${activeImage === index ? "border-primary" : "border-transparent"}`}><Image src={imageUrl(image.thumbUrl)} alt={image.altText ?? `${product.name} view ${index + 1}`} fill sizes="80px" unoptimized className="object-cover" /></button>)}</div>}
      {product.allergenInfo && <div className="rounded-xl border bg-card p-4"><h2 className="text-sm font-semibold">Allergen information</h2><p className="mt-1 text-sm text-muted-foreground">{product.allergenInfo}</p></div>}
    </div>

    <div className="space-y-7">
      <div><p className="text-xs font-semibold uppercase tracking-[0.18em] text-primary">Baked fresh to order</p><h1 className="mt-2 text-3xl font-semibold tracking-tight sm:text-4xl">{product.name}</h1>
        {product.shortDescription && <p className="mt-3 leading-7 text-muted-foreground">{product.shortDescription}</p>}
        <div className="mt-4 flex flex-wrap items-center gap-3"><p aria-live="polite" className="text-xl font-semibold text-primary">{pendingPrice ? <span className="animate-pulse">Updating price…</span> : money}</p><span className="rounded-full bg-secondary px-3 py-1 text-xs text-secondary-foreground">Made in {product.leadTimeHours} hours</span></div>
        {product.reviewSummary && <div className="mt-3 flex flex-wrap items-center gap-2 text-sm" aria-label={`${product.reviewSummary.averageRating} out of 5 from ${product.reviewSummary.reviewCount} reviews`}><span className="font-semibold text-primary">★ {product.reviewSummary.averageRating.toFixed(1)}</span><span className="text-muted-foreground">{product.reviewSummary.reviewCount} verified-buyer {product.reviewSummary.reviewCount === 1 ? "review" : "reviews"}</span></div>}
        {priceError && <p role="alert" className="mt-2 text-sm text-destructive">{priceError}</p>}
      </div>

      {product.reviewSummary?.reviews.length ? <section aria-labelledby="product-reviews" className="space-y-3 rounded-2xl border bg-card p-4 sm:p-5"><div><h2 id="product-reviews" className="font-semibold">Customer reviews</h2><p className="text-xs text-muted-foreground">Reviews from customers who bought this cake.</p></div>{product.reviewSummary.reviews.slice(0, 5).map((review, index) => <article key={`${review.createdAtUtc}-${index}`} className="border-t pt-3"><div className="flex items-start justify-between gap-3"><strong className="text-sm">{review.title || `${review.rating} out of 5 stars`}</strong><span aria-label={`${review.rating} out of 5 stars`} className="shrink-0 text-sm text-primary">{"★".repeat(review.rating)}</span></div><p className="mt-1 text-sm leading-6 text-muted-foreground">{review.comment}</p><p className="mt-2 text-xs text-muted-foreground">{review.customerName} · {new Date(review.createdAtUtc).toLocaleDateString()}</p></article>)}</section> : null}

      {product.description && <div className="prose prose-sm max-w-none text-foreground/80"><p className="whitespace-pre-line leading-7">{product.description}</p></div>}
      <div className="space-y-6">{product.optionGroups.map(renderGroup)}</div>

      {product.addOns.length > 0 && <fieldset className="space-y-3"><legend className="text-sm font-semibold">Make it extra special</legend><div className="space-y-2">{product.addOns.map(addOn => <label key={addOn.id} className="flex min-h-12 items-center justify-between gap-3 rounded-lg border bg-card px-3 py-2 text-sm">
        <span className="flex items-center gap-3"><input type="checkbox" checked={addOns.includes(addOn.id)} onChange={() => { setAddOns(values => values.includes(addOn.id) ? values.filter(id => id !== addOn.id) : [...values, addOn.id]); setPendingPrice(false); setPriceError(""); }} className="h-4 w-4 accent-primary" /><span><span className="font-medium">{addOn.name}</span>{addOn.description && <span className="block text-xs text-muted-foreground">{addOn.description}</span>}</span></span>
        <span className="shrink-0 font-medium">+{formatMoney(addOn.price, currency)}</span>
      </label>)}</div></fieldset>}

      {product.allowCustomMessage && <label className="block space-y-2 text-sm font-semibold">Message on the cake
        <textarea value={message} onChange={event => setMessage(event.target.value)} maxLength={product.maxMessageLength} rows={3} placeholder="Happy birthday, Ada!" className="w-full rounded-md border bg-background p-3 text-sm font-normal outline-none focus:ring-2 focus:ring-ring" />
        <span className="block text-right text-xs font-normal text-muted-foreground">{message.length} / {product.maxMessageLength} characters</span>
      </label>}

      <section className="space-y-4 rounded-2xl border bg-card p-4 sm:p-5" aria-labelledby="fulfilment-heading">
        <div><p className="text-xs font-semibold uppercase tracking-[0.16em] text-primary">Made for you</p><h2 id="fulfilment-heading" className="mt-1 text-lg font-semibold">How would you like to receive it?</h2></div>
        <div className="grid grid-cols-2 gap-2"><button type="button" aria-pressed={fulfilment === "pickup"} onClick={() => chooseFulfilment("pickup")} className={`flex min-h-12 items-center justify-center gap-2 rounded-lg border px-3 text-sm font-medium ${fulfilment === "pickup" ? "border-primary bg-primary/5 text-primary ring-1 ring-primary" : "bg-background"}`}><MapPin className="h-4 w-4" />Pickup</button>
          <button type="button" aria-pressed={fulfilment === "delivery"} onClick={() => chooseFulfilment("delivery")} className={`flex min-h-12 items-center justify-center gap-2 rounded-lg border px-3 text-sm font-medium ${fulfilment === "delivery" ? "border-primary bg-primary/5 text-primary ring-1 ring-primary" : "bg-background"}`}><Truck className="h-4 w-4" />Delivery by rider</button></div>

        {fulfilment === "delivery" && <div className="space-y-3 rounded-xl bg-muted/60 p-3"><label className="block space-y-1.5 text-sm font-medium">Delivery address<input value={address} onChange={event => setAddress(event.target.value)} autoComplete="street-address" placeholder="House number and street" className="h-11 w-full rounded-md border bg-background px-3 font-normal" /></label>
          <div className="grid gap-3 sm:grid-cols-[1fr_auto] sm:items-end"><label className="block space-y-1.5 text-sm font-medium">Area or locality<input value={locality} onChange={event => setLocality(event.target.value)} placeholder="For example, Ikeja" className="h-11 w-full rounded-md border bg-background px-3 font-normal" /></label>
            <button type="button" onClick={checkDelivery} disabled={pendingBranches || !address.trim() || !locality.trim()} className="min-h-11 rounded-md bg-primary px-4 text-sm font-semibold text-primary-foreground disabled:opacity-50">{pendingBranches ? "Checking…" : "Check delivery"}</button></div>
          {deliveryQuote && <p className="text-sm">Delivery fee: <strong>{formatMoney(deliveryQuote.fee, currency)}</strong>{deliveryQuote.minOrder && <span className="ml-1 text-muted-foreground">· Minimum order {formatMoney(deliveryQuote.minOrder, currency)}{deliveryQuote.meetsMinimumOrder ? " met" : " not met yet"}</span>}</p>}
        </div>}

        {fulfilment === "pickup" && pendingBranches && <p role="status" className="text-sm text-muted-foreground">Finding branches that can make this cake…</p>}
        {branchError && <p role="alert" className="text-sm text-destructive">{branchError}</p>}
        {fulfilment && branches.length > 0 && <fieldset className="space-y-2"><legend className="text-sm font-semibold">{fulfilment === "pickup" ? "Choose a pickup branch" : "Choose a dispatching branch"}</legend>
          {branches.map(branch => <label key={branch.id} className={`flex cursor-pointer gap-3 rounded-xl border p-3 transition-colors ${branchId === branch.id ? "border-primary bg-primary/5" : "bg-background hover:bg-muted/40"}`}>
            <input type="radio" name="branch" value={branch.id} checked={branchId === branch.id} onChange={() => { setBranchId(branch.id); setPendingPrice(false); }} className="mt-1 h-4 w-4 accent-primary" />
            <span className="min-w-0"><span className="flex items-center gap-2 text-sm font-semibold">{branch.name}{branchId === branch.id && <Check className="h-4 w-4 text-primary" />}</span>
              {branch.address && <span className="mt-0.5 block text-xs text-muted-foreground">{branch.address}</span>}
              <span className="mt-1 flex flex-wrap items-center gap-x-3 text-xs text-muted-foreground"><span className="inline-flex items-center gap-1"><Clock3 className="h-3 w-3" />Next available {new Date(`${branch.nextAvailableDate}T00:00:00`).toLocaleDateString("en-NG", { day: "numeric", month: "short" })}</span>{branch.phone && <span>{branch.phone}</span>}{branch.mapUrl && <a href={branch.mapUrl} target="_blank" rel="noreferrer" className="underline" onClick={event => event.stopPropagation()}>Map</a>}</span>
            </span>
          </label>)}
        </fieldset>}
        {selectedBranch && <div className="rounded-lg bg-secondary/70 p-3 text-xs text-secondary-foreground"><p className="font-semibold">Opening hours</p>{selectedBranch.openingHours.length ? <ul className="mt-1 grid grid-cols-2 gap-x-4 gap-y-1">{selectedBranch.openingHours.map(hour => <li key={hour.dayOfWeek}>{days[hour.dayOfWeek]}: {hour.isClosed ? "Closed" : `${hour.opensAt ?? "—"}–${hour.closesAt ?? "—"}`}</li>)}</ul> : <p className="mt-1">Contact the branch for today’s hours.</p>}
          <p className="mt-2">Specific pickup and delivery time slots are selected during checkout.</p></div>}
      </section>

      <div className="space-y-3"><div className="flex items-center justify-between gap-3"><label className="text-sm font-medium" htmlFor="quantity">Quantity</label><div className="flex items-center rounded-md border"><button type="button" aria-label="Decrease quantity" onClick={() => setQuantity(value => Math.max(1, value - 1))} className="h-10 w-10 text-lg">−</button><input id="quantity" type="number" min="1" max="50" value={quantity} onChange={event => setQuantity(Math.min(50, Math.max(1, Number(event.target.value) || 1)))} className="h-10 w-14 border-x bg-transparent text-center text-sm" /><button type="button" aria-label="Increase quantity" onClick={() => setQuantity(value => Math.min(50, value + 1))} className="h-10 w-10 text-lg">+</button></div></div>
        <button type="button" onClick={addToCart} disabled={addingToCart} className="inline-flex min-h-12 w-full items-center justify-center gap-2 rounded-md bg-primary px-5 text-sm font-semibold text-primary-foreground shadow-sm disabled:opacity-60"><ShoppingBag className="h-4 w-4" />{addingToCart ? "Adding…" : `Add to cart · ${money}`}</button>
        {cartNotice && <p role="status" className="text-sm text-destructive">{cartNotice}</p>}
      </div>
      <p className="text-xs leading-5 text-muted-foreground">Changing your branch or delivery area updates availability and pricing. Orders are prepared at the branch you choose.</p>
    </div>
  </div>;
}

function OptionChoice({ value, currency, selected, swatch, onClick }: { value: Value; currency: string; selected: boolean; swatch: boolean; onClick: () => void }) {
  if (swatch) return <button type="button" onClick={onClick} aria-pressed={selected} aria-label={value.label} title={value.label}
    className={`relative grid h-11 w-11 place-items-center rounded-full border-2 p-0.5 ${selected ? "border-primary ring-2 ring-primary/20 ring-offset-2" : "border-transparent hover:border-muted-foreground/40"}`}>
    <span className="h-full w-full rounded-full border border-black/10" style={{ background: value.colourHex ?? (value.swatchImageUrl ? `url(${imageUrl(value.swatchImageUrl)}) center/cover` : "var(--surface-container-high)") }} />
    {selected && <Check className="absolute h-4 w-4 rounded-full bg-white p-0.5 text-primary shadow" />}
  </button>;
  return <button type="button" onClick={onClick} aria-pressed={selected} className={`min-h-10 rounded-full border px-4 text-sm font-medium ${selected ? "border-primary bg-primary text-primary-foreground" : "bg-background hover:border-primary/50"}`}>
    {value.label}{value.priceDelta ? <span className="ml-1 opacity-75">+{formatMoney(value.priceDelta, currency)}</span> : null}
  </button>;
}
