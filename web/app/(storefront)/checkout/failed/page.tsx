import Link from "next/link";

export default async function CheckoutFailedPage({ searchParams }: { searchParams: Promise<{ orderId?: string; reason?: string }> }) {
  const params = await searchParams;
  return <main className="mx-auto grid min-h-[60vh] max-w-2xl place-items-center px-5 py-16 text-center"><section className="w-full space-y-5 rounded-2xl border bg-card p-8 shadow-sm"><p className="text-sm font-semibold uppercase tracking-wider text-destructive">Payment not completed</p><h1 className="text-3xl font-semibold">Your order is still saved</h1><p className="text-muted-foreground">The payment was cancelled or could not be confirmed. You can return to checkout and retry with the same order.</p><div className="flex flex-col justify-center gap-3 sm:flex-row"><Link href={`/checkout${params.orderId ? `?orderId=${encodeURIComponent(params.orderId)}&step=payment` : ""}`} className="rounded-md bg-primary px-5 py-3 text-sm font-semibold text-primary-foreground">Return to payment</Link><Link href="/cart" className="rounded-md border px-5 py-3 text-sm font-medium">Review cart</Link></div><span className="sr-only">{params.reason ?? ""}</span></section></main>;
}
