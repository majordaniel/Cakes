import Link from "next/link";
import type { StoreCategory, StoreProductCard, StoreProductPage } from "@/lib/api/storefront";
import { ProductCard } from "@/components/storefront/product-card";
import { ShopFilters } from "@/components/storefront/shop-filters";
import { StoreEmpty } from "@/components/storefront/storefront-states";

export function ProductListing({
  title,
  description,
  products,
  categories,
  selectedCategories,
  path,
  query,
  currency,
  priceCeiling,
}: {
  title: string;
  description?: string;
  products: StoreProductPage;
  categories: StoreCategory[];
  selectedCategories: string[];
  path: string;
  query: Record<string, string>;
  currency: string;
  priceCeiling: number;
}) {
  const currentPage = products.page;
  function pageHref(page: number) {
    const params = new URLSearchParams(query);
    if (page > 1) params.set("page", String(page));
    else params.delete("page");
    return `${path}${params.size ? `?${params.toString()}` : ""}`;
  }

  return <section className="mx-auto w-full max-w-[1440px] px-5 pb-12 pt-4 sm:px-8 sm:pb-16">
    <div className="mb-5 flex flex-wrap items-end justify-between gap-4 border-b border-border pb-5">
      <div><p className="editorial-eyebrow">Fresh from our kitchen</p>
      <h2 className="mt-2 font-serif text-3xl font-semibold tracking-tight sm:text-4xl">{title}</h2>
      {description && <p className="mt-2 max-w-2xl text-sm text-muted-foreground">{description}</p>}</div>
      <p className="pb-1 text-sm text-muted-foreground"><strong className="text-foreground">{products.total.toLocaleString()}</strong> {products.total === 1 ? "product" : "products"}</p>
    </div>
    <div className="grid items-start gap-6 lg:grid-cols-[15rem_minmax(0,1fr)] xl:gap-7">
      <aside className="lg:sticky lg:top-28 lg:self-start"><ShopFilters categories={categories} selectedCategories={selectedCategories} path={path} current={query} priceCeiling={priceCeiling} /></aside>
      <section aria-label="Products">
        <div className="mb-4 flex items-center justify-between text-xs text-muted-foreground"><p>Thoughtfully made, ready to personalise</p><p>Page {products.page} of {Math.max(products.totalPages, 1)}</p></div>
        {products.items.length === 0
          ? <StoreEmpty title="No cakes match those filters" description="Try a different search or widen your price range." href="/shop" action="See all cakes" />
          : <div className="grid grid-cols-2 gap-3 sm:gap-4 md:grid-cols-3 xl:grid-cols-4">{products.items.map((product: StoreProductCard) => <ProductCard key={product.id} product={product} currency={currency} />)}</div>}
        {products.totalPages > 1 && <nav aria-label="Product pages" className="mt-8 flex items-center justify-center gap-3">
          {currentPage > 1 ? <Link href={pageHref(currentPage - 1)} className="inline-flex min-h-10 items-center rounded-md border px-4 text-sm font-medium">Previous</Link> : <span className="inline-flex min-h-10 items-center rounded-md border px-4 text-sm text-muted-foreground opacity-50">Previous</span>}
          <span className="text-sm text-muted-foreground">{currentPage} / {products.totalPages}</span>
          {currentPage < products.totalPages ? <Link href={pageHref(currentPage + 1)} className="inline-flex min-h-10 items-center rounded-md border px-4 text-sm font-medium">Next</Link> : <span className="inline-flex min-h-10 items-center rounded-md border px-4 text-sm text-muted-foreground opacity-50">Next</span>}
        </nav>}
      </section>
    </div>
  </section>;
}
