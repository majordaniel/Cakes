import { NextRequest, NextResponse } from "next/server";

function allowed(method: string, path: string[]) {
  if (method === "GET" && path.length === 2 && path[0] === "me" && ["tenants", "account"].includes(path[1])) return true;
  if (method === "POST" && path.length === 4 && path[0] === "me" && path[1] === "tenants" && /^[0-9a-f-]{36}$/i.test(path[2]) && path[3] === "sso-code") return true;
  if (method === "PUT" && path.length === 2 && path[0] === "me" && path[1] === "account") return true;
  if (method === "DELETE" && path.length === 2 && path[0] === "me" && path[1] === "account") return true;
  if (method === "POST" && path.length === 3 && path[0] === "me" && path[1] === "account" && ["email-verification", "phone-verification", "verify-email", "verify-phone"].includes(path[2])) return true;
  return false;
}

async function proxy(request: NextRequest, context: { params: Promise<{ path: string[] }> }) {
  const { path } = await context.params;
  if (!allowed(request.method, path) || path.some(segment => segment === ".." || segment.includes("\\")))
    return NextResponse.json({ code: "NOT_FOUND" }, { status: 404 });
  const token = request.cookies.get("customer_access_token")?.value;
  if (!token) return NextResponse.json({ code: "LOGIN_REQUIRED" }, { status: 401 });
  const body = request.method === "GET" ? undefined : await request.text();
  const platformHost = process.env.PLATFORM_HOST ?? "localhost";
  const response = await fetch(`${process.env.API_BASE_URL ?? "http://localhost:5080"}/api/v1/hub/${path.map(encodeURIComponent).join("/")}${request.nextUrl.search}`, {
    method: request.method,
    headers: { "X-Tenant-Host": platformHost, Authorization: `Bearer ${token}`,
      ...(process.env.INTERNAL_API_KEY ? { "X-Internal-Api-Key": process.env.INTERNAL_API_KEY } : {}),
      ...(body ? { "content-type": "application/json" } : {}) },
    body, cache: "no-store",
  });
  const payload = response.status === 204 ? null : await response.text();
  return new NextResponse(payload, { status: response.status, headers: { "content-type": response.headers.get("content-type") ?? "application/json", "cache-control": "no-store" } });
}

export const GET = proxy;
export const POST = proxy;
export const PUT = proxy;
export const DELETE = proxy;

