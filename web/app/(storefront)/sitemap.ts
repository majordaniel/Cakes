import type { MetadataRoute } from "next";
import { headers } from "next/headers";
import { storefrontApi } from "@/lib/api/storefront";

export default async function sitemap(): Promise<MetadataRoute.Sitemap> {
  const [host, rows] = await Promise.all([headers().then(value => value.get("x-tenant-host") ?? value.get("host") ?? "localhost"), storefrontApi.cmsSitemap().catch(() => [])]);
  const base = `http://${host.replace(/:\d+$/, "")}`;
  const frequencies = new Set<NonNullable<MetadataRoute.Sitemap[number]["changeFrequency"]>>(["always", "hourly", "daily", "weekly", "monthly", "yearly", "never"]);
  return rows.map(row => ({ url: new URL(row.path, base).toString(), lastModified: row.lastModifiedUtc ? new Date(row.lastModifiedUtc) : undefined,
    changeFrequency: row.changeFrequency && frequencies.has(row.changeFrequency as NonNullable<MetadataRoute.Sitemap[number]["changeFrequency"]>) ? row.changeFrequency as NonNullable<MetadataRoute.Sitemap[number]["changeFrequency"]> : undefined,
    priority: row.priority }));
}
