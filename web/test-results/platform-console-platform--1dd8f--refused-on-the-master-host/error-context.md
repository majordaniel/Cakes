# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: platform-console.spec.ts >> platform admin creates a tenant storefront and tenant staff are refused on the master host
- Location: tests\platform-console.spec.ts:3:5

# Error details

```
Error: expect(page).toHaveURL(expected) failed

Expected pattern: /\/platform$/
Received string:  "http://localhost:3000/"
Timeout: 15000ms

Call log:
  - Expect "toHaveURL" with timeout 15000ms
    15 × locator resolved to <html lang="en" class="dm_sans_6eae885b-module__aWWHrW__variable playfair_display_18d65c3-module__oJeUZa__variable geist_mono_8d43a2aa-module__8Li5zG__variable h-full antialiased">…</html>
       - unexpected value "http://localhost:3000/"
    - waiting for "http://localhost:3000/platform" navigation to finish...

```

```yaml
- banner:
  - link "C CakeShop Platform":
    - /url: /platform
  - button "Sign out"
- complementary:
  - navigation "Platform navigation":
    - link "Dashboard":
      - /url: /platform
    - link "Tenants":
      - /url: /platform/tenants
    - link "Domains":
      - /url: /platform/domains
    - paragraph: Later
    - text: Plans & feature flags Coming in Phase 6 System health Coming in Phase 6 Settings Coming in Phase 6
- main:
  - paragraph: Platform administration
  - heading "Super Admin sign in" [level=1]
  - paragraph: Sign in with your platform administrator account.
  - text: Work email
  - textbox "Work email": superadmin@master.test
  - text: Password
  - textbox "Password": SuperAdminPassword!234
  - button "Signing in…" [disabled]
- alert
```

# Test source

```ts
  1  | import { test, expect } from "@playwright/test";
  2  | 
  3  | test("platform admin creates a tenant storefront and tenant staff are refused on the master host", async ({ browser }) => {
  4  |   const context = await browser.newContext({ baseURL: "http://localhost:3000" });
  5  |   await context.setExtraHTTPHeaders({ "x-forwarded-host": "localhost" });
  6  |   let createdTenant: {
  7  |     id: string; name: string; slug: string; status: string; timeZone: string; currency: string; primaryHost: string;
  8  |   } | null = null;
  9  | 
  10 |   await context.route("**/api/auth/staff/login", async route => {
  11 |     const body = route.request().postDataJSON() as { email: string; password: string };
  12 |     if (body.email !== "superadmin@master.test") {
  13 |       await route.fulfill({ status: 401, contentType: "application/json", body: JSON.stringify({ code: "STAFF_AUTH_FAILED" }) });
  14 |       return;
  15 |     }
  16 |     await route.fulfill({
  17 |       status: 200,
  18 |       contentType: "application/json",
  19 |       headers: { "set-cookie": "staff_access_token=platform-test-token; Path=/; HttpOnly; SameSite=Lax" },
  20 |       body: JSON.stringify({ accessToken: "platform-test-token", refreshToken: "platform-refresh-token" }),
  21 |     });
  22 |   });
  23 |   await context.route("**/api/auth/admin/session", route => route.fulfill({
  24 |     status: 200,
  25 |     contentType: "application/json",
  26 |     body: JSON.stringify({ permissions: ["platform.dashboard.view", "platform.tenants.view", "platform.tenants.create", "platform.tenants.update", "platform.tenants.status", "platform.domains.view", "platform.domains.manage"] }),
  27 |   }));
  28 |   await context.route("**/api/platform/dashboard", route => route.fulfill({
  29 |     status: 200,
  30 |     contentType: "application/json",
  31 |     body: JSON.stringify({ activeTenants: 2, suspendedTenants: 0, databaseReachable: true, apiVersion: "1.0.0" }),
  32 |   }));
  33 |   await context.route("**/api/platform/tenants", async route => {
  34 |     if (route.request().method() === "POST") {
  35 |       const payload = route.request().postDataJSON() as { tenantName: string; slug: string; primaryHost: string; timeZone: string; currency: string };
  36 |       const created = { id: "tenant-created", name: payload.tenantName, slug: payload.slug, status: "Active", timeZone: payload.timeZone, currency: payload.currency, primaryHost: payload.primaryHost };
  37 |       createdTenant = created;
  38 |       await route.fulfill({ status: 201, contentType: "application/json", body: JSON.stringify({ tenantId: created.id, tenantName: created.name, slug: created.slug, primaryHost: created.primaryHost, ownerUserId: "owner-created" }) });
  39 |       return;
  40 |     }
  41 |     await route.fulfill({ status: 200, contentType: "application/json", body: JSON.stringify(createdTenant ? [createdTenant] : []) });
  42 |   });
  43 | 
  44 |   const page = await context.newPage();
  45 |   await page.goto("/");
  46 |   await expect(page.getByRole("heading", { name: "Super Admin sign in" })).toBeVisible();
  47 | 
  48 |   await page.getByLabel("Work email").fill("owner@tenant.test");
  49 |   await page.getByLabel("Password").fill("TenantPassword!234");
  50 |   await page.getByRole("button", { name: "Sign in" }).click();
  51 |   await expect(page.getByText("Check your email and password and try again.")).toBeVisible();
  52 | 
  53 |   await page.getByLabel("Work email").fill("superadmin@master.test");
  54 |   await page.getByLabel("Password").fill("SuperAdminPassword!234");
  55 |   await page.getByRole("button", { name: "Sign in" }).click();
> 56 |   await expect(page).toHaveURL(/\/platform$/);
     |                      ^ Error: expect(page).toHaveURL(expected) failed
  57 |   await expect(page.getByRole("heading", { name: "Platform dashboard" })).toBeVisible();
  58 | 
  59 |   await page.goto("/platform/tenants");
  60 |   await page.getByRole("button", { name: "Create tenant" }).first().click();
  61 |   await page.getByLabel("Business name").fill("New Batch Bakery");
  62 |   await page.getByLabel("Slug").fill("new-batch-bakery");
  63 |   await page.getByLabel("Primary domain").fill("new-batch.localhost");
  64 |   await page.getByLabel("Time zone").fill("Africa/Lagos");
  65 |   await page.getByLabel("Currency").fill("NGN");
  66 |   await page.getByLabel("Owner full name").fill("New Bakery Owner");
  67 |   await page.getByLabel("Owner email").fill("owner@new-batch.test");
  68 |   await page.getByLabel("Owner password").fill("NewBakeryOwner!234");
  69 |   await page.getByRole("button", { name: "Create tenant" }).last().click();
  70 |   await expect(page.getByRole("status").filter({ hasText: "Created New Batch Bakery" })).toContainText("new-batch.localhost");
  71 |   await expect(page.getByRole("heading", { name: "New Batch Bakery" })).toBeVisible();
  72 | 
  73 |   const storefront = await context.newPage();
  74 |   await storefront.setExtraHTTPHeaders({ "x-forwarded-host": "new-batch.localhost" });
  75 |   await storefront.goto("http://new-batch.localhost:3000/");
  76 |   await expect(storefront.getByRole("heading", { name: /A little sweetness, made for/ })).toBeVisible();
  77 |   await expect(storefront.getByRole("heading", { name: "Super Admin sign in" })).toHaveCount(0);
  78 | 
  79 |   await context.close();
  80 | });
  81 | 
```