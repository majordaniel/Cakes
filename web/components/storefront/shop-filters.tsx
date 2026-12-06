"use client";

import { useState, type FormEvent } from "react";
import { useRouter } from "next/navigation";
import type { StoreCategory } from "@/lib/api/storefront";

function flatten(categories: StoreCategory[], depth = 0): { category: StoreCategory; depth: number }[] {
  return categories.flatMap(category => [
    { category, depth },
    ...flatten(category.children ?? [], depth + 1),
  ]);
}

export function ShopFilters({
  categories,
  selectedCategories,
  path,
  current,
  priceCeiling,
}: {
  categories: StoreCategory[];
  selectedCategories: string[];
  path: string;
  current: Record<string, string>;
  priceCeiling: number;
}) {
  const router = useRouter();
  const [selected, setSelected] = useState<string[]>(selectedCategories);
  const [minimum, setMinimum] = useState(Number(current.minPrice ?? 0));
  const [maximum, setMaximum] = useState(Number(current.maxPrice ?? priceCeiling));
  const [search, setSearch] = useState(current.search ?? "");
  const [sort, setSort] = useState(current.sort ?? "name");
  const allCategories = flatten(categories);
  const ceiling = Math.max(priceCeiling, Number(current.maxPrice ?? 0), 1000);

  function toggleCategory(id: string) {
    setSelected(values => values.includes(id) ? values.filter(value => value !== id) : [...values, id]);
  }

  function applyFilters(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const values = new FormData(event.currentTarget);
    const activeCategories = values.getAll("categories").map(String);
    const minimumValue = Number(values.get("minPrice") ?? 0);
    const maximumValue = Number(values.get("maxPrice") ?? ceiling);
    const searchValue = String(values.get("search") ?? "").trim();
    const sortValue = String(values.get("sort") ?? "name");
    const params = new URLSearchParams();
    for (const [key, value] of Object.entries(current)) {
      if (["categories", "minPrice", "maxPrice", "search", "sort", "page"].includes(key) || !value) continue;
      params.set(key, value);
    }
    if (activeCategories.length) params.set("categories", activeCategories.join(","));
    else if (path.startsWith("/category/")) params.set("categories", "");
    else params.delete("categories");
    if (minimumValue > 0) params.set("minPrice", String(minimumValue));
    else params.delete("minPrice");
    if (maximumValue < ceiling) params.set("maxPrice", String(maximumValue));
    if (searchValue) params.set("search", searchValue);
    if (sortValue !== "name") params.set("sort", sortValue);
    else params.delete("sort");
    router.push(`${path}${params.size ? `?${params.toString()}` : ""}`, { scroll: false });
  }

  return <form onSubmit={applyFilters} className="rounded-2xl border border-border bg-card p-4 shadow-[var(--shadow-soft)] sm:p-5">
    <div className="mb-5 grid gap-3">
      <label className="block space-y-1.5 text-xs font-semibold">Search products
        <input name="search" value={search} onChange={event => setSearch(event.target.value)} placeholder="Try chocolate, birthday…" className="h-11 w-full rounded-xl border bg-background px-3 text-sm font-normal outline-none focus:ring-2 focus:ring-ring" />
      </label>
      <label className="block space-y-1.5 text-xs font-semibold">Sort by
      <select name="sort" value={sort} onChange={event => setSort(event.target.value)} className="h-11 w-full rounded-xl border bg-background px-3 text-sm font-normal outline-none focus:ring-2 focus:ring-ring">
          <option value="name">Name</option><option value="newest">Newest</option><option value="price-asc">Price: low to high</option><option value="price-desc">Price: high to low</option>
        </select>
      </label>
    </div>
    <div className="mb-3 flex items-center justify-between border-t border-border pt-4"><h2 className="font-serif text-lg font-semibold">Filters</h2><button type="button" onClick={() => { setSelected([]); setMinimum(0); setMaximum(ceiling); setSearch(""); setSort("name"); router.push(path); }} className="min-h-10 px-2 text-xs font-semibold text-primary hover:underline">Clear all</button></div>
    <div className="grid gap-5">
        <fieldset className="space-y-1.5 border-b border-border pb-4"><legend className="mb-2 text-sm font-semibold">Categories</legend>
          {allCategories.length === 0 ? <p className="text-sm text-muted-foreground">No categories yet.</p> : allCategories.map(({ category, depth }) => <label key={category.id} className="flex min-h-10 items-center gap-2.5 rounded-lg px-1 text-sm hover:bg-secondary/70" style={{ paddingLeft: `${depth * 14}px` }}>
            <input type="checkbox" name="categories" value={category.id} checked={selected.includes(category.id)} onChange={() => toggleCategory(category.id)} className="h-4 w-4 accent-primary" />{category.name}
          </label>)}
        </fieldset>
        <fieldset className="space-y-3"><legend className="text-sm font-semibold">Price range</legend>
          <div className="flex justify-between text-xs text-muted-foreground"><span>₦{minimum.toLocaleString("en-NG")}</span><span>₦{maximum.toLocaleString("en-NG")}</span></div>
          <div className="grid gap-2"><input aria-label="Minimum price" type="range" min="0" max={ceiling} step="500" value={Math.min(minimum, maximum)} onChange={event => setMinimum(Math.min(Number(event.target.value), maximum))} className="w-full accent-primary" />
            <input aria-label="Maximum price" type="range" min="0" max={ceiling} step="500" value={Math.max(maximum, minimum)} onChange={event => setMaximum(Math.max(Number(event.target.value), minimum))} className="w-full accent-primary" /></div>
          <div className="grid grid-cols-2 gap-2"><label className="text-xs text-muted-foreground">From<input name="minPrice" type="number" min="0" max={maximum} value={minimum} onChange={event => setMinimum(Math.min(Number(event.target.value), maximum))} className="mt-1 h-11 w-full rounded-xl border bg-background px-2 text-sm text-foreground" /></label>
            <label className="text-xs text-muted-foreground">To<input name="maxPrice" type="number" min={minimum} max={ceiling} value={maximum} onChange={event => setMaximum(Math.max(Number(event.target.value), minimum))} className="mt-1 h-11 w-full rounded-xl border bg-background px-2 text-sm text-foreground" /></label></div>
        </fieldset>
      </div>
      <button type="submit" className="mt-5 min-h-11 w-full rounded-xl bg-primary px-4 text-sm font-semibold text-primary-foreground shadow-sm hover:brightness-95">Apply filters</button>
  </form>;
}
