import Link from "next/link";
import { CheckoutSuccessCleanup } from "@/components/storefront/checkout/checkout-success-cleanup";

export default async function CheckoutSuccessPage({ searchParams }: { searchParams: Promise<{ orderId?: string; orderNumber?: string; payment?: string }> }) {
  const params = await searchParams;
  const pending = params.payment === "pending";
  return <><CheckoutSuccessCleanup /><main className="mx-auto grid min-h-[60vh] max-w-2xl place-items-center px-5 py-16 text-center"><section className="w-full space-y-5 rounded-2xl border bg-card p-8 shadow-sm"><p className="text-sm font-semibold uppercase tracking-wider text-primary">{pending ? "Transfer submitted" : "Order placed"}</p><h1 className="text-3xl font-semibold">{pending ? "We’re checking your payment proof" : "Thank you for your order"}</h1><p className="text-muted-foreground">{params.orderNumber ? `Your order number is ${params.orderNumber}.` : "Your order is on its way to the bakery team."} {pending ? "We’ll confirm your order after the transfer is reviewed." : "We’ll send updates as it moves through the bakery."}</p><div className="flex flex-col justify-center gap-3 sm:flex-row"><Link href={params.orderId ? `/account/orders/${encodeURIComponent(params.orderId)}` : "/account/orders"} className="rounded-md bg-primary px-5 py-3 text-sm font-semibold text-primary-foreground">View in your dashboard</Link><Link href="/shop" className="rounded-md border px-5 py-3 text-sm font-medium">Continue shopping</Link></div></section></main></>;
}
