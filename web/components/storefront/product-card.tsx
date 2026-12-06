import Image from "next/image";
import Link from "next/link";
import { ArrowUpRight } from "lucide-react";
import type { StoreProductCard } from "@/lib/api/storefront";
import { CakePlaceholder } from "@/components/storefront/storefront-states";

export function formatMoney(amount: number, currency: string) {
  try {
    return new Intl.NumberFormat("en-NG", { style: "currency", currency, maximumFractionDigits: 2 }).format(amount);
  } catch {
    return `${currency} ${amount.toLocaleString("en-NG")}`;
  }
}

function imageUrl(path: string) {
  if (path.startsWith("/uploads/")) return `/api/store/assets${path}`;
  if (path.startsWith("http://") || path.startsWith("https://")) return path;
  const base = process.env.NEXT_PUBLIC_API_BASE_URL ?? "http://localhost:8080";
  return `${base}${path.startsWith("/") ? path : `/${path}`}`;
}

export function ProductCard({ product, currency }: { product: StoreProductCard; currency: string }) {
  return <article className="product-card group min-w-0 overflow-hidden rounded-2xl border border-border bg-card transition-all hover:-translate-y-0.5 hover:shadow-[var(--shadow-lifted)]">
    <Link href={`/product/${encodeURIComponent(product.slug)}`} className="block h-full focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring">
      <div className="relative aspect-[4/5] overflow-hidden bg-secondary/60">
        {product.primaryImageUrl
          ? <Image src={imageUrl(product.primaryImageUrl)} alt={product.name} fill sizes="(max-width: 640px) 90vw, (max-width: 1024px) 45vw, 25vw" unoptimized className="object-cover transition-transform duration-500 group-hover:scale-105" />
          : <CakePlaceholder />}
        {product.isFeatured && <span className="absolute left-3 top-3 rounded-full bg-primary px-3 py-1.5 text-[10px] font-bold uppercase tracking-[0.12em] text-primary-foreground shadow-sm">Customer favourite</span>}
      </div>
      <div className="flex min-h-[10.5rem] flex-col items-start p-4">
        <div className="min-w-0"><p className="editorial-eyebrow mb-1 !text-[0.62rem]">Made fresh to order</p><h3 className="line-clamp-2 font-serif text-lg font-semibold leading-snug">{product.name}</h3>
          {product.shortDescription && <p className="mt-1 line-clamp-2 text-xs leading-5 text-muted-foreground">{product.shortDescription}</p>}
        </div>
        <div className="mt-auto flex w-full items-center justify-between gap-2 pt-4"><p className="font-serif text-base font-semibold text-primary">From {formatMoney(product.price, currency)}</p><span className="inline-flex min-h-10 items-center gap-1 rounded-xl border border-primary/40 px-3 text-xs font-semibold text-primary group-hover:bg-primary group-hover:text-primary-foreground">Choose <ArrowUpRight className="h-3.5 w-3.5" aria-hidden="true" /></span></div>
      </div>
    </Link>
  </article>;
}
