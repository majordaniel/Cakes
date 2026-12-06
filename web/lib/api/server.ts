import "server-only";
import type { paths } from "@/lib/api/generated/schema";

type StoreConfig = paths["/api/v1/store/config"]["get"]["responses"][200]["content"]["application/json"];

export async function getStoreConfig(host: string): Promise<StoreConfig> {
  const base = process.env.API_BASE_URL ?? "http://localhost:5080";
  const response = await fetch(`${base}/api/v1/store/config`, {
    headers: { "X-Tenant-Host": host, ...(process.env.INTERNAL_API_KEY ? { "X-Internal-Api-Key": process.env.INTERNAL_API_KEY } : {}) },
    cache: "no-store",
  });
  if (!response.ok) throw new Error(`Store config request failed (${response.status})`);
  return response.json() as Promise<StoreConfig>;
}

