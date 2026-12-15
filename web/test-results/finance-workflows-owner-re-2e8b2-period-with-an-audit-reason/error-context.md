# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: finance-workflows.spec.ts >> owner reviews tax by branch and closes then reopens a period with an audit reason
- Location: tests\finance-workflows.spec.ts:8:5

# Error details

```
Error: expect(locator).toBeVisible() failed

Locator: getByText(/7,500\.00/).first()
Expected: visible
Timeout: 15000ms
Error: element(s) not found

Call log:
  - Expect "toBeVisible" getByText(/7,500\.00/).first() with timeout 15000ms
  - waiting for getByText(/7,500\.00/).first()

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
    - link "Payments":
      - /url: /admin/payments
    - link "Refunds":
      - /url: /admin/refunds
    - link "Expenses":
      - /url: /admin/expenses
    - link "Cash-up":
      - /url: /admin/cash-ups
    - link "Ledger":
      - /url: /admin/ledger
    - link "Reconciliation":
      - /url: /admin/reconciliation
    - link "Tax summary":
      - /url: /admin/tax
    - link "Outstanding balances":
      - /url: /admin/outstanding
    - link "Period close":
      - /url: /admin/periods
    - link "Reports":
      - /url: /admin/reports
    - link "Customer requests":
      - /url: /admin/order-requests
    - link "Production":
      - /url: /admin/production
    - link "Collection":
      - /url: /admin/collection
    - link "Logistics":
      - /url: /admin/logistics
    - link "My Rider Route":
      - /url: /admin/rider
    - link "Branches":
      - /url: /admin/branches
    - link "Categories":
      - /url: /admin/categories
    - link "Products":
      - /url: /admin/products
    - link "Coupons":
      - /url: /admin/coupons
    - link "Storefront content":
      - /url: /admin/cms
    - link "Inventory":
      - /url: /admin/inventory
    - link "Customers":
      - /url: /admin/customers
    - link "Customer care":
      - /url: /admin/customer-care
    - link "Reviews":
      - /url: /admin/reviews
    - link "Notifications":
      - /url: /admin/notifications
    - link "Team & roles":
      - /url: /admin/users
    - link "Settings":
      - /url: /admin/settings
  - paragraph: Your workspace is tailored to your role and assigned permissions.
- banner:
  - text: Business workspace
  - link "View shop":
    - /url: /
- main:
  - paragraph: Finance
  - heading "Tax summary" [level=1]
  - navigation "Finance pages":
    - link "Refunds":
      - /url: /admin/refunds
    - link "Expenses":
      - /url: /admin/expenses
    - link "Cash-up":
      - /url: /admin/cash-ups
    - link "Ledger":
      - /url: /admin/ledger
    - link "Reconciliation":
      - /url: /admin/reconciliation
    - link "Tax summary":
      - /url: /admin/tax
    - link "Outstanding balances":
      - /url: /admin/outstanding
    - link "Period close":
      - /url: /admin/periods
  - status: Loading branches
  - text: From
  - textbox "From": 2026-12-01
  - text: To
  - textbox "To": 2026-12-15
  - text: Branch
  - combobox "Branch":
    - option "All accessible branches" [selected]
  - text: Nothing to show yet.
```

# Test source

```ts
  1  | import { expect, test } from "@playwright/test";
  2  | 
  3  | const branchId = "d1111111-1111-4111-8111-111111111111";
  4  | const periodId = "d2222222-2222-4222-8222-222222222222";
  5  | const api = process.env.DEMO_API_BASE_URL ?? "http://127.0.0.1:5080";
  6  | const internalKey = process.env.INTERNAL_API_KEY ?? "CakeShop_Local_Internal_Api_Key_2026_ChangeMe!";
  7  | 
  8  | test("owner reviews tax by branch and closes then reopens a period with an audit reason", async ({ page, baseURL, request }) => {
  9  |   const login = await request.post(`${api}/api/v1/auth/staff/login`, { headers: { "X-Tenant-Host": "xyz.localhost", "X-Internal-Api-Key": internalKey }, data: { email: "owner@xyz.test", password: "Test@12345!" } });
  10 |   expect(login.status()).toBe(200);
  11 |   const session = await login.json() as { accessToken: string; refreshToken: string };
  12 |   const url = baseURL ?? "http://127.0.0.1:3000";
  13 |   await page.context().addCookies([
  14 |     { name: "staff_access_token", value: session.accessToken, url, httpOnly: true, sameSite: "Lax" },
  15 |     { name: "staff_refresh_token", value: session.refreshToken, url, httpOnly: true, sameSite: "Lax" },
  16 |   ]);
  17 |   let periods: { id: string; startDate: string; endDate: string; isLocked: boolean; closedByUserId: string; closedAtUtc: string; reopenedByUserId?: string; reopenedAtUtc?: string; reopenReason?: string }[] = [];
  18 |   await page.route("**/api/auth/admin/**", async route => {
  19 |     const request = route.request(); const path = new URL(request.url()).pathname; const json = (body: unknown, status = 200) => route.fulfill({ status, json: body });
  20 |     if (path.endsWith("/branches")) return json({ items: [{ id: branchId, name: "Central" }], page: 1, pageSize: 100, total: 1, totalPages: 1 });
  21 |     if (path.endsWith("/reports/finance/tax")) return json({ from: "2026-11-01", to: "2026-11-16", taxEnabled: true, configuredRate: 0.075, pricesIncludeTax: true, taxCollected: 7500, currency: "NGN", branches: [{ branchId, taxCollected: 7500, currency: "NGN" }] });
  22 |     if (path.endsWith("/finance-periods") && request.method() === "GET") return json(periods);
  23 |     if (path.endsWith("/finance-periods/close") && request.method() === "POST") { periods = [{ id: periodId, startDate: "2026-11-01", endDate: "2026-11-15", isLocked: true, closedByUserId: "finance-user", closedAtUtc: new Date().toISOString() }]; return json(periods[0]); }
  24 |     if (path.endsWith(`/finance-periods/${periodId}/reopen`) && request.method() === "POST") { const body = request.postDataJSON() as { reason: string }; periods = [{ ...periods[0], isLocked: false, reopenedByUserId: "owner-user", reopenedAtUtc: new Date().toISOString(), reopenReason: body.reason }]; return json(periods[0]); }
  25 |     return json({ message: `Unmocked ${request.method()} ${path}` }, 404);
  26 |   });
  27 | 
  28 |   await page.goto("/admin/tax");
  29 |   await expect(page.getByRole("heading", { name: "Tax summary", exact: true })).toBeVisible();
> 30 |   await expect(page.getByText(/7,500\.00/).first()).toBeVisible();
     |                                                     ^ Error: expect(locator).toBeVisible() failed
  31 |   await expect(page.getByRole("cell", { name: "Central" })).toBeVisible();
  32 | 
  33 |   await page.goto("/admin/periods");
  34 |   await page.getByRole("button", { name: "Close and lock period" }).click();
  35 |   await expect(page.getByText("Locked", { exact: true })).toBeVisible();
  36 |   page.once("dialog", dialog => dialog.accept("Approved correction after review"));
  37 |   await page.getByRole("button", { name: "Reopen" }).click();
  38 |   await expect(page.getByText("Approved correction after review")).toBeVisible();
  39 |   await expect(page.getByText("Open", { exact: true })).toBeVisible();
  40 | });
  41 | 
```