import type { Metadata } from "next";
import Link from "next/link";
import { ArrowRight } from "lucide-react";
import { loadStoreConfig } from "@/lib/tenant/config";
import { storefrontApi, type CmsPublicHome, type StoreCategory, type StoreProductPage } from "@/lib/api/storefront";
import { ProductListing } from "@/components/storefront/product-listing";
import { StoreError } from "@/components/storefront/storefront-states";
import { CmsImage } from "@/components/storefront/cms-rich-content";

export async function generateMetadata(): Promise<Metadata> {
  const [config, home] = await Promise.all([loadStoreConfig(), storefrontApi.cmsHome().catch(() => null)]);
  return {
    title: home?.seoTitle || config?.theme.seoTitle || `${config?.tenantName ?? "CakeShop"} | Cakes made for your moments`,
    description: home?.seoDescription || config?.theme.seoDescription || `Shop handcrafted cakes and pastries from ${config?.tenantName ?? "your local cake shop"}.`,
  };
}

type SearchParams = Promise<Record<string, string | string[] | undefined>>;
const first = (value: string | string[] | undefined) => Array.isArray(value) ? value[0] : value;
const numberParam = (value: string | undefined) => value && Number.isFinite(Number(value)) ? Number(value) : undefined;

export default async function Home({ searchParams }: { searchParams: SearchParams }) {
  const raw = await searchParams;
  const query = Object.fromEntries(Object.entries(raw).map(([key, value]) => [key, first(value) ?? ""]));
  const [config, categoryResult, productResult, homeResult] = await Promise.all([
    loadStoreConfig(),
    storefrontApi.categories().then(value => ({ value })).catch(() => ({ value: null })),
    storefrontApi.products({ Categories: query.categories || undefined, MinPrice: numberParam(query.minPrice), MaxPrice: numberParam(query.maxPrice),
      Search: query.search || undefined, Sort: query.sort || "newest", Page: numberParam(query.page) ?? 1, PageSize: 100 }).then(value => ({ value })).catch(() => ({ value: null })),
    storefrontApi.cmsHome().then(value => ({ value })).catch(() => ({ value: null })),
  ]);
  const categories: StoreCategory[] = categoryResult.value ?? [];
  const products: StoreProductPage | null = productResult.value;
  const cms: CmsPublicHome | null = homeResult.value;
  const hasLoadError = categoryResult.value === null && productResult.value === null;

  return <main className="storefront-home">
    <div className="mx-auto max-w-[1440px] px-5 pb-4 pt-8 sm:px-8 sm:pt-10">
      <div className="flex flex-wrap items-end justify-between gap-4 border-b border-border pb-5">
        <div><p className="editorial-eyebrow">Baked fresh for your moments</p><h1 className="mt-2 text-3xl font-semibold sm:text-4xl">The shop</h1><p className="mt-2 max-w-2xl text-sm text-muted-foreground">Explore cakes and pastries made by {config?.tenantName ?? "your local bakery"}.</p></div>
        <Link href="/shop" className="inline-flex min-h-11 items-center gap-2 rounded-xl border border-border bg-card px-4 text-sm font-semibold text-primary hover:border-primary">Browse all products <ArrowRight className="h-4 w-4" /></Link>
      </div>
      {categories.length > 0 && <nav aria-label="Shop by category" className="flex gap-2 overflow-x-auto py-4">{categories.map((category: StoreCategory) => <Link key={category.id} href={`/category/${encodeURIComponent(category.slug ?? "")}`} className="inline-flex min-h-10 shrink-0 items-center rounded-full border border-border bg-card px-4 text-sm font-medium hover:border-primary hover:bg-secondary">{category.name}</Link>)}</nav>}
      {hasLoadError && <StoreError message="We couldn’t load products and categories. You can still explore the shop." />}
    </div>
    {cms?.banners.length ? <section aria-label="Store announcements" className="mx-auto grid max-w-[1440px] gap-4 px-5 pb-7 sm:grid-cols-2 sm:px-8 lg:grid-cols-3">{cms.banners.map(banner => {
      const content = <><div><p className="font-semibold">{banner.title}</p>{banner.subtitle && <p className="mt-1 text-sm text-muted-foreground">{banner.subtitle}</p>}</div><div className="h-24 overflow-hidden rounded-xl"><CmsImage src={banner.imageUrl} alt={banner.title} /></div></>;
      const cardClass = "grid min-h-32 grid-cols-[minmax(0,1fr)_8rem] items-center gap-4 p-4 sm:grid-cols-[minmax(0,1fr)_10rem]";
      return <article key={banner.id} className="group overflow-hidden rounded-2xl border border-border bg-card shadow-soft">{banner.linkUrl ? <Link href={banner.linkUrl} className={cardClass}>{content}</Link> : <div className={cardClass}>{content}</div>}</article>;
    })}</section> : null}
    {cms?.featuredCategories.length ? <section className="mx-auto max-w-[1440px] px-5 pb-8 sm:px-8"><div className="mb-4 flex items-end justify-between gap-3"><div><p className="editorial-eyebrow">Find your favourite</p><h2 className="mt-1 text-2xl font-semibold">Featured categories</h2></div><Link href="/shop" className="min-h-10 rounded-xl px-3 py-2 text-sm font-semibold text-primary">All categories <ArrowRight className="inline h-4 w-4" /></Link></div><div className="grid grid-cols-2 gap-3 sm:grid-cols-3 lg:grid-cols-4">{cms.featuredCategories.map(category => <Link key={category.id} href={`/category/${encodeURIComponent(category.slug)}`} className="group overflow-hidden rounded-2xl border border-border bg-card"><div className="aspect-[4/3] bg-muted">{category.imageUrl ? <CmsImage src={category.imageUrl} alt="" /> : <div className="grid h-full place-items-center font-serif text-2xl text-primary">{category.name.slice(0, 1)}</div>}</div><p className="px-4 py-3 font-semibold group-hover:text-primary">{category.name}</p></Link>)}</div></section> : null}
    {cms?.featuredProducts.length ? <section className="mx-auto max-w-[1440px] px-5 pb-8 sm:px-8"><div className="mb-4"><p className="editorial-eyebrow">Handpicked by the bakery</p><h2 className="mt-1 text-2xl font-semibold">Featured cakes</h2></div><div className="grid grid-cols-2 gap-3 sm:grid-cols-3 lg:grid-cols-4">{cms.featuredProducts.map(product => <Link key={product.id} href={`/product/${encodeURIComponent(product.slug)}`} className="overflow-hidden rounded-2xl border border-border bg-card"><div className="aspect-[4/3] bg-muted">{product.imageUrl ? <CmsImage src={product.imageUrl} alt={product.name} /> : <div className="grid h-full place-items-center font-serif text-xl text-primary">CakeShop</div>}</div><div className="p-4"><p className="font-semibold">{product.name}</p><p className="mt-1 text-sm text-muted-foreground">From {new Intl.NumberFormat("en-NG", { style: "currency", currency: config?.currency ?? "NGN" }).format(product.price)}</p></div></Link>)}</div></section> : null}
    {cms?.recentPosts.length ? <section className="mx-auto max-w-[1440px] px-5 pb-8 sm:px-8"><div className="mb-4 flex items-end justify-between"><div><p className="editorial-eyebrow">From our kitchen</p><h2 className="mt-1 text-2xl font-semibold">Stories & inspiration</h2></div><Link href="/blog" className="text-sm font-semibold text-primary">View all</Link></div><div className="grid gap-4 sm:grid-cols-3">{cms.recentPosts.map(post => <Link key={post.id} href={`/blog/${encodeURIComponent(post.slug)}`} className="rounded-2xl border border-border bg-card p-5 hover:border-primary"><p className="font-semibold">{post.title}</p>{post.summary && <p className="mt-2 line-clamp-3 text-sm text-muted-foreground">{post.summary}</p>}</Link>)}</div></section> : null}
    {products && <ProductListing title="All products" description="Choose a favourite, then make it yours with flavours, colours, sizes and delivery options."
      products={products} categories={categories} selectedCategories={(query.categories ?? "").split(",").filter(Boolean)}
      path="/" query={query} currency={config?.currency ?? "NGN"} priceCeiling={Math.max(1000, ...products.items.map(item => item.price ?? 0))} />}
  </main>;
}
