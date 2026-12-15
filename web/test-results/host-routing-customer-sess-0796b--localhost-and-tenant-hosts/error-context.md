# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: host-routing.spec.ts >> customer session cookies remain host-only between localhost and tenant hosts
- Location: tests\host-routing.spec.ts:20:5

# Error details

```
Error: expect(received).toHaveLength(expected)

Expected length: 2
Received length: 3
Received array:  [{"expires": 2026-12-15T19:37:56.995Z, "httpOnly": true, "maxAge": 900, "name": "customer_access_token", "path": "/", "sameSite": "lax", "secure": false, "value": "access-token"}, {"expires": 2027-01-14T19:22:56.997Z, "httpOnly": true, "maxAge": 2592000, "name": "customer_refresh_token", "path": "/", "sameSite": "lax", "secure": false, "value": "refresh-token"}, {"expires": 2027-01-14T19:22:56.999Z, "httpOnly": false, "maxAge": 2592000, "name": "csrf_token", "path": "/", "sameSite": "strict", "secure": false, "value": "01c6c46d-9326-4a68-b385-fa947b5f9e75"}]
```

# Test source

```ts
  1  | import { test, expect } from "@playwright/test";
  2  | import { NextRequest } from "next/server";
  3  | import { middleware } from "../middleware";
  4  | import { POST as authPost } from "../app/api/auth/[...path]/route";
  5  | 
  6  | test("platform pages are rejected on demo hosts and forwarded on localhost", async () => {
  7  |   const tenantRequest = new NextRequest("http://xyz.localhost:3000/platform", {
  8  |     headers: { host: "xyz.localhost:3000" },
  9  |   });
  10 |   const tenantResponse = middleware(tenantRequest);
  11 |   expect(tenantResponse.status).toBe(404);
  12 | 
  13 |   const masterRequest = new NextRequest("http://localhost:3000/platform", {
  14 |     headers: { host: "localhost:3000" },
  15 |   });
  16 |   const masterResponse = middleware(masterRequest);
  17 |   expect(masterResponse.status).not.toBe(404);
  18 | });
  19 | 
  20 | test("customer session cookies remain host-only between localhost and tenant hosts", async ({ browser }) => {
  21 |   const originalFetch = globalThis.fetch;
  22 |   globalThis.fetch = async () => new Response(JSON.stringify({ accessToken: "access-token", refreshToken: "refresh-token" }), {
  23 |     status: 200,
  24 |     headers: { "content-type": "application/json" },
  25 |   });
  26 | 
  27 |   try {
  28 |     const request = new NextRequest("http://localhost:3000/api/auth/customer/login", {
  29 |       method: "POST",
  30 |       headers: { host: "localhost:3000", "content-type": "application/json" },
  31 |       body: JSON.stringify({ email: "customer@example.test", password: "test" }),
  32 |     });
  33 |     const response = await authPost(request, { params: Promise.resolve({ path: ["customer", "login"] }) });
  34 |     expect(response.status).toBe(200);
  35 |     const cookies = response.cookies.getAll();
> 36 |     expect(cookies).toHaveLength(2);
     |                     ^ Error: expect(received).toHaveLength(expected)
  37 |     expect(cookies.every(cookie => !cookie.domain)).toBeTruthy();
  38 |     expect(response.headers.getSetCookie().every(value => !/;\s*domain=/i.test(value))).toBeTruthy();
  39 | 
  40 |     const context = await browser.newContext();
  41 |     await context.addCookies(cookies.map(cookie => ({
  42 |       name: cookie.name,
  43 |       value: cookie.value,
  44 |       url: "http://localhost:3000",
  45 |       httpOnly: true,
  46 |       sameSite: "Lax" as const,
  47 |     })));
  48 |     expect((await context.cookies("http://localhost:3000")).map(cookie => cookie.name).sort())
  49 |       .toEqual(["customer_access_token", "customer_refresh_token"]);
  50 |     let tenantCookieHeader = "";
  51 |     await context.route("http://xyz.localhost:3000/**", async route => {
  52 |       tenantCookieHeader = route.request().headers().cookie ?? "";
  53 |       await route.fulfill({ status: 200, body: "ok" });
  54 |     });
  55 |     const page = await context.newPage();
  56 |     await page.goto("http://xyz.localhost:3000/");
  57 |     expect(tenantCookieHeader).toBe("");
  58 |     await page.close();
  59 |     await context.close();
  60 |   } finally {
  61 |     globalThis.fetch = originalFetch;
  62 |   }
  63 | });
  64 | 
```