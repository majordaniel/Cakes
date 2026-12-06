import type { Metadata } from "next";
import { notFound } from "next/navigation";
import { storefrontApi } from "@/lib/api/storefront";
import { CmsRichContent } from "@/components/storefront/cms-rich-content";

export async function generateMetadata({ params }: { params: Promise<{ slug: string }> }): Promise<Metadata> {
  const { slug } = await params; const page = await storefrontApi.cmsPage(slug).catch(() => null);
  return { title: page?.seoTitle || page?.title || "Store policy", description: page?.seoDescription || page?.summary || undefined };
}

export default async function PolicyPage({ params }: { params: Promise<{ slug: string }> }) {
  const { slug } = await params; const page = await storefrontApi.cmsPage(slug).catch(() => null);
  if (!page) notFound();
  return <main className="mx-auto max-w-4xl px-5 py-10 sm:px-8"><p className="editorial-eyebrow">Store information</p><h1 className="mt-2 font-serif text-3xl font-semibold sm:text-4xl">{page.title}</h1><CmsRichContent html={page.bodyHtml} /></main>;
}
