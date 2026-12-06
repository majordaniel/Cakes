import "server-only";
import { headers } from "next/headers";
import type { paths } from "@/lib/api/generated/schema";

export type StoreCategory = paths["/api/v1/store/categories"]["get"]["responses"][200]["content"]["application/json"][number];
export type StoreProductPage = paths["/api/v1/store/products"]["get"]["responses"][200]["content"]["application/json"];
export type StoreProductCard = StoreProductPage["items"][number];
export type StoreProductDetail = paths["/api/v1/store/products/{slug}"]["get"]["responses"][200]["content"]["application/json"] & {
  reviewSummary?: { averageRating: number; reviewCount: number; reviews: Array<{ rating: number; title?: string | null; comment: string; customerName: string; createdAtUtc: string }> };
};
export type StoreProductQuery = NonNullable<paths["/api/v1/store/products"]["get"]["parameters"]["query"]>;
export type StorePriceQuoteRequest = paths["/api/v1/store/products/{slug}/price-quote"]["post"]["requestBody"]["content"]["application/json"];
export type StorePriceQuote = paths["/api/v1/store/products/{slug}/price-quote"]["post"]["responses"][200]["content"]["application/json"];
export type StoreBranchOption = paths["/api/v1/store/branches/options"]["get"]["responses"][200]["content"]["application/json"][number];
export type StoreDeliveryQuoteRequest = paths["/api/v1/store/delivery/quote"]["post"]["requestBody"]["content"]["application/json"];
export type StoreDeliveryQuote = paths["/api/v1/store/delivery/quote"]["post"]["responses"][200]["content"]["application/json"];
export type CmsPublicBanner = { id: string; title: string; subtitle: string | null; imageUrl: string; linkUrl: string | null; position: string; sortOrder: number; isPublished: boolean; publishAtUtc: string | null; unpublishAtUtc: string | null };
export type CmsPublicPage = { id: string; title: string; slug: string; summary: string | null; bodyHtml: string; isPublished: boolean; publishAtUtc: string | null; unpublishAtUtc: string | null; seoTitle: string | null; seoDescription: string | null };
export type CmsPublicFaq = { id: string; question: string; answerHtml: string; sortOrder: number; isPublished: boolean };
export type CmsPublicPost = { id: string; title: string; slug: string; summary: string | null; bodyHtml: string; coverImageUrl: string | null; authorName: string | null; isPublished: boolean; publishAtUtc: string | null; unpublishAtUtc: string | null; seoTitle: string | null; seoDescription: string | null };
export type CmsPublicMenuItem = { id: string; label: string; url: string; isExternal: boolean; sortOrder: number; children: CmsPublicMenuItem[] };
export type CmsPublicHome = { banners: CmsPublicBanner[]; featuredCategories: { id: string; name: string; slug: string; imageUrl: string | null }[]; featuredProducts: { id: string; name: string; slug: string; imageUrl: string | null; price: number }[]; recentPosts: CmsPublicPost[]; headerMenu: CmsPublicMenuItem[]; footerMenu: CmsPublicMenuItem[]; siteSettings: { contactEmail: string | null; contactPhone: string | null; contactAddress: string | null; socialLinks: { label: string; url: string }[] }; seoTitle: string | null; seoDescription: string | null };

export class StorefrontApiError extends Error {
  constructor(message: string, readonly status: number) { super(message); }
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const host = (await headers()).get("x-tenant-host") ?? "localhost";
  const base = process.env.API_BASE_URL ?? "http://localhost:5080";
  const response = await fetch(`${base}/api/v1/store${path}`, {
    ...init,
    headers: {
      "X-Tenant-Host": host,
      ...(process.env.INTERNAL_API_KEY ? { "X-Internal-Api-Key": process.env.INTERNAL_API_KEY } : {}),
      ...(init?.body ? { "content-type": "application/json" } : {}),
      ...init?.headers,
    },
    cache: "no-store",
  });
  if (!response.ok) {
    const payload = await response.json().catch(() => null) as { message?: string; title?: string } | null;
    throw new StorefrontApiError(payload?.message ?? payload?.title ?? `Store request failed (${response.status})`, response.status);
  }
  return response.json() as Promise<T>;
}

function queryString(values: Record<string, string | number | undefined>) {
  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(values)) if (value !== undefined && value !== "") params.set(key, String(value));
  return params.size ? `?${params.toString()}` : "";
}

export const storefrontApi = {
  categories: () => request<StoreCategory[]>("/categories"),
  products: (params: StoreProductQuery = {}) => request<StoreProductPage>(`/products${queryString(params)}`),
  product: (slug: string) => request<StoreProductDetail>(`/products/${encodeURIComponent(slug)}`),
  cmsHome: () => request<CmsPublicHome>("/home"),
  cmsPage: (slug: string) => request<CmsPublicPage>(`/pages/${encodeURIComponent(slug)}`),
  cmsFaqs: () => request<CmsPublicFaq[]>("/faqs"),
  cmsPosts: () => request<CmsPublicPost[]>("/blog"),
  cmsPost: (slug: string) => request<CmsPublicPost>(`/blog/${encodeURIComponent(slug)}`),
  cmsMenu: (location: "Header" | "Footer") => request<CmsPublicMenuItem[]>(`/menus/${location}`),
  cmsSitemap: () => request<{ path: string; lastModifiedUtc: string | null; changeFrequency: string | null; priority: number }[]>("/sitemap"),
};

