# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: promotions.spec.ts >> marketing manager creates a scoped auto-apply coupon and reviews campaign performance
- Location: tests\promotions.spec.ts:6:5

# Error details

```
Test timeout of 120000ms exceeded.
```

```
Error: locator.fill: Test timeout of 120000ms exceeded.
Call log:
  - waiting for getByLabel('Code')

```

# Page snapshot

```yaml
- generic [ref=e2]:
  - complementary [ref=e3]:
    - link "C CakeShop Workspace" [ref=e5] [cursor=pointer]:
      - /url: /admin
      - generic [ref=e6]: C
      - generic [ref=e7]: CakeShop Workspace
    - navigation "Admin navigation" [ref=e8]:
      - link "Coupons" [ref=e9] [cursor=pointer]:
        - /url: /admin/coupons
    - paragraph [ref=e10]: Your workspace is tailored to your role and assigned permissions.
  - generic [ref=e11]:
    - banner [ref=e12]:
      - generic [ref=e13]: Business workspace
      - link "View shop" [ref=e14] [cursor=pointer]:
        - /url: /
    - main [ref=e15]:
      - generic [ref=e16]:
        - generic [ref=e17]:
          - paragraph [ref=e18]: Marketing
          - heading "Coupons" [level=1] [ref=e19]
          - paragraph [ref=e20]: Create scoped offers, set usage limits, and compare coupon order value with non-coupon sales during the same campaign window.
        - generic [ref=e22]:
          - heading "Campaign performance" [level=2] [ref=e23]
          - paragraph [ref=e24]: Sales uplift is an estimate against average non-coupon order value in each coupon's validity window.
```

# Test source

```ts
  1  | import { expect, test } from "@playwright/test";
  2  | 
  3  | const permissions = ["promotions.manage"];
  4  | const staffToken = `header.${Buffer.from(JSON.stringify({ permission: permissions })).toString("base64url")}.signature`;
  5  | 
  6  | test("marketing manager creates a scoped auto-apply coupon and reviews campaign performance", async ({ page, baseURL }) => {
  7  |   await page.context().addCookies([{ name: "staff_access_token", value: staffToken, url: baseURL ?? "http://127.0.0.1:3000" }]);
  8  |   const coupons: Record<string, unknown>[] = [];
  9  |   await page.route("**/api/auth/admin/**", async route => {
  10 |     const path = new URL(route.request().url()).pathname;
  11 |     const method = route.request().method();
  12 |     if (path.endsWith("/session")) return route.fulfill({ json: { permissions } });
  13 |     if (path.endsWith("/v1/admin/coupons") && method === "GET") return route.fulfill({ json: { items: coupons, page: 1, pageSize: 100, total: coupons.length } });
  14 |     if (path.endsWith("/v1/admin/coupons") && method === "POST") {
  15 |       const body = route.request().postDataJSON() as Record<string, unknown>;
  16 |       coupons.push({ ...body, id: "promo-test", usageCount: 2, sales: 5000, estimatedSalesUplift: 12000, discountIssued: 1000 });
  17 |       return route.fulfill({ status: 201, json: coupons[0] });
  18 |     }
  19 |     return route.fulfill({ status: 404, json: { message: `Unmocked ${path}` } });
  20 |   });
  21 | 
  22 |   await page.goto("/admin/coupons");
  23 |   await expect(page.getByRole("heading", { name: "Coupons", exact: true })).toBeVisible();
> 24 |   await page.getByLabel("Code").fill("WEEKEND20");
     |                                 ^ Error: locator.fill: Test timeout of 120000ms exceeded.
  25 |   await page.getByLabel("Campaign name").fill("Weekend cakes");
  26 |   await page.getByRole("spinbutton", { name: "Percent" }).fill("20");
  27 |   await page.getByLabel("Product IDs").fill("11111111-1111-4111-8111-111111111111");
  28 |   await page.getByLabel("Show this campaign as an automatic offer banner").check();
  29 |   await page.getByLabel("Banner text").fill("Save on your weekend cake");
  30 |   await page.getByRole("button", { name: "Create coupon" }).click();
  31 | 
  32 |   await expect(page.getByText("Weekend cakes", { exact: true })).toBeVisible();
  33 |   await expect(page.getByText("Save on your weekend cake", { exact: true })).toBeVisible();
  34 |   await expect(page.getByText("Estimated sales uplift")).toBeVisible();
  35 |   expect(coupons[0]).toMatchObject({ code: "WEEKEND20", type: "Percentage", isAutoApply: true, scopes: [{ type: "Product", id: "11111111-1111-4111-8111-111111111111" }] });
  36 | });
  37 | 
```