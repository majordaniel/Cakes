# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: demo-storefronts.spec.ts >> XYZ and ABC local storefronts show their own distinct products and filters
- Location: tests\demo-storefronts.spec.ts:6:5

# Error details

```
Error: expect(locator).toBeVisible() failed

Locator: getByRole('heading', { name: /All cakes and pastries from XYZ Cakes & Pastries/ })
Expected: visible
Timeout: 15000ms
Error: element(s) not found

Call log:
  - Expect "toBeVisible" getByRole('heading', { name: /All cakes and pastries from XYZ Cakes & Pastries/ }) with timeout 15000ms
  - waiting for getByRole('heading', { name: /All cakes and pastries from XYZ Cakes & Pastries/ })

```

```yaml
- banner:
  - link "CakeShop":
    - /url: /
  - navigation:
    - link "Shop":
      - /url: /shop
    - link "Cart, 0 items":
      - /url: /cart
      - text: Cart 0
    - link "Sign in":
      - /url: /login
- status: Preparing your storefront…
```

# Test source

```ts
  1  | import { test, expect } from "@playwright/test";
  2  | 
  3  | const apiBase = process.env.DEMO_API_BASE_URL ?? "http://127.0.0.1:5080";
  4  | const internalKey = process.env.INTERNAL_API_KEY ?? "CakeShop_Local_Internal_Api_Key_2026_ChangeMe!";
  5  | 
  6  | test("XYZ and ABC local storefronts show their own distinct products and filters", async ({ request, browser }) => {
  7  |   test.setTimeout(180_000);
  8  |   const getCatalog = (host: string) => request.get(`${apiBase}/api/v1/store/products?page=1&pageSize=100`, {
  9  |     headers: { "X-Tenant-Host": host, "X-Internal-Api-Key": internalKey },
  10 |   });
  11 |   let xyzResponse;
  12 |   let abcResponse;
  13 |   try {
  14 |     [xyzResponse, abcResponse] = await Promise.all([getCatalog("xyz.localhost"), getCatalog("abc.localhost")]);
  15 |   } catch {
  16 |     test.skip(true, "Requires the local API and seeded SQL database from scripts/dev-up.");
  17 |     return;
  18 |   }
  19 |   if (!xyzResponse.ok() || !abcResponse.ok()) {
  20 |     test.skip(true, "Requires the local API and seeded SQL database from scripts/dev-up.");
  21 |     return;
  22 |   }
  23 | 
  24 |   const xyz = await xyzResponse.json() as { total: number; items: { name: string }[] };
  25 |   const abc = await abcResponse.json() as { total: number; items: { name: string }[] };
  26 |   expect(xyz.total).toBeGreaterThanOrEqual(24);
  27 |   expect(abc.total).toBeGreaterThanOrEqual(24);
  28 |   expect(xyz.items.map(product => product.name)).not.toEqual(abc.items.map(product => product.name));
  29 | 
  30 |   const context = await browser.newContext();
  31 |   const xyzPage = await context.newPage();
  32 |   await xyzPage.goto("http://xyz.localhost:3000/", { waitUntil: "domcontentloaded" });
> 33 |   await expect(xyzPage.getByRole("heading", { name: /All cakes and pastries from XYZ Cakes & Pastries/ })).toBeVisible();
     |                                                                                                            ^ Error: expect(locator).toBeVisible() failed
  34 |   await expect(xyzPage.getByRole("heading", { name: /XYZ / }).first()).toBeVisible();
  35 |   await expect(xyzPage.getByText("ABC Bakery & Confectionery", { exact: false })).toHaveCount(0);
  36 |   await xyzPage.goto("http://xyz.localhost:3000/shop", { waitUntil: "domcontentloaded" });
  37 |   await expect(xyzPage.getByText("Categories", { exact: true }).first()).toBeVisible();
  38 |   await expect(xyzPage.getByLabel("Minimum price")).toBeVisible();
  39 |   await xyzPage.getByLabel("From").fill("10000");
  40 |   await xyzPage.getByRole("spinbutton", { name: "To" }).fill("20000");
  41 |   await xyzPage.getByRole("button", { name: "Apply filters" }).click();
  42 |   await expect(xyzPage).toHaveURL(/minPrice=10000/, { timeout: 45_000 });
  43 |   await expect(xyzPage.getByText(/cakes$/).first()).toBeVisible();
  44 |   const celebration = xyzPage.getByRole("checkbox", { name: "Celebration Cakes" });
  45 |   await celebration.check();
  46 |   await expect(celebration).toBeChecked();
  47 |   await xyzPage.getByRole("button", { name: "Apply filters" }).click();
  48 |   await expect(xyzPage).toHaveURL(/categories=/, { timeout: 45_000 });
  49 | 
  50 |   const abcPage = await context.newPage();
  51 |   await abcPage.setExtraHTTPHeaders({ "x-forwarded-host": "abc.localhost" });
  52 |   // The storefront renders its content on the server. Waiting for the browser's `load`
  53 |   // event also waits for every below-the-fold product image in Next's dev server;
  54 |   // the assertions below wait for the tenant-specific SSR content we actually need.
  55 |   await abcPage.goto("http://abc.localhost:3000/", { waitUntil: "domcontentloaded" });
  56 |   await expect(abcPage.getByRole("heading", { name: /All cakes and pastries from ABC Bakery & Confectionery/ })).toBeVisible();
  57 |   await expect(abcPage.getByRole("heading", { name: /ABC / }).first()).toBeVisible();
  58 |   await expect(abcPage.getByText("XYZ Cakes & Pastries", { exact: false })).toHaveCount(0);
  59 |   await context.close();
  60 | });
  61 | 
```