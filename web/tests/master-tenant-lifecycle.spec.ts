import { expect, test } from "@playwright/test";

const api = process.env.DEMO_API_BASE_URL ?? "http://127.0.0.1:5080";
const password = "Test@12345!";

test("Super Admin creates a temporary tenant storefront and soft-deletes it after verification", async ({ browser, request }) => {
  const context = await browser.newContext({ baseURL: "http://localhost:3000", extraHTTPHeaders: { "x-forwarded-host": "localhost" } });
  const page = await context.newPage();
  await page.goto("/");
  await expect(page.getByRole("heading", { name: "Super Admin sign in" })).toBeVisible();
  await page.getByLabel("Work email").fill("superadmin@master.test");
  await page.getByLabel("Password").fill(password);
  await page.getByRole("button", { name: "Sign in" }).click();
  await expect(page).toHaveURL(/\/platform$/, { timeout: 30_000 });

  const suffix = Date.now().toString();
  const slug = "role-walkthrough-" + suffix;
  const host = slug + ".localhost";
  await page.goto("/platform/tenants");
  await page.getByRole("button", { name: "Create tenant" }).first().click();
  await page.getByLabel("Business name").fill("Role Walkthrough Bakery " + suffix);
  await page.getByLabel("Slug").fill(slug);
  await page.getByLabel("Primary domain").fill(host);
  await page.getByLabel("Time zone").fill("Africa/Lagos");
  await page.getByLabel("Currency").fill("NGN");
  await page.getByLabel("Owner full name").fill("Temporary Owner");
  await page.getByLabel("Owner email").fill("owner@" + slug + ".test");
  await page.getByLabel("Owner password").fill("TemporaryOwner!2026");
  const createResponse = page.waitForResponse(response => response.url().includes("/api/platform/tenants") && response.request().method() === "POST", { timeout: 30_000 });
  await page.getByRole("button", { name: "Create tenant" }).last().click();
  expect((await createResponse).status()).toBe(201);
  await expect(page.getByRole("status").filter({ hasText: `Created Role Walkthrough Bakery ${suffix}` })).toBeVisible();
  const token = (await context.cookies()).find(cookie => cookie.name === "staff_access_token")?.value;
  expect(token).toBeTruthy();

  const storefront = await context.newPage();
  await storefront.setExtraHTTPHeaders({ "x-forwarded-host": host });
  await storefront.goto("http://" + host + ":3000/");
  await expect(storefront.getByRole("heading", { name: /All cakes and pastries from Role Walkthrough Bakery/ })).toBeVisible();

  const tenants = await request.get(api + "/api/v1/platform/tenants", {
    headers: { Authorization: "Bearer " + token, "X-Tenant-Host": "localhost", "X-Internal-Api-Key": process.env.INTERNAL_API_KEY ?? "CakeShop_Local_Internal_Api_Key_2026_ChangeMe!" },
  });
  expect(tenants.status()).toBe(200);
  const created = (await tenants.json() as { id: string; slug: string }[]).find(tenant => tenant.slug === slug);
  expect(created).toBeTruthy();
  const deleted = await request.delete(api + "/api/v1/platform/tenants/" + created!.id, {
    headers: { Authorization: "Bearer " + token, "X-Tenant-Host": "localhost", "X-Internal-Api-Key": process.env.INTERNAL_API_KEY ?? "CakeShop_Local_Internal_Api_Key_2026_ChangeMe!" },
  });
  expect(deleted.status(), await deleted.text()).toBe(204);
  const hidden = await request.get(api + "/api/v1/platform/tenants/" + created!.id, {
    headers: { Authorization: "Bearer " + token, "X-Tenant-Host": "localhost", "X-Internal-Api-Key": process.env.INTERNAL_API_KEY ?? "CakeShop_Local_Internal_Api_Key_2026_ChangeMe!" },
  });
  expect(hidden.status()).toBe(404);
  await context.close();
});
