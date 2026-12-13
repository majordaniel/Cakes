import { expect, test } from "@playwright/test";

async function mockPhaseFiveAdminApi(page: import("@playwright/test").Page) {
  await page.route("**/api/auth/admin/**", async route => {
    const path = new URL(route.request().url()).pathname;
    const method = route.request().method();
    if (path.endsWith("/session")) return route.fulfill({ json: { permissions: ["catalog.view", "catalog.manage", "promotions.manage", "cms.manage", "reviews.view", "reviews.manage", "notifications.view", "notifications.manage", "tenant.settings.view", "reports.view-marketing"] } });
    if (path.includes("/categories") || path.includes("/products")) return route.fulfill({ json: { items: [], page: 1, pageSize: 100, total: 0, totalPages: 0 } });
    if (path.includes("/coupons")) return route.fulfill({ json: { items: [], page: 1, pageSize: 100, total: 0, totalPages: 0 } });
    if (path.includes("/reviews")) return route.fulfill({ json: [] });
    if (path.includes("/cms/settings")) return route.fulfill({ json: { contactEmail: null, contactPhone: null, contactAddress: null, socialLinks: [] } });
    if (path.includes("/cms/")) return route.fulfill({ json: [] });
    if (method === "GET") return route.fulfill({ json: [] });
    return route.fulfill({ status: 200, json: {} });
  });
}

test.describe("Phase 5 marketing and customer-experience walkthroughs", () => {
  test("MKT-01/MKT-03/MKT-04: Marketing manages banners, pages, FAQs, blog, featured content and SEO", async ({ page }) => {
    await mockPhaseFiveAdminApi(page);
    await page.goto("/admin/cms");
    await expect(page.getByRole("heading", { name: "Storefront CMS" })).toBeVisible();
    const editors: Record<string, string> = { Banners: "Create banner", Pages: "Create page", FAQs: "Create FAQ", Blog: "Create blog", Menus: "Create menu" };
    for (const tab of ["Banners", "Pages", "FAQs", "Blog", "Menus", "Home & SEO"]) {
      await page.getByRole("button", { name: tab, exact: true }).click();
      await expect(page.getByRole("heading", { name: tab === "Home & SEO" ? "Featured home page content" : editors[tab] })).toBeVisible();
    }
  });

  test("MKT-02/MKT-05: Marketing opens the coupon and campaign-performance workspace", async ({ page }) => {
    await mockPhaseFiveAdminApi(page);
    await page.goto("/admin/coupons");
    await expect(page.getByRole("heading", { name: "Coupons" })).toBeVisible();
    await expect(page.getByRole("heading", { name: "Campaign performance" })).toBeVisible();
    await expect(page.getByRole("button", { name: "Create coupon" })).toBeVisible();
  });

  test("CSA-08: Customer Service reviews the moderation workspace", async ({ page }) => {
    await mockPhaseFiveAdminApi(page);
    await page.goto("/admin/reviews");
    await expect(page.getByRole("heading", { name: "Review moderation" })).toBeVisible();
    await expect(page.getByText("No reviews match this filter.")).toBeVisible();
  });
});
