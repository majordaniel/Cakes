import type { Metadata } from "next";
import Link from "next/link";
import { storefrontApi } from "@/lib/api/storefront";
import { CmsImage } from "@/components/storefront/cms-rich-content";

export const metadata: Metadata = { title: "Stories & inspiration" };

export default async function BlogPage() {
  const posts = await storefrontApi.cmsPosts().catch(() => []);
  return <main className="mx-auto max-w-6xl space-y-6 px-5 py-10 sm:px-8"><header><p className="editorial-eyebrow">From our kitchen</p><h1 className="mt-2 font-serif text-3xl font-semibold sm:text-4xl">Stories & inspiration</h1><p className="mt-3 max-w-2xl text-sm text-muted-foreground">Celebration ideas, baking notes and news from our team.</p></header>{posts.length ? <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">{posts.map(post => <article key={post.id} className="overflow-hidden rounded-2xl border border-border bg-card">{post.coverImageUrl && <div className="aspect-[4/3]"><CmsImage src={post.coverImageUrl} alt={post.title} /></div>}<div className="p-5"><p className="text-xs text-muted-foreground">{post.publishAtUtc ? new Date(post.publishAtUtc).toLocaleDateString() : ""}{post.authorName ? ` · ${post.authorName}` : ""}</p><h2 className="mt-2 text-lg font-semibold"><Link className="hover:text-primary" href={`/blog/${encodeURIComponent(post.slug)}`}>{post.title}</Link></h2>{post.summary && <p className="mt-2 line-clamp-3 text-sm text-muted-foreground">{post.summary}</p>}<Link href={`/blog/${encodeURIComponent(post.slug)}`} className="mt-4 inline-flex min-h-10 items-center text-sm font-semibold text-primary">Read story</Link></div></article>)}</div> : <p className="rounded-2xl border border-dashed p-8 text-center text-sm text-muted-foreground">No stories have been published yet.</p>}</main>;
}
