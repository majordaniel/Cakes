import { test, expect } from "@playwright/test";

const apiBase = process.env.DEMO_API_BASE_URL ?? "http://127.0.0.1:5080";
const internalKey = process.env.INTERNAL_API_KEY ?? "CakeShop_Local_Internal_Api_Key_2026_ChangeMe!";

test("XYZ and ABC local storefronts show their own distinct products and filters", async ({ request, browser }) => {
  test.setTimeout(180_000);
  const getCatalog = (host: string) => request.get(`${apiBase}/api/v1/store/products?page=1&pageSize=100`, {
    headers: { "X-Tenant-Host": host, "X-Internal-Api-Key": internalKey },
  });
  let xyzResponse;
  let abcResponse;
  try {
    [xyzResponse, abcResponse] = await Promise.all([getCatalog("xyz.localhost"), getCatalog("abc.localhost")]);
  } catch {
    test.skip(true, "Requires the local API and seeded SQL database from scripts/dev-up.");
    return;
  }
  if (!xyzResponse.ok() || !abcResponse.ok()) {
    test.skip(true, "Requires the local API and seeded SQL database from scripts/dev-up.");
    return;
  }

  const xyz = await xyzResponse.json() as { total: number; items: { name: string }[] };
  const abc = await abcResponse.json() as { total: number; items: { name: string }[] };
  expect(xyz.total).toBeGreaterThanOrEqual(24);
  expect(abc.total).toBeGreaterThanOrEqual(24);
  expect(xyz.items.map(product => product.name)).not.toEqual(abc.items.map(product => product.name));

  const context = await browser.newContext();
  const xyzPage = await context.newPage();
  await xyzPage.goto("http://xyz.localhost:3000/", { waitUntil: "domcontentloaded" });
  await expect(xyzPage.getByRole("heading", { name: /All cakes and pastries from XYZ Cakes & Pastries/ })).toBeVisible();
  await expect(xyzPage.getByRole("heading", { name: /XYZ / }).first()).toBeVisible();
  await expect(xyzPage.getByText("ABC Bakery & Confectionery", { exact: false })).toHaveCount(0);
  await xyzPage.goto("http://xyz.localhost:3000/shop", { waitUntil: "domcontentloaded" });
  await expect(xyzPage.getByText("Categories", { exact: true }).first()).toBeVisible();
  await expect(xyzPage.getByLabel("Minimum price")).toBeVisible();
  await xyzPage.getByLabel("From").fill("10000");
  await xyzPage.getByRole("spinbutton", { name: "To" }).fill("20000");
  await xyzPage.getByRole("button", { name: "Apply filters" }).click();
  await expect(xyzPage).toHaveURL(/minPrice=10000/, { timeout: 45_000 });
  await expect(xyzPage.getByText(/cakes$/).first()).toBeVisible();
  const celebration = xyzPage.getByRole("checkbox", { name: "Celebration Cakes" });
  await celebration.check();
  await expect(celebration).toBeChecked();
  await xyzPage.getByRole("button", { name: "Apply filters" }).click();
  await expect(xyzPage).toHaveURL(/categories=/, { timeout: 45_000 });

  const abcPage = await context.newPage();
  await abcPage.setExtraHTTPHeaders({ "x-forwarded-host": "abc.localhost" });
  // The storefront renders its content on the server. Waiting for the browser's `load`
  // event also waits for every below-the-fold product image in Next's dev server;
  // the assertions below wait for the tenant-specific SSR content we actually need.
  await abcPage.goto("http://abc.localhost:3000/", { waitUntil: "domcontentloaded" });
  await expect(abcPage.getByRole("heading", { name: /All cakes and pastries from ABC Bakery & Confectionery/ })).toBeVisible();
  await expect(abcPage.getByRole("heading", { name: /ABC / }).first()).toBeVisible();
  await expect(abcPage.getByText("XYZ Cakes & Pastries", { exact: false })).toHaveCount(0);
  await context.close();
});
