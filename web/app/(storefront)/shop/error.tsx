"use client";

export default function ShopError({ reset }: { error: Error & { digest?: string }; reset: () => void }) {
  return <main className="mx-auto grid min-h-72 max-w-xl place-items-center px-5 py-16 text-center"><div role="alert"><h1 className="text-xl font-semibold">The shop is unavailable</h1><p className="mt-2 text-sm text-muted-foreground">Please try again in a moment.</p><button onClick={reset} className="mt-5 min-h-11 rounded-md bg-primary px-5 text-sm font-semibold text-primary-foreground">Try again</button></div></main>;
}
