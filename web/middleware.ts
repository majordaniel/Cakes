import { NextRequest, NextResponse } from "next/server";

const platformHost = normalizeHost(process.env.PLATFORM_HOST ?? "localhost");

function normalizeHost(value: string): string {
  return value.split(",")[0].trim().toLowerCase().replace(/:\d+$/, "").replace(/\.$/, "");
}

export function middleware(request: NextRequest) {
  const host = normalizeHost(request.headers.get("x-forwarded-host") ?? request.headers.get("host") ?? "localhost");
  const requestHeaders = new Headers(request.headers);
  requestHeaders.set("x-tenant-host", host);
  requestHeaders.set("x-platform-context", String(host === platformHost));
  requestHeaders.set("x-pathname", request.nextUrl.pathname);

  const { pathname, search } = request.nextUrl;
  if (host === platformHost && pathname === "/") {
    const destination = request.cookies.has("staff_access_token") ? "/platform" : "/platform/login";
    return NextResponse.rewrite(new URL(destination, request.url));
  }
  if ((pathname === "/platform" || pathname.startsWith("/platform/")) && host !== platformHost) {
    return new NextResponse(null, { status: 404 });
  }

  if (pathname === "/account" || pathname.startsWith("/account/")) {
    if (!request.cookies.has("customer_access_token")) {
      const signIn = new URL("/login", request.url);
      signIn.searchParams.set("returnTo", `${pathname}${search}`);
      return NextResponse.redirect(signIn);
    }
  }
  if (pathname.startsWith("/admin") && pathname !== "/admin/login" && !request.cookies.has("staff_access_token")) {
    const signIn = new URL("/admin/login", request.url);
    signIn.searchParams.set("returnTo", `${pathname}${search}`);
    return NextResponse.redirect(signIn);
  }
  if (pathname.startsWith("/platform") && pathname !== "/platform/login" && !request.cookies.has("staff_access_token")) {
    const signIn = new URL("/platform/login", request.url);
    signIn.searchParams.set("returnTo", `${pathname}${search}`);
    return NextResponse.redirect(signIn);
  }

  return NextResponse.next({ request: { headers: requestHeaders } });
}

export const config = { matcher: ["/((?!_next/static|_next/image|favicon.ico|.*\\.).*)"] };
