"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { storefrontClient } from "@/lib/api/storefront-client";

export function CartIndicator() {
  const [count, setCount] = useState(0);
  useEffect(() => {
    let active = true;
    const load = () => storefrontClient.getCart().then(cart => { if (active) setCount(cart.items.reduce((sum, item) => sum + item.quantity, 0)); })
      .catch(() => { if (active) setCount(0); });
    void load();
    window.addEventListener("cart-updated", load);
    return () => { active = false; window.removeEventListener("cart-updated", load); };
  }, []);
  return <Link href="/cart" className="inline-flex items-center gap-2" aria-label={`Cart, ${count} items`}>
    Cart <span className="grid h-5 min-w-5 place-items-center rounded-full bg-primary px-1 text-[11px] font-semibold text-primary-foreground">{count}</span>
  </Link>;
}
