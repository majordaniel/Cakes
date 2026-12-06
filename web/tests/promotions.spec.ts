import { expect, test } from "@playwright/test";

const permissions = ["promotions.manage"];
const staffToken = `header.${Buffer.from(JSON.stringify({ permission: permissions })).toString("base64url")}.signature`;

test("marketing manager creates a scoped auto-apply coupon and reviews campaign performance", async ({ page, baseURL }) => {
  await page.context().addCookies([{ name: "staff_access_token", value: staffToken, url: baseURL ?? "http://127.0.0.1:3000" }]);
  const coupons: Record<string, unknown>[] = [];
  await page.route("**/api/auth/admin/**", async route => {
    const path = new URL(route.request().url()).pathname;
    const method = route.request().method();
    if (path.endsWith("/session")) return route.fulfill({ json: { permissions } });
    if (path.endsWith("/v1/admin/coupons") && method === "GET") return route.fulfill({ json: { items: coupons, page: 1, pageSize: 100, total: coupons.length } });
    if (path.endsWith("/v1/admin/coupons") && method === "POST") {
      const body = route.request().postDataJSON() as Record<string, unknown>;
      coupons.push({ ...body, id: "promo-test", usageCount: 2, sales: 5000, estimatedSalesUplift: 12000, discountIssued: 1000 });
      return route.fulfill({ status: 201, json: coupons[0] });
    }
    return route.fulfill({ status: 404, json: { message: `Unmocked ${path}` } });
  });

  await page.goto("/admin/coupons");
  await expect(page.getByRole("heading", { name: "Coupons", exact: true })).toBeVisible();
  await page.getByLabel("Code").fill("WEEKEND20");
  await page.getByLabel("Campaign name").fill("Weekend cakes");
  await page.getByRole("spinbutton", { name: "Percent" }).fill("20");
  await page.getByLabel("Product IDs").fill("11111111-1111-4111-8111-111111111111");
  await page.getByLabel("Show this campaign as an automatic offer banner").check();
  await page.getByLabel("Banner text").fill("Save on your weekend cake");
  await page.getByRole("button", { name: "Create coupon" }).click();

  await expect(page.getByText("Weekend cakes", { exact: true })).toBeVisible();
  await expect(page.getByText("Save on your weekend cake", { exact: true })).toBeVisible();
  await expect(page.getByText("Estimated sales uplift")).toBeVisible();
  expect(coupons[0]).toMatchObject({ code: "WEEKEND20", type: "Percentage", isAutoApply: true, scopes: [{ type: "Product", id: "11111111-1111-4111-8111-111111111111" }] });
});
