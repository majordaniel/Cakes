import Link from "next/link";
import { AlertCircle, CakeSlice, SearchX } from "lucide-react";

export function StoreLoading({ label = "Loading the store…" }: { label?: string }) {
  return <div role="status" className="mx-auto grid min-h-72 max-w-7xl place-items-center px-5 py-16 text-center text-sm text-muted-foreground">
    <div><span className="mx-auto mb-3 block h-10 w-10 animate-pulse rounded-full bg-secondary" /><span>{label}</span></div>
  </div>;
}

export function StoreEmpty({ title, description, href = "/shop", action = "Browse the shop" }: {
  title: string; description: string; href?: string; action?: string;
}) {
  return <div className="grid min-h-72 place-items-center rounded-2xl border border-dashed bg-card px-6 py-12 text-center">
    <div className="max-w-sm"><SearchX className="mx-auto h-9 w-9 text-muted-foreground" aria-hidden="true" />
      <h2 className="mt-4 text-lg font-semibold">{title}</h2><p className="mt-2 text-sm text-muted-foreground">{description}</p>
      <Link href={href} className="mt-5 inline-flex min-h-10 items-center rounded-md bg-primary px-4 text-sm font-medium text-primary-foreground">{action}</Link>
    </div>
  </div>;
}

export function StoreError({ message = "We couldn’t load the store just now. Please try again." }: { message?: string }) {
  return <div role="alert" className="mx-auto flex min-h-64 max-w-2xl items-center justify-center px-5 py-12 text-center">
    <div><AlertCircle className="mx-auto h-9 w-9 text-destructive" aria-hidden="true" /><h1 className="mt-4 text-xl font-semibold">Something went wrong</h1><p className="mt-2 text-sm text-muted-foreground">{message}</p>
      <a href="" className="mt-5 inline-flex min-h-10 items-center rounded-md border px-4 text-sm font-medium">Try again</a>
    </div>
  </div>;
}

export function CakePlaceholder({ className = "" }: { className?: string }) {
  return <div className={`cake-placeholder grid h-full w-full place-items-center ${className}`}>
    <CakeSlice className="h-12 w-12" strokeWidth={1.2} aria-hidden="true" />
  </div>;
}
