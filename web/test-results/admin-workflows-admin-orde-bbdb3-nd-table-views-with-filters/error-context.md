# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: admin-workflows.spec.ts >> admin orders shows the kanban and table views with filters
- Location: tests\admin-workflows.spec.ts:19:5

# Error details

```
Error: expect(locator).toBeVisible() failed

Locator: getByRole('link', { name: /CC-2026-0001/ })
Expected: visible
Timeout: 15000ms
Error: element(s) not found

Call log:
  - Expect "toBeVisible" getByRole('link', { name: /CC-2026-0001/ }) with timeout 15000ms
  - waiting for getByRole('link', { name: /CC-2026-0001/ })

```

```yaml
- complementary:
  - link "C CakeShop Workspace":
    - /url: /admin
  - navigation "Admin navigation":
    - link "Overview":
      - /url: /admin
    - link "Orders":
      - /url: /admin/orders
    - link "Assisted Order Entry":
      - /url: /admin/orders/new
  - paragraph: Your workspace is tailored to your role and assigned permissions.
- banner:
  - text: Business workspace
  - link "View shop":
    - /url: /
- main:
  - paragraph: Daily operations
  - heading "Orders" [level=1]
  - link "Assisted order":
    - /url: /admin/orders/new
  - button "Refresh"
  - 'button "View: Kanban"'
  - text: Search
  - textbox "Search orders":
    - /placeholder: Order, customer, phone
  - text: Branch
  - combobox "Branch filter":
    - option "All available branches" [selected]
  - text: Status
  - combobox "Status filter":
    - option "All statuses" [selected]
    - option "Pending Payment"
    - option "Payment Review"
    - option "Confirmed"
    - option "In Production"
    - option "Quality Check"
    - option "Ready For Collection"
    - option "Out For Delivery"
    - option "Delivered"
    - option "Collected"
    - option "Completed"
    - option "Cancelled"
  - text: From
  - textbox "From date"
  - text: To
  - textbox "To date"
  - text: Channel
  - combobox "Channel filter":
    - option "All channels" [selected]
    - option "Web"
    - option "Phone"
    - option "Whats App"
    - option "Instagram"
    - option "Walk In"
  - status: Loading…
```

# Test source

```ts
  1  | import { expect, test } from "@playwright/test";
  2  | 
  3  | const staffToken = (permissions: string[]) => `header.${Buffer.from(JSON.stringify({ permission: permissions })).toString("base64url")}.signature`;
  4  | const orderId = "b1111111-1111-4111-8111-111111111111";
  5  | const branchId = "b2222222-2222-4222-8222-222222222222";
  6  | const order = {
  7  |   id: orderId, orderNumber: "CC-2026-0001", customerId: null, customerName: "Ada Baker", customerPhone: "+2348000000000", customerEmail: "ada@example.test",
  8  |   branchId, channel: "Phone", fulfilmentType: "pickup", deliveryZoneId: null, requestedDate: "2026-11-10", timeSlotId: "b3333333-3333-4333-8333-333333333333",
  9  |   status: "Confirmed", paymentStatus: "Unpaid", subtotal: 25000, discountTotal: 0, deliveryFee: 0, taxTotal: 0, grandTotal: 25000, amountPaid: 0, balanceDue: 25000,
  10 |   recipientName: "Ada Baker", recipientPhone: "+2348000000000", deliveryAddress: null, giftMessage: null, notes: null, createdAt: "2026-11-03T10:00:00Z",
  11 |   items: [{ id: "b4444444-4444-4444-8444-444444444444", productId: "b5555555-5555-4555-8555-555555555555", productName: "Vanilla cake", quantity: 1, unitPrice: 25000, lineTotal: 25000, messageOnCake: null, designNotes: null, options: [], addOns: [] }],
  12 |   timeline: [{ previousStatus: "PendingPayment", newStatus: "Confirmed", actorType: "Staff", reason: "Payment confirmed", changedAtUtc: "2026-11-03T10:00:00Z" }], orderNotes: [], attachments: [], payments: [],
  13 | };
  14 | 
  15 | async function signInAs(page: import("@playwright/test").Page, baseURL: string | undefined, permissions: string[]) {
  16 |   await page.context().addCookies([{ name: "staff_access_token", value: staffToken(permissions), url: baseURL ?? "http://127.0.0.1:3000" }]);
  17 | }
  18 | 
  19 | test("admin orders shows the kanban and table views with filters", async ({ page, baseURL }) => {
  20 |   await signInAs(page, baseURL, ["orders.view", "orders.create"]);
  21 |   await page.route("**/api/auth/admin/**", async route => {
  22 |     const path = new URL(route.request().url()).pathname;
  23 |     if (path.endsWith("/orders")) return route.fulfill({ json: { items: [{ id: orderId, orderNumber: order.orderNumber, customerName: order.customerName, customerPhone: order.customerPhone, branchId, channel: "Phone", fulfilmentType: "pickup", requestedDate: order.requestedDate, status: "Confirmed", paymentStatus: "Unpaid", grandTotal: 25000, amountPaid: 0, balanceDue: 25000, createdAt: order.createdAt }], page: 1, pageSize: 100, total: 1, totalPages: 1 } });
  24 |     if (path.endsWith("/branches")) return route.fulfill({ json: { items: [{ id: branchId, name: "Central" }], page: 1, pageSize: 100, total: 1, totalPages: 1 } });
  25 |     return route.fulfill({ status: 404, json: { message: `Unmocked ${path}` } });
  26 |   });
  27 |   await page.goto("/admin/orders");
  28 |   await expect(page.getByRole("heading", { name: "Orders", exact: true })).toBeVisible();
> 29 |   await expect(page.getByRole("link", { name: /CC-2026-0001/ })).toBeVisible();
     |                                                                  ^ Error: expect(locator).toBeVisible() failed
  30 |   await expect(page.getByRole("link", { name: "Assisted order", exact: true })).toBeVisible();
  31 |   await page.getByRole("button", { name: "View: Kanban" }).click();
  32 |   await expect(page.getByRole("table")).toBeVisible();
  33 |   await expect(page.getByLabel("Search orders")).toBeVisible();
  34 | });
  35 | 
  36 | test("payments inbox previews proof and confirms a bank transfer", async ({ page, baseURL }) => {
  37 |   await signInAs(page, baseURL, ["payments.view", "payments.confirm"]);
  38 |   let pending = true;
  39 |   await page.route("**/api/auth/admin/**", async route => {
  40 |     const path = new URL(route.request().url()).pathname;
  41 |     if (path.endsWith("/pending-bank-transfers")) return route.fulfill({ json: { items: pending ? [{ id: "b6666666-6666-4666-8666-666666666666", orderId, amount: 25000, currency: "NGN", method: "BankTransfer", provider: "Manual", reference: "TX-100", status: "PendingReview", proofUrl: "/proof.png", initiatedAtUtc: "2026-11-03T09:00:00Z", confirmedAtUtc: null }] : [], page: 1, pageSize: 20, total: pending ? 1 : 0, totalPages: 1 } });
  42 |     if (path.endsWith("/confirm")) { pending = false; return route.fulfill({ json: {} }); }
  43 |     return route.fulfill({ status: 404, json: { message: `Unmocked ${path}` } });
  44 |   });
  45 |   await page.goto("/admin/payments");
  46 |   await expect(page.getByRole("heading", { name: "Payments inbox" })).toBeVisible();
  47 |   await expect(page.getByRole("img", { name: "Bank transfer proof" })).toBeVisible();
  48 |   await page.getByRole("button", { name: "Confirm" }).click();
  49 |   await expect(page.getByText("No bank transfers awaiting review")).toBeVisible();
  50 | });
  51 | 
```