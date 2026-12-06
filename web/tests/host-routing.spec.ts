import { test, expect } from "@playwright/test";
import { NextRequest } from "next/server";
import { middleware } from "../middleware";
import { POST as authPost } from "../app/api/auth/[...path]/route";

test("platform pages are rejected on demo hosts and forwarded on localhost", async () => {
  const tenantRequest = new NextRequest("http://xyz.localhost:3000/platform", {
    headers: { host: "xyz.localhost:3000" },
  });
  const tenantResponse = middleware(tenantRequest);
  expect(tenantResponse.status).toBe(404);

  const masterRequest = new NextRequest("http://localhost:3000/platform", {
    headers: { host: "localhost:3000" },
  });
  const masterResponse = middleware(masterRequest);
  expect(masterResponse.status).not.toBe(404);
});

test("customer session cookies remain host-only between localhost and tenant hosts", async ({ browser }) => {
  const originalFetch = globalThis.fetch;
  globalThis.fetch = async () => new Response(JSON.stringify({ accessToken: "access-token", refreshToken: "refresh-token" }), {
    status: 200,
    headers: { "content-type": "application/json" },
  });

  try {
    const request = new NextRequest("http://localhost:3000/api/auth/customer/login", {
      method: "POST",
      headers: { host: "localhost:3000", "content-type": "application/json" },
      body: JSON.stringify({ email: "customer@example.test", password: "test" }),
    });
    const response = await authPost(request, { params: Promise.resolve({ path: ["customer", "login"] }) });
    expect(response.status).toBe(200);
    const cookies = response.cookies.getAll();
    expect(cookies).toHaveLength(2);
    expect(cookies.every(cookie => !cookie.domain)).toBeTruthy();
    expect(response.headers.getSetCookie().every(value => !/;\s*domain=/i.test(value))).toBeTruthy();

    const context = await browser.newContext();
    await context.addCookies(cookies.map(cookie => ({
      name: cookie.name,
      value: cookie.value,
      url: "http://localhost:3000",
      httpOnly: true,
      sameSite: "Lax" as const,
    })));
    expect((await context.cookies("http://localhost:3000")).map(cookie => cookie.name).sort())
      .toEqual(["customer_access_token", "customer_refresh_token"]);
    let tenantCookieHeader = "";
    await context.route("http://xyz.localhost:3000/**", async route => {
      tenantCookieHeader = route.request().headers().cookie ?? "";
      await route.fulfill({ status: 200, body: "ok" });
    });
    const page = await context.newPage();
    await page.goto("http://xyz.localhost:3000/");
    expect(tenantCookieHeader).toBe("");
    await page.close();
    await context.close();
  } finally {
    globalThis.fetch = originalFetch;
  }
});
