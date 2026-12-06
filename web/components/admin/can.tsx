import { cookies } from "next/headers";

function decodePayload(token: string): { permission?: string | string[] } | null {
  try {
    const payload = token.split(".")[1];
    return JSON.parse(Buffer.from(payload.replace(/-/g, "+").replace(/_/g, "/"), "base64").toString("utf8")) as { permission?: string | string[] };
  } catch { return null; }
}

export async function Can({ permission, children, fallback = null }: { permission: string; children: React.ReactNode; fallback?: React.ReactNode }) {
  const token = (await cookies()).get("staff_access_token")?.value;
  const permissions = token ? decodePayload(token)?.permission : undefined;
  if (!permissions || !(Array.isArray(permissions) ? permissions : [permissions]).includes(permission)) return fallback;
  return <>{children}</>;
}

export async function CanAny({ permissions: required, children, fallback = null }: { permissions: string[]; children: React.ReactNode; fallback?: React.ReactNode }) {
  const token = (await cookies()).get("staff_access_token")?.value;
  const permissions = token ? decodePayload(token)?.permission : undefined;
  const granted = !permissions ? [] : Array.isArray(permissions) ? permissions : [permissions];
  if (!required.some(permission => granted.includes(permission))) return fallback;
  return <>{children}</>;
}

export async function getStaffPermissions(): Promise<string[]> {
  const token = (await cookies()).get("staff_access_token")?.value;
  const permissions = token ? decodePayload(token)?.permission : undefined;
  return !permissions ? [] : Array.isArray(permissions) ? permissions : [permissions];
}
