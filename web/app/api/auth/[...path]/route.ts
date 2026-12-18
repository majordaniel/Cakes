import { NextRequest, NextResponse } from "next/server";

const cookieNames = { staff: ["staff_access_token", "staff_refresh_token"], customer: ["customer_access_token", "customer_refresh_token"] } as const;

async function proxy(request: NextRequest, context: { params: Promise<{ path: string[] }> }) {
  const { path } = await context.params;
  const [kind, ...endpoint] = path;
  if (kind !== "staff" && kind !== "customer" && kind !== "admin") return NextResponse.json({ code: "NOT_FOUND" }, { status: 404 });
  if (kind === "customer" && endpoint[0] === "session" && request.method === "GET")
    return NextResponse.json({ authenticated: Boolean(request.cookies.get("customer_access_token")?.value) }, { headers: { "cache-control": "no-store" } });
  if (kind === "admin" && endpoint[0] === "session" && request.method === "GET") {
    const token = request.cookies.get("staff_access_token")?.value;
    try {
      const payload = token?.split(".")[1];
      const claims = payload ? JSON.parse(Buffer.from(payload.replace(/-/g, "+").replace(/_/g, "/"), "base64").toString("utf8")) as Record<string, unknown> : {};
      const value = claims.permission ?? claims.permissions;
      const permissions = Array.isArray(value) ? value.map(String) : typeof value === "string" ? [value] : [];
      return NextResponse.json({ authenticated: Boolean(token), permissions, impersonating: Boolean(claims.impersonation), impersonatedUserId: claims.impersonated_user_id ?? null, impersonationSessionId: claims.impersonation_session_id ?? null, realUserId: claims.real_user_id ?? null }, { headers: { "cache-control": "no-store" } });
    } catch { return NextResponse.json({ authenticated: Boolean(token), permissions: [] }, { headers: { "cache-control": "no-store" } }); }
  }
  if (kind === "admin" && (!endpoint.length || endpoint.some(segment => segment === ".." || segment.includes("\\"))))
    return NextResponse.json({ code: "NOT_FOUND" }, { status: 404 });
  const authKind = kind === "admin" ? "staff" : kind;
  const host = request.headers.get("x-tenant-host") ?? request.headers.get("host") ?? "localhost";
  const incomingContentType = request.headers.get("content-type") ?? "application/json";
  let body: string | ArrayBuffer | undefined = request.method === "GET" ? undefined :
    incomingContentType.toLowerCase().startsWith("multipart/form-data;") ? await request.arrayBuffer() : await request.text();
  if (kind !== "admin" && (endpoint[0] === "refresh" || endpoint[0] === "logout") && request.cookies.get(`${kind}_refresh_token`)) {
    const submitted = body ? JSON.parse(body) as Record<string, unknown> : {};
    submitted.refreshToken = submitted.refreshToken ?? request.cookies.get(`${kind}_refresh_token`)!.value;
    body = JSON.stringify(submitted);
  }
  const adminEndpoint = endpoint[0] === "v1" && endpoint[1] === "admin" ? endpoint.slice(2) : endpoint;
  const isRiderApi = kind === "admin" && endpoint[0] === "v1" && endpoint[1] === "rider";
  const apiPath = kind === "admin"
    ? isRiderApi ? `/api/v1/rider/${endpoint.slice(2).map(encodeURIComponent).join("/")}`
      : `/api/v1/admin/${adminEndpoint.map(encodeURIComponent).join("/")}`
    : `/api/v1/auth/${kind}/${endpoint.map(encodeURIComponent).join("/")}`;
  const accessToken = request.cookies.get(`${authKind}_access_token`)?.value;
  if (kind === "admin" && !accessToken) return NextResponse.json({ code: "UNAUTHORIZED" }, { status: 401 });
  const csrfToken = request.cookies.get("csrf_token")?.value;
  const mutating = !["GET", "HEAD", "OPTIONS"].includes(request.method);
  const establishingSession = endpoint[0] === "login" || endpoint[0] === "register" || endpoint[0] === "exchange" || endpoint[0] === "refresh";
  if (mutating && accessToken && !establishingSession) {
    const origin = request.headers.get("origin");
    const sameOrigin = !origin || new URL(origin).host === request.nextUrl.host;
    if (!csrfToken || !sameOrigin) return NextResponse.json({ code: "CSRF_VALIDATION_FAILED" }, { status: 403 });
  }
  const response = await fetch(`${process.env.API_BASE_URL ?? "http://localhost:5080"}${apiPath}${request.nextUrl.search}`, {
    method: request.method,
    headers: {
      ...(body ? { "content-type": incomingContentType } : {}),
      "X-Tenant-Host": host,
      ...(process.env.INTERNAL_API_KEY ? { "X-Internal-Api-Key": process.env.INTERNAL_API_KEY } : {}),
      ...(accessToken ? { Authorization: `Bearer ${accessToken}` } : {}),
      ...(csrfToken ? { "X-CSRF-Token": csrfToken } : {}),
    },
    body,
    cache: "no-store",
  });
  const contentType = response.headers.get("content-type") ?? "application/json";
  const payload = await response.text();
  let responseBody = payload;
  if (kind !== "admin" && response.ok && (endpoint[0] === "login" || endpoint[0] === "register" || endpoint[0] === "exchange" || endpoint[0] === "refresh")) {
    const session = JSON.parse(payload) as { accessToken?: string; refreshToken?: string };
    if (session?.accessToken && session.refreshToken) {
      responseBody = JSON.stringify({ authenticated: true });
    }
  }
  const result = new NextResponse(response.status === 204 ? null : responseBody, { status: response.status, headers: { "content-type": contentType } });
  if (kind !== "admin" && response.ok && (endpoint[0] === "login" || endpoint[0] === "register" || endpoint[0] === "exchange" || endpoint[0] === "refresh")) {
    const session = JSON.parse(payload) as { accessToken?: string; refreshToken?: string };
    if (session.accessToken && session.refreshToken) {
      const options = { httpOnly: true, secure: process.env.NODE_ENV === "production", sameSite: "lax" as const, path: "/" };
      result.cookies.set(cookieNames[kind][0], session.accessToken, { ...options, maxAge: 60 * 15 });
      result.cookies.set(cookieNames[kind][1], session.refreshToken, { ...options, maxAge: 60 * 60 * 24 * 30 });
      result.headers.set("content-type", "application/json");
      result.headers.set("x-session-established", "true");
      result.cookies.set("csrf_token", crypto.randomUUID(), { httpOnly: false, secure: process.env.NODE_ENV === "production", sameSite: "strict", path: "/", maxAge: 60 * 60 * 24 * 30 });
    }
  }
  if (kind !== "admin" && endpoint[0] === "logout" && response.ok) {
    result.cookies.delete(cookieNames[kind][0]); result.cookies.delete(cookieNames[kind][1]); result.cookies.delete("csrf_token");
  }
  return result;
}

export const POST = proxy;
export const GET = proxy;
export const PUT = proxy;
export const DELETE = proxy;

