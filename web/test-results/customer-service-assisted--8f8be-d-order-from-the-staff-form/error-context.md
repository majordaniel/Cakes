# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: customer-service-assisted-order.spec.ts >> abc.localhost Customer Service creates an assisted order from the staff form
- Location: tests\customer-service-assisted-order.spec.ts:9:7

# Error details

```
Error: expect(page).toHaveURL(expected) failed

Expected pattern: /\/admin$/
Timeout: 30000ms
Error: element(s) not found

Call log:
  - Expect "toHaveURL" with timeout 30000ms
    39 × locator resolved to <html lang="en" class="dm_sans_6eae885b-module__aWWHrW__variable playfair_display_18d65c3-module__oJeUZa__variable geist_mono_8d43a2aa-module__8Li5zG__variable h-full antialiased">…</html>
       - unexpected value "http://abc.localhost:3000/admin/login"
    - waiting for "http://abc.localhost:3000/admin" navigation to finish...
    - navigated to "http://abc.localhost:3000/admin"

```

# Page snapshot

```yaml
- generic [active] [ref=f1e1]:
  - generic [ref=f1e2]:
    - complementary [ref=f1e3]:
      - link "C CakeShop Workspace" [ref=f1e5] [cursor=pointer]:
        - /url: /admin
        - generic [ref=f1e6]: C
        - generic [ref=f1e7]: CakeShop Workspace
      - navigation "Admin navigation" [ref=f1e8]:
        - link "Overview" [ref=f1e9] [cursor=pointer]:
          - /url: /admin
        - link "Orders" [ref=f1e10] [cursor=pointer]:
          - /url: /admin/orders
        - link "Assisted Order Entry" [ref=f1e11] [cursor=pointer]:
          - /url: /admin/orders/new
        - link "Payments" [ref=f1e12] [cursor=pointer]:
          - /url: /admin/payments
        - link "Refunds" [ref=f1e13] [cursor=pointer]:
          - /url: /admin/refunds
        - link "Reports" [ref=f1e14] [cursor=pointer]:
          - /url: /admin/reports
        - link "Customer requests" [ref=f1e15] [cursor=pointer]:
          - /url: /admin/order-requests
        - link "Production" [ref=f1e16] [cursor=pointer]:
          - /url: /admin/production
        - link "Collection" [ref=f1e17] [cursor=pointer]:
          - /url: /admin/collection
        - link "Logistics" [ref=f1e18] [cursor=pointer]:
          - /url: /admin/logistics
        - link "Products" [ref=f1e19] [cursor=pointer]:
          - /url: /admin/products
        - link "Customers" [ref=f1e20] [cursor=pointer]:
          - /url: /admin/customers
        - link "Customer care" [ref=f1e21] [cursor=pointer]:
          - /url: /admin/customer-care
        - link "Reviews" [ref=f1e22] [cursor=pointer]:
          - /url: /admin/reviews
      - paragraph [ref=f1e23]: Your workspace is tailored to your role and assigned permissions.
    - generic [ref=f1e24]:
      - banner [ref=f1e25]:
        - generic [ref=f1e26]: Business workspace
        - link "View shop" [ref=f1e27] [cursor=pointer]:
          - /url: /
      - main [ref=f1e28]:
        - generic [ref=f1e29]:
          - generic [ref=f1e30]:
            - generic [ref=f1e31]:
              - paragraph [ref=f1e32]: Daily operations · 04/12/2026
              - heading "Your workspace" [level=1] [ref=f1e33]
            - link "Create assisted order" [ref=f1e34] [cursor=pointer]:
              - /url: /admin/orders/new
          - status [ref=f1e35]: Loading…
  - button "Open Next.js Dev Tools" [ref=f1e41] [cursor=pointer]:
    - generic [ref=f1e44]:
      - text: Compiling
      - generic [ref=f1e45]:
        - generic [ref=f1e46]: .
        - generic [ref=f1e47]: .
        - generic [ref=f1e48]: .
  - alert [ref=f1e49]
```

# Test source

```ts
  1  | import { expect, test } from "@playwright/test";
  2  | 
  3  | const password = "Test@12345!";
  4  | const branchId = "8a111111-1111-4111-8111-111111111111";
  5  | const productId = "8a222222-2222-4222-8222-222222222222";
  6  | const slotId = "8a333333-3333-4333-8333-333333333333";
  7  | 
  8  | for (const host of ["xyz.localhost", "abc.localhost"]) {
  9  |   test(`${host} Customer Service creates an assisted order from the staff form`, async ({ page }) => {
  10 |     test.setTimeout(90_000);
  11 |     await page.context().setExtraHTTPHeaders({ "x-forwarded-host": host });
  12 |     await page.goto(`http://${host}:3000/admin/login`);
  13 |     await page.getByLabel("Work email").fill(`cs@${host.startsWith("xyz") ? "xyz" : "abc"}.test`);
  14 |     await page.getByLabel("Password").fill(password);
  15 |     await page.getByRole("button", { name: "Sign in" }).click();
> 16 |     await expect(page).toHaveURL(/\/admin$/, { timeout: 30_000 });
     |                        ^ Error: expect(page).toHaveURL(expected) failed
  17 | 
  18 |     const requestedDate = new Date(Date.now() + 3 * 24 * 60 * 60 * 1000).toISOString().slice(0, 10);
  19 |     let submitted: Record<string, unknown> | null = null;
  20 |     await page.route("**/api/auth/admin/**", async route => {
  21 |       const request = route.request();
  22 |       const path = new URL(request.url()).pathname;
  23 |       const json = (body: unknown, status = 200) => route.fulfill({ status, json: body });
  24 |       if (path.endsWith("/v1/admin/branches")) return json({ items: [{ id: branchId, name: `${host} Central`, isActive: true, acceptsPickup: true, acceptsDelivery: true }], page: 1, pageSize: 100, total: 1, totalPages: 1 });
  25 |       if (path.endsWith("/v1/admin/products")) return json({ items: [{ id: productId, name: "Celebration cake", slug: "celebration-cake", basePrice: 25000, isActive: true, allowCustomMessage: true, maxMessageLength: 80, images: [], categoryIds: [] }], page: 1, pageSize: 100, total: 1, totalPages: 1 });
  26 |       if (path.endsWith("/v1/admin/delivery-zones")) return json({ items: [], page: 1, pageSize: 100, total: 0, totalPages: 0 });
  27 |       if (path.endsWith(`/v1/admin/products/${productId}/option-groups`)) return json([]);
  28 |       if (path.endsWith(`/v1/admin/products/${productId}/add-ons`)) return json([]);
  29 |       if (path.endsWith("/v1/admin/orders/assisted") && request.method() === "POST") {
  30 |         submitted = request.postDataJSON() as Record<string, unknown>;
  31 |         return json({ order: { id: "8a444444-4444-4444-8444-444444444444", orderNumber: "ASSISTED-0001" }, paymentUrl: null }, 201);
  32 |       }
  33 |       return json({ message: `Unexpected request: ${request.method()} ${path}` }, 404);
  34 |     });
  35 |     await page.route("**/api/store/availability**", route => route.fulfill({ json: { branchId, productIds: [productId], dates: [{ date: requestedDate, available: true, timeSlots: [{ id: slotId, startsAt: "10:00", endsAt: "11:00", remainingProductionUnits: 6 }] }] } }));
  36 | 
  37 |     await page.goto(`http://${host}:3000/admin/orders/new`);
  38 |     await expect(page.getByRole("heading", { name: "Assisted order entry" })).toBeVisible();
  39 |     await page.getByLabel("Customer name").fill("Walk-in test customer");
  40 |     await page.getByRole("textbox", { name: "Phone" }).fill("+2348012345678");
  41 |     await page.getByLabel("Product").selectOption(productId);
  42 |     await page.getByLabel("Requested date").fill(requestedDate);
  43 |     await expect(page.getByRole("option", { name: /10:00.*11:00/ })).toBeAttached({ timeout: 15_000 });
  44 |     await page.getByLabel("Available slot").selectOption(slotId);
  45 |     await page.getByRole("button", { name: "Create order" }).click();
  46 | 
  47 |     await expect(page.getByText("ASSISTED-0001 is ready.")).toBeVisible();
  48 |     expect(submitted).not.toBeNull();
  49 |     expect(submitted).toMatchObject({
  50 |       branchId,
  51 |       channel: "Phone",
  52 |       customer: { name: "Walk-in test customer", phone: "+2348012345678" },
  53 |       requestedDate,
  54 |       timeSlotId: slotId,
  55 |       items: [{ productId, quantity: 1 }],
  56 |     });
  57 |   });
  58 | }
  59 | 
```