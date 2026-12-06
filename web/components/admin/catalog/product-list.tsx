"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { adminApi } from "@/lib/api/admin";
import type { Product } from "@/lib/api/admin-types";
import { DataState, inputClass } from "@/components/admin/data-state";

export function ProductList() {
  const [items, setItems] = useState<Product[]>([]); const [loading, setLoading] = useState(true); const [error, setError] = useState<string | null>(null); const [search, setSearch] = useState("");
  async function load(q = "") { setLoading(true); try { const result = await adminApi.products(q); setItems(result.items); setError(null); } catch (e) { setError(e instanceof Error ? e.message : "Could not load products."); } finally { setLoading(false); } }
  useEffect(() => { let live = true; void adminApi.products().then(result => { if (live) setItems(result.items); }).catch(e => { if (live) setError(e instanceof Error ? e.message : "Could not load products."); }).finally(() => { if (live) setLoading(false); }); return () => { live = false; }; }, []);
  return <section className="space-y-6"><div className="flex flex-wrap items-end justify-between gap-3"><div><p className="text-sm font-medium text-primary">Catalog</p><h1 className="mt-1 text-3xl font-semibold">Products</h1><p className="mt-2 text-sm text-muted-foreground">Products, pricing and branch availability.</p></div><Link href="/admin/products/new" className="rounded-md bg-primary px-4 py-2 text-sm font-medium text-primary-foreground">New product</Link></div>
    <form onSubmit={e => { e.preventDefault(); void load(search); }} className="flex gap-2"><label className="sr-only" htmlFor="product-search">Search products</label><input id="product-search" className={`${inputClass} max-w-md`} placeholder="Search by name or SKU" value={search} onChange={e => setSearch(e.target.value)} /><button className="rounded-md border bg-card px-4 text-sm">Search</button></form>
    <DataState loading={loading} error={error} empty={items.length === 0} emptyTitle={search ? "No matching products" : "No products yet"}><div className="overflow-x-auto rounded-xl border bg-card"><table className="w-full min-w-[42rem] text-left text-sm"><thead className="bg-muted/60"><tr><th className="p-3">Product</th><th className="p-3">SKU</th><th className="p-3">Base price</th><th className="p-3">Status</th><th className="p-3" /></tr></thead><tbody>{items.map(product => <tr className="border-t" key={product.id}><td className="p-3"><div className="font-medium">{product.name}</div><div className="text-xs text-muted-foreground">/{product.slug}</div></td><td className="p-3">{product.sku ?? "—"}</td><td className="p-3">{product.basePrice.toLocaleString()}</td><td className="p-3">{product.isActive ? "Active" : "Inactive"}</td><td className="p-3 text-right"><Link className="rounded-md border px-3 py-2 hover:bg-accent" href={`/admin/products/${product.id}`}>Edit</Link></td></tr>)}</tbody></table></div></DataState>
  </section>;
}
