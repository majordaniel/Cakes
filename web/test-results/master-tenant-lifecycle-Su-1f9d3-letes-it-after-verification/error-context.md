# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: master-tenant-lifecycle.spec.ts >> Super Admin creates a temporary tenant storefront and soft-deletes it after verification
- Location: tests\master-tenant-lifecycle.spec.ts:6:5

# Error details

```
Error: expect(locator).toBeVisible() failed

Locator: getByRole('heading', { name: 'Super Admin sign in' })
Expected: visible
Timeout: 15000ms
Error: element(s) not found

Call log:
  - Expect "toBeVisible" getByRole('heading', { name: 'Super Admin sign in' }) with timeout 15000ms
  - waiting for getByRole('heading', { name: 'Super Admin sign in' })

```

```yaml
- status: Loading platform…
```

# Test source

```ts
  1  | import { expect, test } from "@playwright/test";
  2  | 
  3  | const api = process.env.DEMO_API_BASE_URL ?? "http://127.0.0.1:5080";
  4  | const password = "Test@12345!";
  5  | 
  6  | test("Super Admin creates a temporary tenant storefront and soft-deletes it after verification", async ({ browser, request }) => {
  7  |   const context = await browser.newContext({ baseURL: "http://localhost:3000", extraHTTPHeaders: { "x-forwarded-host": "localhost" } });
  8  |   const page = await context.newPage();
  9  |   await page.goto("/");
> 10 |   await expect(page.getByRole("heading", { name: "Super Admin sign in" })).toBeVisible();
     |                                                                            ^ Error: expect(locator).toBeVisible() failed
  11 |   await page.getByLabel("Work email").fill("superadmin@master.test");
  12 |   await page.getByLabel("Password").fill(password);
  13 |   await page.getByRole("button", { name: "Sign in" }).click();
  14 |   await expect(page).toHaveURL(/\/platform$/, { timeout: 30_000 });
  15 | 
  16 |   const suffix = Date.now().toString();
  17 |   const slug = "role-walkthrough-" + suffix;
  18 |   const host = slug + ".localhost";
  19 |   await page.goto("/platform/tenants");
  20 |   await page.getByRole("button", { name: "Create tenant" }).first().click();
  21 |   await page.getByLabel("Business name").fill("Role Walkthrough Bakery " + suffix);
  22 |   await page.getByLabel("Slug").fill(slug);
  23 |   await page.getByLabel("Primary domain").fill(host);
  24 |   await page.getByLabel("Time zone").fill("Africa/Lagos");
  25 |   await page.getByLabel("Currency").fill("NGN");
  26 |   await page.getByLabel("Owner full name").fill("Temporary Owner");
  27 |   await page.getByLabel("Owner email").fill("owner@" + slug + ".test");
  28 |   await page.getByLabel("Owner password").fill("TemporaryOwner!2026");
  29 |   const createResponse = page.waitForResponse(response => response.url().includes("/api/platform/tenants") && response.request().method() === "POST", { timeout: 30_000 });
  30 |   await page.getByRole("button", { name: "Create tenant" }).last().click();
  31 |   expect((await createResponse).status()).toBe(201);
  32 |   await expect(page.getByRole("status").filter({ hasText: `Created Role Walkthrough Bakery ${suffix}` })).toBeVisible();
  33 |   const token = (await context.cookies()).find(cookie => cookie.name === "staff_access_token")?.value;
  34 |   expect(token).toBeTruthy();
  35 | 
  36 |   const storefront = await context.newPage();
  37 |   await storefront.setExtraHTTPHeaders({ "x-forwarded-host": host });
  38 |   await storefront.goto("http://" + host + ":3000/");
  39 |   await expect(storefront.getByRole("heading", { name: /All cakes and pastries from Role Walkthrough Bakery/ })).toBeVisible();
  40 | 
  41 |   const tenants = await request.get(api + "/api/v1/platform/tenants", {
  42 |     headers: { Authorization: "Bearer " + token, "X-Tenant-Host": "localhost", "X-Internal-Api-Key": process.env.INTERNAL_API_KEY ?? "CakeShop_Local_Internal_Api_Key_2026_ChangeMe!" },
  43 |   });
  44 |   expect(tenants.status()).toBe(200);
  45 |   const created = (await tenants.json() as { id: string; slug: string }[]).find(tenant => tenant.slug === slug);
  46 |   expect(created).toBeTruthy();
  47 |   const deleted = await request.delete(api + "/api/v1/platform/tenants/" + created!.id, {
  48 |     headers: { Authorization: "Bearer " + token, "X-Tenant-Host": "localhost", "X-Internal-Api-Key": process.env.INTERNAL_API_KEY ?? "CakeShop_Local_Internal_Api_Key_2026_ChangeMe!" },
  49 |   });
  50 |   expect(deleted.status(), await deleted.text()).toBe(204);
  51 |   const hidden = await request.get(api + "/api/v1/platform/tenants/" + created!.id, {
  52 |     headers: { Authorization: "Bearer " + token, "X-Tenant-Host": "localhost", "X-Internal-Api-Key": process.env.INTERNAL_API_KEY ?? "CakeShop_Local_Internal_Api_Key_2026_ChangeMe!" },
  53 |   });
  54 |   expect(hidden.status()).toBe(404);
  55 |   await context.close();
  56 | });
  57 | 
```