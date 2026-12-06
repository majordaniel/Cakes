import type { Metadata } from "next";
import Link from "next/link";
import { cache } from "react";
import { headers } from "next/headers";
import { notFound } from "next/navigation";
import { loadStoreConfig } from "@/lib/tenant/config";
import { storefrontApi, type StoreProductDetail } from "@/lib/api/storefront";
import { ProductDetail } from "@/components/storefront/product-detail";
import { StoreError } from "@/components/storefront/storefront-states";

const getProduct = cache(async (slug: string) => {
  try { return await storefrontApi.product(slug); }
  catch (error) {
    if (error instanceof Error && "status" in error && error.status === 404) return null;
    throw error;
  }
});

export async function generateMetadata({ params }: { params: Promise<{ slug: string }> }): Promise<Metadata> {
  const [{ slug }, config] = await Promise.all([params, loadStoreConfig()]);
  try {
    const product = await getProduct(slug);
    return {
      title: product?.seoTitle || `${product?.name ?? slug.replaceAll("-", " ")} | ${config?.tenantName ?? "CakeShop"}`,
      description: product?.seoDescription || product?.shortDescription || `Order ${product?.name ?? "a freshly baked cake"} from ${config?.tenantName ?? "your local bakery"}.`,
      openGraph: { title: product?.seoTitle || product?.name, description: product?.seoDescription || product?.shortDescription || undefined, images: product?.images[0]?.largeUrl ? [product.images[0].largeUrl] : undefined },
    };
  } catch {
    return { title: `${slug.replaceAll("-", " ")} | ${config?.tenantName ?? "CakeShop"}` };
  }
}

export default async function ProductPage({ params }: { params: Promise<{ slug: string }> }) {
  const [{ slug }, config] = await Promise.all([params, loadStoreConfig()]);
  if (slug === "__e2e__" && process.env.NODE_ENV !== "production") {
    const fixture: StoreProductDetail = {
      id: "10000000-0000-0000-0000-000000000001", name: "Playwright Celebration Cake", slug: "__e2e__",
      shortDescription: "A test product for the visitor checkout journey.", description: null, basePrice: 25000,
      leadTimeHours: 24, allowCustomMessage: true, maxMessageLength: 80, allowReferenceImage: false, allergenInfo: null,
      seoTitle: null, seoDescription: null, images: [], addOns: [],
      optionGroups: [{ id: "10000000-0000-0000-0000-000000000002", name: "Variety", kind: "Variety",
        selectionType: "SingleSelect", displayStyle: "Chips", isRequired: true,
        values: [{ id: "10000000-0000-0000-0000-000000000003", label: "Chocolate", colourHex: null,
          swatchImageUrl: null, priceDelta: null, absolutePrice: null, productionUnitsDelta: 0, imageUrl: null }] }],
    };
    return <main className="mx-auto w-full max-w-7xl px-4 py-7 sm:px-6 sm:py-12"><ProductDetail product={fixture} currency={config?.currency ?? "NGN"} /></main>;
  }
  let product;
  try { product = await getProduct(slug); }
  catch { return <main className="mx-auto max-w-7xl px-5 py-12"><StoreError /></main>; }
  if (!product) notFound();

  const requestHeaders = await headers();
  const publicHost = requestHeaders.get("x-forwarded-host") ?? requestHeaders.get("host");
  const publicOrigin = publicHost ? `${requestHeaders.get("x-forwarded-proto") ?? "https"}://${publicHost}` : "";
  const productUrl = `${publicOrigin}/product/${encodeURIComponent(product.slug)}`;
  const productImages = product.images.map(image => image.largeUrl.startsWith("http")
    ? image.largeUrl
    : `${publicOrigin}${image.largeUrl.startsWith("/uploads/") ? `/api/store/assets${image.largeUrl}` : image.largeUrl}`);
  const jsonLd = {
    "@context": "https://schema.org",
    "@type": "Product",
    name: product.name,
    description: product.shortDescription ?? product.description ?? undefined,
    image: productImages,
    sku: product.id,
    brand: { "@type": "Brand", name: config?.tenantName ?? "CakeShop" },
    offers: {
      "@type": "Offer",
      priceCurrency: config?.currency ?? "NGN",
      price: product.basePrice.toFixed(2),
      availability: "https://schema.org/InStoreOnly",
      url: productUrl,
    },
  };
  const safeJsonLd = JSON.stringify(jsonLd).replace(/</g, "\\u003c");

  return <main className="mx-auto w-full max-w-7xl px-4 py-7 sm:px-6 sm:py-12">
    <nav aria-label="Breadcrumb" className="mb-6 text-sm text-muted-foreground"><Link href="/shop" className="hover:text-primary">Shop</Link><span className="mx-2">/</span><span className="text-foreground">{product.name}</span></nav>
    <ProductDetail product={product} currency={config?.currency ?? "NGN"} />
    <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: safeJsonLd }} />
  </main>;
}
