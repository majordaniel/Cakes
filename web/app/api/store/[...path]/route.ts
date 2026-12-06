import { NextRequest, NextResponse } from "next/server";
import { randomBytes } from "node:crypto";

function isAllowed(method: string, path: string[]) {
  if (method === "GET" && path[0] === "assets" && path[1] === "uploads" && path[2] === "tenants") return true;
  if (method === "GET" && path.length === 1 && path[0] === "categories") return true;
  if (method === "GET" && path.length === 1 && path[0] === "products") return true;
  if (method === "GET" && path.length === 2 && path[0] === "products") return true;
  if (method === "POST" && path.length === 3 && path[0] === "products" && path[2] === "price-quote") return true;
  if (method === "GET" && path.length === 2 && path[0] === "branches" && path[1] === "options") return true;
  if (method === "POST" && path.length === 2 && path[0] === "delivery" && path[1] === "quote") return true;
  if (method === "POST" && path.length === 1 && path[0] === "checkout") return true;
  if (method === "GET" && path.length === 1 && path[0] === "availability") return true;
  if (method === "GET" && path.length === 2 && path[0] === "me" && path[1] === "dashboard") return true;
  if (method === "GET" && path.length === 2 && path[0] === "me" && ["profile", "preferences", "addresses", "special-dates", "reviews", "support-tickets", "notifications", "export"].includes(path[1])) return true;
  if (method === "PUT" && path.length === 2 && path[0] === "me" && ["profile", "preferences"].includes(path[1])) return true;
  if (method === "PUT" && path.length === 3 && path[0] === "me" && path[1] === "security" && path[2] === "two-factor") return true;
  if (method === "POST" && path.length === 2 && path[0] === "me" && ["change-password", "verify-email", "verify-phone", "leave"].includes(path[1])) return true;
  if (method === "POST" && path.length === 3 && path[0] === "me" && path[1] === "security" && path[2] === "two-factor") return true;
  if (method === "POST" && path.length === 4 && path[0] === "me" && path[1] === "security" && path[2] === "two-factor" && path[3] === "code") return true;
  if (method === "POST" && path.length === 2 && path[0] === "me" && ["addresses", "special-dates", "reviews", "support-tickets"].includes(path[1])) return true;
  if ((method === "PUT" || method === "DELETE") && path.length === 3 && path[0] === "me" && ["addresses", "special-dates"].includes(path[1]) && /^[0-9a-f-]{36}$/i.test(path[2])) return true;
  if (method === "POST" && path.length === 4 && path[0] === "me" && path[1] === "support-tickets" && /^[0-9a-f-]{36}$/i.test(path[2]) && path[3] === "messages") return true;
  if (method === "POST" && path.length === 4 && path[0] === "me" && path[1] === "notifications" && /^[0-9a-f-]{36}$/i.test(path[2]) && path[3] === "read") return true;
  if (method === "GET" && path.length === 2 && path[0] === "me" && path[1] === "orders") return true;
  if (method === "GET" && path.length === 3 && path[0] === "me" && path[1] === "orders" && /^[0-9a-f-]{36}$/i.test(path[2])) return true;
  if (path[0] === "me" && path.length === 4 && path[1] === "orders" && /^[0-9a-f-]{36}$/i.test(path[2]) &&
      ((method === "POST" && ["cancel", "cancellation-request", "change-request", "pay", "confirm-receipt", "report-issue", "reorder"].includes(path[3])) ||
       (method === "GET" && path[3] === "cancellation-quote"))) return true;
  if (method === "POST" && path.length === 4 && path[0] === "me" && path[1] === "payments" && /^[0-9a-f-]{36}$/i.test(path[2]) && path[3] === "proof") return true;
  if (method === "GET" && path.length === 2 && path[0] === "me" && ["transactions", "wallet", "special-dates"].includes(path[1])) return true;
  if (method === "POST" && path.length === 3 && path[0] === "me" && path[1] === "wallet" && path[2] === "top-up") return true;
  if (method === "POST" && path.length === 2 && path[0] === "me" && path[1] === "reviews") return true;
  if (method === "GET" && path.length === 3 && path[0] === "me" && path[1] === "transactions" && /^[0-9a-f-]{36}$/i.test(path[2])) return true;
  if (method === "GET" && path.length === 4 && path[0] === "me" && path[1] === "transactions" && /^[0-9a-f-]{36}$/i.test(path[2]) && path[3] === "receipt") return true;
  if (method === "GET" && path.length === 4 && path[0] === "payments" && path[1] === "orders" && /^[0-9a-f-]{36}$/i.test(path[2]) && path[3] === "documents") return true;
  if (method === "GET" && path.length === 2 && path[0] === "orders" && path[1] === "track") return true;
  if (path[0] === "payments" && path.length === 2 && path[1] === "initiate" && method === "POST") return true;
  if (path[0] === "payments" && path.length === 3 && path[1] === "bank-transfer" && path[2] === "instructions" && method === "GET") return true;
  if (path[0] === "payments" && path.length === 3 && path[1] === "bank-transfer" && path[2] === "proof" && method === "POST") return true;
  if (path[0] === "payments" && path.length === 3 && path[1] === "orders" && /^[0-9a-f-]{36}$/i.test(path[2]) && method === "GET") return true;
  if (path[0] === "payments" && path.length === 4 && path[1] === "orders" && /^[0-9a-f-]{36}$/i.test(path[2]) && path[3] === "documents" && method === "GET") return true;
  if (path[0] === "cart" && path.length === 1 && ["GET", "POST", "PUT", "DELETE"].includes(method)) return true;
  if (path[0] === "cart" && path.length === 2 && path[1] === "merge" && method === "POST") return true;
  if (path[0] === "cart" && path.length === 3 && path[1] === "items" && /^[0-9a-f-]{36}$/i.test(path[2]) &&
      (method === "PUT" || method === "DELETE")) return true;
  return false;
}

async function proxy(request: NextRequest, context: { params: Promise<{ path: string[] }> }) {
  const { path } = await context.params;
  if (!isAllowed(request.method, path) || path.some(segment => segment === ".." || segment.includes("\\")))
    return NextResponse.json({ code: "NOT_FOUND" }, { status: 404 });

  const host = request.headers.get("x-tenant-host") ?? request.headers.get("host") ?? "localhost";
  const isCart = path[0] === "cart" || path[0] === "checkout" || path[0] === "payments";
  const isCustomerPortal = path[0] === "me";
  const existingCartToken = request.cookies.get("cart_token")?.value;
  const cartToken = isCart ? existingCartToken ?? randomBytes(32).toString("base64url") : undefined;
  const customerAccessToken = isCart || isCustomerPortal ? request.cookies.get("customer_access_token")?.value : undefined;
  const isMultipart = request.headers.get("content-type")?.startsWith("multipart/form-data") ?? false;
  const body = request.method === "GET" ? undefined : isMultipart ? await request.arrayBuffer() : await request.text();
  const isAsset = path[0] === "assets";
  const apiPath = isAsset
    ? `/${path.slice(1).map(encodeURIComponent).join("/")}`
    : `/api/v1/store/${path.map(encodeURIComponent).join("/")}`;
  const response = await fetch(`${process.env.API_BASE_URL ?? "http://localhost:5080"}${apiPath}${request.nextUrl.search}`, {
    method: request.method,
    headers: {
      "X-Tenant-Host": host,
      ...(process.env.INTERNAL_API_KEY ? { "X-Internal-Api-Key": process.env.INTERNAL_API_KEY } : {}),
      ...(cartToken ? { "X-Cart-Token": cartToken } : {}),
      ...(customerAccessToken ? { Authorization: `Bearer ${customerAccessToken}` } : {}),
      ...(body ? { "content-type": request.headers.get("content-type") ?? "application/json" } : {}),
      ...(request.headers.get("idempotency-key") ? { "Idempotency-Key": request.headers.get("idempotency-key")! } : {}),
    },
    body,
    cache: "no-store",
  });
  const contentType = response.headers.get("content-type") ?? "application/json";
  const responseBody = response.status === 204 ? null : contentType.includes("application/pdf") ? await response.arrayBuffer() : await response.text();
  const result = new NextResponse(responseBody, {
    status: response.status,
    headers: { "content-type": contentType, "cache-control": isAsset ? "public, max-age=86400, immutable" : "no-store" },
  });
  if (isCart && cartToken && !existingCartToken) {
    result.cookies.set("cart_token", cartToken, {
      httpOnly: true,
      secure: process.env.NODE_ENV === "production",
      sameSite: "lax",
      path: "/api/store",
      maxAge: 60 * 60 * 24 * 30,
    });
  }
  return result;
}

export const GET = proxy;
export const POST = proxy;
export const PUT = proxy;
export const DELETE = proxy;

