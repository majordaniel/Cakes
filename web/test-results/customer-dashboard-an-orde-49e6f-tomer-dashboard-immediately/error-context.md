# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: customer-dashboard.spec.ts >> an order placed at checkout appears on the customer dashboard immediately
- Location: tests\customer-dashboard.spec.ts:3:5

# Error details

```
Error: expect(locator).toBeVisible() failed

Locator: getByRole('heading', { name: 'Welcome, Dashboard Customer' })
Expected: visible
Timeout: 15000ms
Error: element(s) not found

Call log:
  - Expect "toBeVisible" getByRole('heading', { name: 'Welcome, Dashboard Customer' }) with timeout 15000ms
  - waiting for getByRole('heading', { name: 'Welcome, Dashboard Customer' })

```

```yaml
- banner:
  - link "CakeShop":
    - /url: /
  - navigation:
    - link "Shop":
      - /url: /shop
    - link "Cart, 0 items":
      - /url: /cart
      - text: Cart 0
    - link "Sign in":
      - /url: /login
- status: Preparing your storefront…
```

# Test source

```ts
  1  | import { expect, test } from "@playwright/test";
  2  | 
  3  | test("an order placed at checkout appears on the customer dashboard immediately", async ({ page, baseURL }) => {
  4  |   const order = {
  5  |     id: "20000000-0000-0000-0000-000000000006", orderNumber: "CAKE-2026-0042", createdAtUtc: new Date().toISOString(),
  6  |     status: "PendingPayment", statusLabel: "Awaiting payment", fulfilmentType: "pickup", branchName: "Ikeja Central",
  7  |     requestedDate: new Date(Date.now() + 7 * 86_400_000).toISOString().slice(0, 10), grandTotal: 27500, balanceDue: 27500,
  8  |     paymentStatus: "Unpaid", itemCount: 1, thumbnailUrl: null,
  9  |   };
  10 |   let checkoutPlaced = false;
  11 |   await page.context().addCookies([{ name: "customer_access_token", value: "e2e-customer-session", url: baseURL! }]);
  12 |   await page.route("**/api/store/**", async route => {
  13 |     const url = new URL(route.request().url()); const path = url.pathname.replace(/^\/api\/store/, "");
  14 |     if (path === "/checkout" && route.request().method() === "POST") {
  15 |       checkoutPlaced = true;
  16 |       return route.fulfill({ status: 201, json: { id: order.id, orderNumber: order.orderNumber, status: order.status } });
  17 |     }
  18 |     if (path === "/me/dashboard" && route.request().method() === "GET")
  19 |       return route.fulfill({ json: { customerName: "Dashboard Customer", activeOrders: checkoutPlaced ? 1 : 0,
  20 |         upcomingOrders: checkoutPlaced ? 1 : 0, outstandingBalance: checkoutPlaced ? 27500 : 0,
  21 |         recentOrders: checkoutPlaced ? [order] : [] } });
  22 |     return route.fulfill({ status: 404, json: { code: "NOT_FOUND" } });
  23 |   });
  24 | 
  25 |   await page.goto("/");
  26 |   const response = await page.evaluate(async () => fetch("/api/store/checkout", {
  27 |     method: "POST", headers: { "content-type": "application/json", "Idempotency-Key": "dashboard-e2e-checkout" },
  28 |     body: JSON.stringify({ requestedDate: "2030-01-01", timeSlotId: "20000000-0000-0000-0000-000000000005" }),
  29 |   }).then(result => result.status));
  30 |   expect(response).toBe(201);
  31 | 
  32 |   await page.goto("/account");
> 33 |   await expect(page.getByRole("heading", { name: "Welcome, Dashboard Customer" })).toBeVisible();
     |                                                                                    ^ Error: expect(locator).toBeVisible() failed
  34 |   await expect(page.getByText("CAKE-2026-0042")).toBeVisible();
  35 |   await expect(page.getByText("Awaiting payment")).toBeVisible();
  36 | });
  37 | 
```