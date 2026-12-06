import type { Metadata } from "next";
import { notFound } from "next/navigation";
import { storefrontApi } from "@/lib/api/storefront";
import { CmsImage, CmsRichContent } from "@/components/storefront/cms-rich-content";

export async function generateMetadata({ params }: { params: Promise<{ slug: string }> }): Promise<Metadata> {
  const { slug } = await params; const post = await storefrontApi.cmsPost(slug).catch(() => null);
  return { title: post?.seoTitle || post?.title || "Story", description: post?.seoDescription || post?.summary || undefined,
    openGraph: post?.coverImageUrl ? { images: [post.coverImageUrl] } : undefined };
}

export default async function BlogPostPage({ params }: { params: Promise<{ slug: string }> }) {
  const { slug } = await params; const post = await storefrontApi.cmsPost(slug).catch(() => null);
  if (!post) notFound();
  return <main className="mx-auto max-w-4xl px-5 py-10 sm:px-8"><article><p className="editorial-eyebrow">Stories & inspiration</p><h1 className="mt-2 font-serif text-3xl font-semibold sm:text-5xl">{post.title}</h1><p className="mt-3 text-sm text-muted-foreground">{post.authorName ? `By ${post.authorName}` : "From the bakery"}{post.publishAtUtc ? ` · ${new Date(post.publishAtUtc).toLocaleDateString()}` : ""}</p>{post.coverImageUrl && <div className="mt-7 aspect-[16/8] overflow-hidden rounded-3xl"><CmsImage src={post.coverImageUrl} alt={post.title} /></div>}<CmsRichContent html={post.bodyHtml} /></article></main>;
}
