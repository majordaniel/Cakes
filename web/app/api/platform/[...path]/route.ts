import { NextRequest, NextResponse } from "next/server";

async function proxy(request: NextRequest, context: { params: Promise<{ path: string[] }> }) {
  const host = (request.headers.get("x-tenant-host") ?? request.headers.get("host") ?? "localhost")
    .split(",")[0].trim().toLowerCase().replace(/:\d+$/, "").replace(/\.$/, "");
  const platformHost = (process.env.PLATFORM_HOST ?? "localhost").trim().toLowerCase().replace(/:\d+$/, "").replace(/\.$/, "");
  if (host !== platformHost) return NextResponse.json({ code: "NOT_FOUND" }, { status: 404 });

  const currentToken = request.cookies.get("staff_access_token")?.value;
  const originalToken = request.cookies.get("staff_original_access_token")?.value;
  const accessToken = currentToken;
  if (!accessToken) return NextResponse.json({ code: "UNAUTHORIZED" }, { status: 401 });

  const { path } = await context.params;
  const isImpersonationStart = request.method === "POST" && path.length === 2 && path[0] === "security" && path[1] === "impersonation";
  const isImpersonationEnd = request.method === "POST" && path.length === 4 && path[0] === "security" && path[1] === "impersonation" && path[3] === "end";
  const upstreamToken = isImpersonationEnd ? (currentToken ?? originalToken) : accessToken;
  const apiPath = `/api/v1/platform/${path.map(segment => encodeURIComponent(segment)).join("/")}`;
  const contentType = request.headers.get("content-type") ?? "application/json";
  const body = request.method === "GET" || request.method === "HEAD" ? undefined : await request.text();
  const upstream = await fetch(`${process.env.API_BASE_URL ?? "http://localhost:5080"}${apiPath}${request.nextUrl.search}`, {
    method: request.method,
    headers: {
      ...(body ? { "content-type": contentType } : {}),
      Authorization: `Bearer ${upstreamToken}`,
      "X-Tenant-Host": host,
      ...(process.env.INTERNAL_API_KEY ? { "X-Internal-Api-Key": process.env.INTERNAL_API_KEY } : {}),
    },
    body,
    cache: "no-store",
  });
  const responseBody = upstream.status === 204 ? null : await upstream.arrayBuffer();
  const result = new NextResponse(responseBody, {
    status: upstream.status,
    headers: { "content-type": upstream.headers.get("content-type") ?? "application/json", "cache-control": "no-store" },
  });
  if (upstream.ok && isImpersonationStart && responseBody && currentToken) {
    const payload = JSON.parse(new TextDecoder().decode(responseBody)) as { accessToken?: string };
    if (payload.accessToken) {
      const options = { httpOnly: true, secure: process.env.NODE_ENV === "production", sameSite: "lax" as const, path: "/" };
      result.cookies.set("staff_original_access_token", currentToken, { ...options, maxAge: 60 * 15 });
      result.cookies.set("staff_access_token", payload.accessToken, { ...options, maxAge: 60 * 120 });
    }
  }
  if (upstream.ok && isImpersonationEnd) {
    if (originalToken) result.cookies.set("staff_access_token", originalToken, { httpOnly: true, secure: process.env.NODE_ENV === "production", sameSite: "lax", path: "/", maxAge: 60 * 15 });
    result.cookies.delete("staff_original_access_token");
  }
  return result;
}

export const GET = proxy;
export const POST = proxy;
export const PUT = proxy;
export const PATCH = proxy;
