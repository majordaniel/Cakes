import type { Metadata } from "next";
import { notFound } from "next/navigation";
import { loadStoreConfig } from "@/lib/tenant/config";
import { storefrontApi, type StoreCategory, type StoreProductQuery } from "@/lib/api/storefront";
import { ProductListing } from "@/components/storefront/product-listing";
import { StoreError } from "@/components/storefront/storefront-states";

type SearchParams = Promise<Record<string, string | string[] | undefined>>;
const first = (value: string | string[] | undefined) => Array.isArray(value) ? value[0] : value;
const numberParam = (value: string | undefined) => value && Number.isFinite(Number(value)) ? Number(value) : undefined;
function flatten(categories: StoreCategory[]): StoreCategory[] { return categories.flatMap(category => [category, ...flatten(category.children ?? [])]); }
function descendantIds(category: StoreCategory): string[] { return [category.id ?? "", ...(category.children ?? []).flatMap(descendantIds)]; }
async function categoryFor(slug: string) {
  const categories = await storefrontApi.categories();
  return { categories, category: flatten(categories).find(item => item.slug === slug) };
}

export async function generateMetadata({ params }: { params: Promise<{ slug: string }> }): Promise<Metadata> {
  const [{ slug }, config] = await Promise.all([params, loadStoreConfig()]);
  try {
    const { category } = await categoryFor(slug);
    return {
      title: `${category?.name || "Category"} | ${config?.tenantName ?? "CakeShop"}`,
      description: `Shop ${category?.name ?? "cakes and pastries"} from ${config?.tenantName ?? "your local bakery"}.`,
    };
  } catch {
    return { title: `${slug.replaceAll("-", " ")} | ${config?.tenantName ?? "CakeShop"}` };
  }
}

export default async function CategoryPage({ params, searchParams }: { params: Promise<{ slug: string }>; searchParams: SearchParams }) {
  const [{ slug }, raw] = await Promise.all([params, searchParams]);
  const query = Object.fromEntries(Object.entries(raw).map(([key, value]) => [key, first(value) ?? ""]));
  let categoryData;
  try {
    categoryData = await categoryFor(slug);
  } catch {
    return <main className="mx-auto max-w-7xl px-5 py-12"><StoreError /></main>;
  }
  const category = categoryData.category;
  if (!category) notFound();
  const categoryIds = (Object.hasOwn(raw, "categories") ? query.categories : descendantIds(category).join(",")) ?? "";
  const apiQuery: StoreProductQuery = {
    Categories: categoryIds || undefined,
    MinPrice: numberParam(query.minPrice), MaxPrice: numberParam(query.maxPrice),
    Sort: query.sort || undefined, Search: query.search || undefined,
    Page: numberParam(query.page) ?? 1, PageSize: 12,
    BranchId: query.branchId || undefined, BrandId: query.brandId || undefined,
  };
  let data;
  try {
    const [config, products, highestPrice] = await Promise.all([
      loadStoreConfig(), storefrontApi.products(apiQuery), storefrontApi.products({ Page: 1, PageSize: 1, Sort: "price-desc" }),
    ]);
    data = { config, products, ceiling: Math.max(1000, Math.ceil((highestPrice.items[0]?.price ?? 100000) / 1000) * 1000) };
  } catch {
    return <main className="mx-auto max-w-7xl px-5 py-12"><StoreError /></main>;
  }
  const categoryName = category.name ?? slug.replaceAll("-", " ");
  return <ProductListing title={categoryName} description={`Freshly made ${categoryName.toLowerCase()} for your next celebration.`}
    products={data.products} categories={categoryData.categories} selectedCategories={categoryIds.split(",").filter(Boolean)}
    path={`/category/${encodeURIComponent(slug)}`} query={query} currency={data.config?.currency ?? "NGN"} priceCeiling={data.ceiling} />;
}
