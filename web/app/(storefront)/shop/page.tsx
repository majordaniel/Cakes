import type { Metadata } from "next";
import { loadStoreConfig } from "@/lib/tenant/config";
import { storefrontApi, type StoreProductQuery } from "@/lib/api/storefront";
import { ProductListing } from "@/components/storefront/product-listing";
import { StoreError } from "@/components/storefront/storefront-states";

type SearchParams = Promise<Record<string, string | string[] | undefined>>;
const first = (value: string | string[] | undefined) => Array.isArray(value) ? value[0] : value;
const numberParam = (value: string | undefined) => value && Number.isFinite(Number(value)) ? Number(value) : undefined;

export async function generateMetadata(): Promise<Metadata> {
  const config = await loadStoreConfig();
  return { title: `Shop cakes | ${config?.tenantName ?? "CakeShop"}`, description: `Browse cakes, pastries and treats from ${config?.tenantName ?? "your local bakery"}.` };
}

export default async function ShopPage({ searchParams }: { searchParams: SearchParams }) {
  const raw = await searchParams;
  const query = Object.fromEntries(Object.entries(raw).map(([key, value]) => [key, first(value) ?? ""]));
  const apiQuery: StoreProductQuery = {
    Categories: query.categories || undefined,
    MinPrice: numberParam(query.minPrice),
    MaxPrice: numberParam(query.maxPrice),
    Sort: query.sort || undefined,
    Search: query.search || undefined,
    Page: numberParam(query.page) ?? 1,
    PageSize: 12,
    BranchId: query.branchId || undefined,
    BrandId: query.brandId || undefined,
  };

  let data;
  try {
    const [config, categories, products, highestPrice] = await Promise.all([
      loadStoreConfig(), storefrontApi.categories(), storefrontApi.products(apiQuery),
      storefrontApi.products({ Page: 1, PageSize: 1, Sort: "price-desc" }),
    ]);
    const ceiling = Math.max(1000, Math.ceil((highestPrice.items[0]?.price ?? 100000) / 1000) * 1000);
    data = { config, categories, products, ceiling };
  } catch {
    return <main className="mx-auto max-w-7xl px-5 py-12"><h1 className="mb-5 text-3xl font-semibold">Shop all cakes</h1><StoreError /></main>;
  }
  return <ProductListing title="Shop all cakes" description="Explore cakes for celebrations, gifting and the little moments in between."
    products={data.products} categories={data.categories} selectedCategories={(query.categories ?? "").split(",").filter(Boolean)}
    path="/shop" query={query} currency={data.config?.currency ?? "NGN"} priceCeiling={data.ceiling} />;
}
