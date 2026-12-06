import type { Metadata } from "next";
import { storefrontApi } from "@/lib/api/storefront";
import { CmsRichContent } from "@/components/storefront/cms-rich-content";

export const metadata: Metadata = { title: "Frequently asked questions" };

export default async function FaqPage() {
  const [faqs, home] = await Promise.all([storefrontApi.cmsFaqs().catch(() => []), storefrontApi.cmsHome().catch(() => null)]);
  return <main className="mx-auto max-w-4xl space-y-6 px-5 py-10 sm:px-8"><header><p className="editorial-eyebrow">Helpful answers</p><h1 className="mt-2 font-serif text-3xl font-semibold sm:text-4xl">Frequently asked questions</h1><p className="mt-3 text-sm text-muted-foreground">Answers from {home?.siteSettings.contactAddress ?? "our bakery team"}.</p></header>{faqs.length ? <div className="space-y-3">{faqs.map(faq => <details key={faq.id} className="group rounded-2xl border border-border bg-card p-5"><summary className="min-h-11 cursor-pointer list-none pr-8 font-semibold marker:hidden focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring">{faq.question}<span aria-hidden="true" className="float-right text-primary group-open:rotate-45">＋</span></summary><CmsRichContent html={faq.answerHtml} /></details>)}</div> : <p className="rounded-2xl border border-dashed p-8 text-center text-sm text-muted-foreground">We have not published FAQs yet. Contact our team and we’ll be happy to help.</p>}</main>;
}
