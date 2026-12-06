import { NextRequest, NextResponse } from "next/server";

async function proxy(request: NextRequest, context: { params: Promise<{ path: string[] }> }) {
  const host = (request.headers.get("x-tenant-host") ?? request.headers.get("host") ?? "localhost")
    .split(",")[0].trim().toLowerCase().replace(/:\d+$/, "").replace(/\.$/, "");
  const platformHost = (process.env.PLATFORM_HOST ?? "localhost").trim().toLowerCase().replace(/:\d+$/, "").replace(/\.$/, "");
  if (host !== platformHost) return NextResponse.json({ code: "NOT_FOUND" }, { status: 404 });

  const accessToken = request.cookies.get("staff_access_token")?.value;
  if (!accessToken) return NextResponse.json({ code: "UNAUTHORIZED" }, { status: 401 });

  const { path } = await context.params;
  const apiPath = `/api/v1/platform/${path.map(segment => encodeURIComponent(segment)).join("/")}`;
  const contentType = request.headers.get("content-type") ?? "application/json";
  const body = request.method === "GET" || request.method === "HEAD" ? undefined : await request.text();
  const upstream = await fetch(`${process.env.API_BASE_URL ?? "http://localhost:5080"}${apiPath}${request.nextUrl.search}`, {
    method: request.method,
    headers: {
      ...(body ? { "content-type": contentType } : {}),
      Authorization: `Bearer ${accessToken}`,
      "X-Tenant-Host": host,
      ...(process.env.INTERNAL_API_KEY ? { "X-Internal-Api-Key": process.env.INTERNAL_API_KEY } : {}),
    },
    body,
    cache: "no-store",
  });
  const responseBody = upstream.status === 204 ? null : await upstream.arrayBuffer();
  return new NextResponse(responseBody, {
    status: upstream.status,
    headers: { "content-type": upstream.headers.get("content-type") ?? "application/json", "cache-control": "no-store" },
  });
}

export const GET = proxy;
export const POST = proxy;
export const PUT = proxy;
export const PATCH = proxy;
