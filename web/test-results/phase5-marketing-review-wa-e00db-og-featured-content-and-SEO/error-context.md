# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: phase5-marketing-review-walkthroughs.spec.ts >> Phase 5 marketing and customer-experience walkthroughs >> MKT-01/MKT-03/MKT-04: Marketing manages banners, pages, FAQs, blog, featured content and SEO
- Location: tests\phase5-marketing-review-walkthroughs.spec.ts:19:7

# Error details

```
Error: expect(locator).toBeVisible() failed

Locator: getByRole('heading', { name: 'Storefront CMS' })
Expected: visible
Timeout: 15000ms
Error: element(s) not found

Call log:
  - Expect "toBeVisible" getByRole('heading', { name: 'Storefront CMS' }) with timeout 15000ms
  - waiting for getByRole('heading', { name: 'Storefront CMS' })

```

```yaml
- main:
  - paragraph: CakeShop workspace
  - heading "Staff sign in" [level=1]
  - paragraph: Use your work account to continue.
  - text: Work email
  - textbox "Work email"
  - text: Password
  - textbox "Password"
  - button "Sign in" [disabled]
```

# Test source

```ts
  1  | import { expect, test } from "@playwright/test";
  2  | 
  3  | async function mockPhaseFiveAdminApi(page: import("@playwright/test").Page) {
  4  |   await page.route("**/api/auth/admin/**", async route => {
  5  |     const path = new URL(route.request().url()).pathname;
  6  |     const method = route.request().method();
  7  |     if (path.endsWith("/session")) return route.fulfill({ json: { permissions: ["catalog.view", "catalog.manage", "promotions.manage", "cms.manage", "reviews.view", "reviews.manage", "notifications.view", "notifications.manage", "tenant.settings.view", "reports.view-marketing"] } });
  8  |     if (path.includes("/categories") || path.includes("/products")) return route.fulfill({ json: { items: [], page: 1, pageSize: 100, total: 0, totalPages: 0 } });
  9  |     if (path.includes("/coupons")) return route.fulfill({ json: { items: [], page: 1, pageSize: 100, total: 0, totalPages: 0 } });
  10 |     if (path.includes("/reviews")) return route.fulfill({ json: [] });
  11 |     if (path.includes("/cms/settings")) return route.fulfill({ json: { contactEmail: null, contactPhone: null, contactAddress: null, socialLinks: [] } });
  12 |     if (path.includes("/cms/")) return route.fulfill({ json: [] });
  13 |     if (method === "GET") return route.fulfill({ json: [] });
  14 |     return route.fulfill({ status: 200, json: {} });
  15 |   });
  16 | }
  17 | 
  18 | test.describe("Phase 5 marketing and customer-experience walkthroughs", () => {
  19 |   test("MKT-01/MKT-03/MKT-04: Marketing manages banners, pages, FAQs, blog, featured content and SEO", async ({ page }) => {
  20 |     await mockPhaseFiveAdminApi(page);
  21 |     await page.goto("/admin/cms");
> 22 |     await expect(page.getByRole("heading", { name: "Storefront CMS" })).toBeVisible();
     |                                                                         ^ Error: expect(locator).toBeVisible() failed
  23 |     const editors: Record<string, string> = { Banners: "Create banner", Pages: "Create page", FAQs: "Create FAQ", Blog: "Create blog", Menus: "Create menu" };
  24 |     for (const tab of ["Banners", "Pages", "FAQs", "Blog", "Menus", "Home & SEO"]) {
  25 |       await page.getByRole("button", { name: tab, exact: true }).click();
  26 |       await expect(page.getByRole("heading", { name: tab === "Home & SEO" ? "Featured home page content" : editors[tab] })).toBeVisible();
  27 |     }
  28 |   });
  29 | 
  30 |   test("MKT-02/MKT-05: Marketing opens the coupon and campaign-performance workspace", async ({ page }) => {
  31 |     await mockPhaseFiveAdminApi(page);
  32 |     await page.goto("/admin/coupons");
  33 |     await expect(page.getByRole("heading", { name: "Coupons" })).toBeVisible();
  34 |     await expect(page.getByRole("heading", { name: "Campaign performance" })).toBeVisible();
  35 |     await expect(page.getByRole("button", { name: "Create coupon" })).toBeVisible();
  36 |   });
  37 | 
  38 |   test("CSA-08: Customer Service reviews the moderation workspace", async ({ page }) => {
  39 |     await mockPhaseFiveAdminApi(page);
  40 |     await page.goto("/admin/reviews");
  41 |     await expect(page.getByRole("heading", { name: "Review moderation" })).toBeVisible();
  42 |     await expect(page.getByText("No reviews match this filter.")).toBeVisible();
  43 |   });
  44 | });
  45 | 
```