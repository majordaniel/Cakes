# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: role-walkthroughs.spec.ts >> seeded role walkthroughs >> xyz.localhost · Business Owner · owner@xyz.test
- Location: tests\role-walkthroughs.spec.ts:81:9

# Error details

```
Error: expect(locator).toBeVisible() failed

Locator: getByRole('button', { name: 'Sign out' })
Expected: visible
Timeout: 15000ms
Error: element(s) not found

Call log:
  - Expect "toBeVisible" getByRole('button', { name: 'Sign out' }) with timeout 15000ms
  - waiting for getByRole('button', { name: 'Sign out' })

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
  - paragraph: Business performance
  - heading "Owner dashboard" [level=1]
  - paragraph: 2026-11-19 to 2026-12-18
  - link "Open reports":
    - /url: /admin/reports
  - text: From
  - textbox "From": 2026-11-19
  - text: To
  - textbox "To": 2026-12-18
  - button "Updating…" [disabled]
  - article:
    - paragraph: Sales in period
    - paragraph: ₦0
    - paragraph: Across permitted branches
  - article:
    - paragraph: Orders in pipeline
    - paragraph: "0"
    - paragraph: Orders created in period
  - link "Late / at risk 0":
    - /url: /admin/reports
    - paragraph: Late / at risk
    - paragraph: "0"
  - article:
    - paragraph: Active branches
    - paragraph: "0"
    - paragraph: Configured locations
  - article:
    - heading "Sales by branch" [level=2]
    - text: No chart data for this period.
  - article:
    - heading "Orders by status" [level=2]
    - text: No chart data for this period.
  - article:
    - heading "Late order indicators" [level=2]
    - text: No chart data for this period.
  - article:
    - heading "Top products" [level=2]
    - text: No chart data for this period.
  - status: Refreshing dashboard data
- alert
```

# Test source

```ts
  1   | import { readFileSync } from "node:fs";
  2   | import { expect, test, type Page } from "@playwright/test";
  3   | 
  4   | type Credential = { host: string; type: string; role: string; email: string; password: string; landing: string };
  5   | const credentials = readFileSync("../TESTCREDENTIALS.md", "utf8")
  6   |   .split(/\r?\n/)
  7   |   .filter(line => line.startsWith("| \x60"))
  8   |   .map(line => {
  9   |     const cells = line.split("|").slice(1, -1).map(cell => cell.trim().replace(/^\x60|\x60$/g, ""));
  10  |     return { host: cells[0], type: cells[1], role: cells[2], email: cells[3], password: cells[4], landing: cells[5] };
  11  |   }) as Credential[];
  12  | 
  13  | const adminMenu: { label: string; permission?: string; any?: string[] }[] = [
  14  |   { label: "Overview", permission: "orders.view" }, { label: "Orders", permission: "orders.view" },
  15  |   { label: "Assisted Order Entry", permission: "orders.create" }, { label: "Payments", permission: "payments.view" },
  16  |   { label: "Refunds", any: ["refunds.request", "refunds.approve"] },
  17  |   { label: "Expenses", any: ["expenses.view", "expenses.manage", "expenses.approve", "finance.view", "finance.view-branch"] },
  18  |   { label: "Cash-up", any: ["cash-ups.view", "cash-ups.close", "cash-ups.approve", "finance.view", "finance.view-branch"] },
  19  |   { label: "Ledger", any: ["ledger.view", "finance.view", "finance.view-branch"] },
  20  |   { label: "Reconciliation", any: ["reconciliation.view", "reconciliation.manage", "finance.view"] },
  21  |   { label: "Tax summary", any: ["finance.reports", "finance.view", "finance.view-branch"] },
  22  |   { label: "Outstanding balances", any: ["finance.reports", "finance.view", "finance.view-branch"] },
  23  |   { label: "Period close", any: ["finance.period.close", "finance.period.reopen", "finance.view"] },
  24  |   { label: "Reports", any: ["reports.view", "reports.view-branch", "reports.view-limited", "reports.view-production", "reports.view-delivery", "reports.view-stock", "reports.view-marketing", "finance.reports"] },
  25  |   { label: "Customer requests", permission: "orders.manage" },
  26  |   { label: "Production", any: ["production.view", "production.manage", "production.update-own"] },
  27  |   { label: "Collection", any: ["collection.view", "collection.manage", "collection.sign-out"] },
  28  |   { label: "Logistics", any: ["delivery.view", "delivery.manage"] },
  29  |   { label: "My Rider Route", permission: "delivery.update-own" }, { label: "Branches", permission: "branches.manage" },
  30  |   { label: "Categories", permission: "catalog.manage" }, { label: "Products", permission: "catalog.view" },
  31  |   { label: "Coupons", permission: "promotions.manage" }, { label: "Storefront content", permission: "cms.manage" },
  32  |   { label: "Inventory", any: ["inventory.view", "inventory.manage"] },
  33  |   { label: "Customers", permission: "customers.view" }, { label: "Customer care", permission: "customers.view" },
  34  |   { label: "Reviews", permission: "reviews.view" },
  35  |   { label: "Notifications", any: ["notifications.view", "notifications.manage", "notifications.preferences"] },
  36  |   { label: "Team & roles", permission: "staff.manage" },
  37  |   { label: "Settings", permission: "tenant.settings.view" },
  38  | ];
  39  | const expectedMenuByRole: Record<string, string[]> = {
  40  |   "Business Owner": adminMenu.map(item => item.label),
  41  |   "Finance Manager": ["Overview", "Orders", "Payments", "Refunds", "Expenses", "Cash-up", "Ledger", "Reconciliation", "Tax summary", "Outstanding balances", "Period close", "Reports", "Products", "Inventory", "Customers", "Customer care", "Notifications"],
  42  |   "Branch Manager 1 (branch 1)": ["Overview", "Orders", "Assisted Order Entry", "Payments", "Refunds", "Expenses", "Cash-up", "Ledger", "Tax summary", "Outstanding balances", "Reports", "Customer requests", "Production", "Collection", "Logistics", "Products", "Customers", "Team & roles"],
  43  |   "Branch Manager 2 (branch 2)": ["Overview", "Orders", "Assisted Order Entry", "Payments", "Refunds", "Expenses", "Cash-up", "Ledger", "Tax summary", "Outstanding balances", "Reports", "Customer requests", "Production", "Collection", "Logistics", "Products", "Customers", "Team & roles"],
  44  |   "Customer Service": ["Overview", "Orders", "Assisted Order Entry", "Payments", "Refunds", "Reports", "Customer requests", "Production", "Collection", "Logistics", "Products", "Customers"],
  45  |   "Production Manager": ["Overview", "Orders", "Reports", "Production", "Collection", "Products"],
  46  |   Baker: ["Production", "Products"], Decorator: ["Production", "Products"],
  47  |   "Collection Officer": ["Overview", "Orders", "Production", "Collection", "Logistics", "Products"],
  48  |   "Logistics Officer": ["Overview", "Orders", "Reports", "Collection", "Logistics", "Products", "Customers"],
  49  |   "Rider 1": ["My Rider Route"], "Rider 2": ["My Rider Route"],
  50  |   "Store Keeper": ["Reports", "Production", "Products", "Inventory"], Marketing: ["Reports", "Categories", "Products", "Coupons", "Storefront content", "Reviews", "Notifications", "Settings"],
  51  | };
  52  | 
  53  | async function signIn(page: Page, row: Credential) {
  54  |   await page.context().setExtraHTTPHeaders({ "x-forwarded-host": row.host });
  55  |   const origin = `http://${row.host}:3000`;
  56  |   if (row.type === "customer") {
  57  |     await page.goto(`${origin}/login`, { waitUntil: "domcontentloaded" });
  58  |     await page.getByLabel("Email or phone").fill(row.email);
  59  |     await page.getByLabel("Password").fill(row.password);
  60  |     const login = page.waitForResponse(response => response.url().includes("/api/auth/customer/login") && response.request().method() === "POST", { timeout: 20_000 });
  61  |     await page.getByRole("button", { name: "Sign in" }).click({ timeout: 15_000 });
  62  |     const loginResponse = await login;
  63  |     expect(loginResponse.ok()).toBe(true);
  64  |     await expect.poll(async () => (await page.context().cookies()).some(cookie => cookie.name === "customer_access_token")).toBe(true);
  65  |     await expect(page).toHaveURL(/\/account(?:$|\?)/, { timeout: 30_000 });
  66  |     await expect(page.getByRole("heading", { name: /Welcome,/ })).toBeVisible({ timeout: 45_000 });
  67  |     return;
  68  |   }
  69  |   const master = row.host === "localhost";
  70  |   await page.goto(master ? `${origin}/` : `${origin}/admin/login`, { waitUntil: "domcontentloaded" });
  71  |   await expect(page.getByRole("heading", { name: master ? "Super Admin sign in" : "Staff sign in" })).toBeVisible();
  72  |   await page.getByLabel("Work email").fill(row.email);
  73  |   await page.getByLabel("Password").fill(row.password);
  74  |   await page.getByRole("button", { name: "Sign in" }).click();
  75  |   await expect(page).toHaveURL(master ? /\/platform$/ : /\/admin$/, { timeout: 90_000 });
  76  | }
  77  | 
  78  | test.describe("seeded role walkthroughs", () => {
  79  |   test.setTimeout(15 * 60_000);
  80  |   for (const row of credentials) {
  81  |     test(row.host + " · " + row.role + " · " + row.email, async ({ page }) => {
  82  |       await signIn(page, row);
  83  |       if (row.type === "customer") {
  84  |         await expect(page.getByRole("heading", { name: /Welcome,/ })).toBeVisible({ timeout: 45_000 });
  85  |         await expect(page.getByRole("link", { name: "View all orders" })).toBeVisible();
  86  |         await page.getByRole("button", { name: /My account/i }).click();
  87  |         await expect(page.getByRole("navigation", { name: "Customer menu" }).getByRole("button", { name: "Sign out" })).toBeVisible();
  88  |         return;
  89  |       }
  90  |       if (row.host === "localhost") {
  91  |         await expect(page.getByRole("button", { name: "Sign out" })).toBeVisible();
  92  |         const nav = page.getByRole("navigation", { name: "Platform navigation" });
  93  |         await expect(nav.getByRole("link", { name: "Dashboard" })).toBeVisible();
  94  |         await expect(nav.getByRole("link", { name: "Tenants" })).toBeVisible();
  95  |         await expect(nav.getByRole("link", { name: "Domains" })).toBeVisible();
  96  |         await expect(page.getByText("Coming in Phase 6").first()).toBeVisible();
  97  |         if (row.role === "Platform Support") await expect(page.getByRole("button", { name: "Create tenant" })).toHaveCount(0);
  98  |         return;
  99  |       }
> 100 |       await expect(page.getByRole("button", { name: "Sign out" })).toBeVisible();
      |                                                                    ^ Error: expect(locator).toBeVisible() failed
  101 |       const session = await page.evaluate(async () => fetch("/api/auth/admin/session").then(response => response.json() as Promise<{ permissions: string[] }>));
  102 |       const nav = page.getByRole("navigation", { name: "Admin navigation" });
  103 |       const actual = (await nav.getByRole("link").allTextContents()).map(label => label.trim());
  104 |       const expected = expectedMenuByRole[row.role];
  105 |       expect(expected, "A6 menu definition for " + row.role).toBeDefined();
  106 |       const calculated = adminMenu.filter(item => item.permission
  107 |         ? session.permissions.includes(item.permission)
  108 |         : item.any!.some(permission => session.permissions.includes(permission))).map(item => item.label);
  109 |       expect(actual).toEqual(calculated);
  110 |       expect(actual).toEqual(expected);
  111 |       await expect(page.getByRole("main").getByRole("heading", { name: /dashboard|workspace/i }).first()).toBeVisible();
  112 |       const primaryPath: Record<string, string> = {
  113 |         "Business Owner": "/admin/reports", "Finance Manager": "/admin/refunds",
  114 |         "Branch Manager 1 (branch 1)": "/admin/orders", "Branch Manager 2 (branch 2)": "/admin/orders",
  115 |         "Customer Service": "/admin/orders/new", "Production Manager": "/admin/production",
  116 |         Baker: "/admin/production", Decorator: "/admin/production", "Collection Officer": "/admin/collection",
  117 |         "Logistics Officer": "/admin/logistics", "Rider 1": "/admin/rider", "Rider 2": "/admin/rider",
  118 |         "Store Keeper": "/admin/inventory/ingredients", Marketing: "/admin/cms",
  119 |       };
  120 |       if (primaryPath[row.role]) {
  121 |         await page.goto(`http://${row.host}:3000${primaryPath[row.role]}`);
  122 |         await expect(page.getByRole("heading").first()).toBeVisible();
  123 |         await expect(page.getByRole("alert").filter({ hasText: /\S/ })).toHaveCount(0);
  124 |       }
  125 |     });
  126 |   }
  127 | });
  128 | 
  129 | test("unauthenticated entry screens do not show sign out", async ({ page }) => {
  130 |   await page.goto("http://localhost:3000/", { waitUntil: "domcontentloaded" });
  131 |   await expect(page.getByRole("button", { name: "Sign out" })).toHaveCount(0);
  132 | 
  133 |   await page.goto("http://xyz.localhost:3000/admin/login", { waitUntil: "domcontentloaded" });
  134 |   await expect(page.getByRole("button", { name: "Sign out" })).toHaveCount(0);
  135 | 
  136 |   await page.goto("http://xyz.localhost:3000/login", { waitUntil: "domcontentloaded" });
  137 |   await expect(page.getByRole("button", { name: "Sign out" })).toHaveCount(0);
  138 | });
  139 | 
```