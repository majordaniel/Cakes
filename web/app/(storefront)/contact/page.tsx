import type { Metadata } from "next";
import Link from "next/link";
import { storefrontApi } from "@/lib/api/storefront";
import { CmsRichContent } from "@/components/storefront/cms-rich-content";

export const metadata: Metadata = { title: "Contact us" };

export default async function ContactPage() {
  const [page, home] = await Promise.all([storefrontApi.cmsPage("contact").catch(() => null), storefrontApi.cmsHome().catch(() => null)]);
  const details = home?.siteSettings;
  return <main className="mx-auto grid max-w-6xl gap-8 px-5 py-10 sm:px-8 lg:grid-cols-[1fr_20rem]"><section><p className="editorial-eyebrow">We’re here to help</p><h1 className="mt-2 font-serif text-3xl font-semibold sm:text-4xl">{page?.title ?? "Contact us"}</h1>{page?.bodyHtml ? <CmsRichContent html={page.bodyHtml} /> : <p className="mt-4 text-muted-foreground">Questions about a cake or an order? Reach our team using the details here.</p>}</section><aside className="h-fit space-y-4 rounded-2xl border border-border bg-card p-5"><h2 className="text-lg font-semibold">Get in touch</h2>{details?.contactEmail && <p><span className="block text-xs text-muted-foreground">Email</span><a className="font-medium text-primary hover:underline" href={`mailto:${details.contactEmail}`}>{details.contactEmail}</a></p>}{details?.contactPhone && <p><span className="block text-xs text-muted-foreground">Phone</span><a className="font-medium text-primary hover:underline" href={`tel:${details.contactPhone}`}>{details.contactPhone}</a></p>}{details?.contactAddress && <p><span className="block text-xs text-muted-foreground">Address</span><span>{details.contactAddress}</span></p>}<Link href="/faq" className="inline-flex min-h-11 items-center text-sm font-semibold text-primary hover:underline">Visit our FAQs</Link></aside></main>;
}
