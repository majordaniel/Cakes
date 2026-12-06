import Link from "next/link";

export function AccessDenied() {
  return <section className="mx-auto max-w-xl rounded-xl border bg-card p-8 text-center"><p className="text-sm font-medium text-destructive">Permission required</p><h1 className="mt-2 text-2xl font-semibold">You can’t access this workspace</h1><p className="mt-2 text-sm text-muted-foreground">Ask a business owner to grant the permission needed for this page.</p><Link href="/admin" className="mt-5 inline-flex rounded-md border px-4 py-2 text-sm hover:bg-accent">Back to admin</Link></section>;
}
