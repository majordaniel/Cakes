import { test, expect } from "@playwright/test";

test("platform admin creates a tenant storefront and tenant staff are refused on the master host", async ({ browser }) => {
  const context = await browser.newContext({ baseURL: "http://localhost:3000" });
  await context.setExtraHTTPHeaders({ "x-forwarded-host": "localhost" });
  let createdTenant: {
    id: string; name: string; slug: string; status: string; timeZone: string; currency: string; primaryHost: string;
  } | null = null;

  await context.route("**/api/auth/staff/login", async route => {
    const body = route.request().postDataJSON() as { email: string; password: string };
    if (body.email !== "superadmin@master.test") {
      await route.fulfill({ status: 401, contentType: "application/json", body: JSON.stringify({ code: "STAFF_AUTH_FAILED" }) });
      return;
    }
    await route.fulfill({
      status: 200,
      contentType: "application/json",
      headers: { "set-cookie": "staff_access_token=platform-test-token; Path=/; HttpOnly; SameSite=Lax" },
      body: JSON.stringify({ accessToken: "platform-test-token", refreshToken: "platform-refresh-token" }),
    });
  });
  await context.route("**/api/auth/admin/session", route => route.fulfill({
    status: 200,
    contentType: "application/json",
    body: JSON.stringify({ permissions: ["platform.dashboard.view", "platform.tenants.view", "platform.tenants.create", "platform.tenants.update", "platform.tenants.status", "platform.domains.view", "platform.domains.manage"] }),
  }));
  await context.route("**/api/platform/dashboard", route => route.fulfill({
    status: 200,
    contentType: "application/json",
    body: JSON.stringify({ activeTenants: 2, suspendedTenants: 0, databaseReachable: true, apiVersion: "1.0.0" }),
  }));
  await context.route("**/api/platform/tenants", async route => {
    if (route.request().method() === "POST") {
      const payload = route.request().postDataJSON() as { tenantName: string; slug: string; primaryHost: string; timeZone: string; currency: string };
      const created = { id: "tenant-created", name: payload.tenantName, slug: payload.slug, status: "Active", timeZone: payload.timeZone, currency: payload.currency, primaryHost: payload.primaryHost };
      createdTenant = created;
      await route.fulfill({ status: 201, contentType: "application/json", body: JSON.stringify({ tenantId: created.id, tenantName: created.name, slug: created.slug, primaryHost: created.primaryHost, ownerUserId: "owner-created" }) });
      return;
    }
    await route.fulfill({ status: 200, contentType: "application/json", body: JSON.stringify(createdTenant ? [createdTenant] : []) });
  });

  const page = await context.newPage();
  await page.goto("/");
  await expect(page.getByRole("heading", { name: "Super Admin sign in" })).toBeVisible();

  await page.getByLabel("Work email").fill("owner@tenant.test");
  await page.getByLabel("Password").fill("TenantPassword!234");
  await page.getByRole("button", { name: "Sign in" }).click();
  await expect(page.getByText("Check your email and password and try again.")).toBeVisible();

  await page.getByLabel("Work email").fill("superadmin@master.test");
  await page.getByLabel("Password").fill("SuperAdminPassword!234");
  await page.getByRole("button", { name: "Sign in" }).click();
  await expect(page).toHaveURL(/\/platform$/);
  await expect(page.getByRole("heading", { name: "Platform dashboard" })).toBeVisible();

  await page.goto("/platform/tenants");
  await page.getByRole("button", { name: "Create tenant" }).first().click();
  await page.getByLabel("Business name").fill("New Batch Bakery");
  await page.getByLabel("Slug").fill("new-batch-bakery");
  await page.getByLabel("Primary domain").fill("new-batch.localhost");
  await page.getByLabel("Time zone").fill("Africa/Lagos");
  await page.getByLabel("Currency").fill("NGN");
  await page.getByLabel("Owner full name").fill("New Bakery Owner");
  await page.getByLabel("Owner email").fill("owner@new-batch.test");
  await page.getByLabel("Owner password").fill("NewBakeryOwner!234");
  await page.getByRole("button", { name: "Create tenant" }).last().click();
  await expect(page.getByRole("status").filter({ hasText: "Created New Batch Bakery" })).toContainText("new-batch.localhost");
  await expect(page.getByRole("heading", { name: "New Batch Bakery" })).toBeVisible();

  const storefront = await context.newPage();
  await storefront.setExtraHTTPHeaders({ "x-forwarded-host": "new-batch.localhost" });
  await storefront.goto("http://new-batch.localhost:3000/");
  await expect(storefront.getByRole("heading", { name: /A little sweetness, made for/ })).toBeVisible();
  await expect(storefront.getByRole("heading", { name: "Super Admin sign in" })).toHaveCount(0);

  await context.close();
});
