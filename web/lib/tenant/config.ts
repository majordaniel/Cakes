import { headers } from "next/headers";
import { getStoreConfig } from "@/lib/api/server";

export type StoreConfig = Awaited<ReturnType<typeof getStoreConfig>>;

export async function loadStoreConfig(): Promise<StoreConfig | null> {
  const host = (await headers()).get("x-tenant-host") ?? "localhost";
  try { return await getStoreConfig(host); } catch { return null; }
}
