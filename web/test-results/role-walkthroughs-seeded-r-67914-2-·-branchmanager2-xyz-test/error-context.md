# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: role-walkthroughs.spec.ts >> seeded role walkthroughs >> xyz.localhost · Branch Manager 2 (branch 2) · branchmanager2@xyz.test
- Location: tests\role-walkthroughs.spec.ts:80:9

# Error details

```
Error: expect(locator).toBeVisible() failed

Locator: getByRole('heading', { name: 'Staff sign in' })
Expected: visible
Timeout: 15000ms
Error: element(s) not found

Call log:
  - Expect "toBeVisible" getByRole('heading', { name: 'Staff sign in' }) with timeout 15000ms
  - waiting for getByRole('heading', { name: 'Staff sign in' })

```

```yaml
- status: Loading workspace…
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
  33  |   { label: "Customers", permission: "customers.view" }, { label: "Team & roles", permission: "staff.manage" },
  34  |   { label: "Customer care", permission: "customers.view" }, { label: "Reviews", permission: "reviews.view" },
  35  |   { label: "Notifications", any: ["notifications.view", "notifications.manage", "notifications.preferences"] },
  36  |   { label: "Settings", permission: "tenant.settings.view" },
  37  | ];
  38  | const expectedMenuByRole: Record<string, string[]> = {
  39  |   "Business Owner": adminMenu.map(item => item.label),
  40  |   "Finance Manager": ["Overview", "Orders", "Payments", "Refunds", "Expenses", "Cash-up", "Ledger", "Reconciliation", "Tax summary", "Outstanding balances", "Period close", "Reports", "Products", "Customers"],
  41  |   "Branch Manager 1 (branch 1)": ["Overview", "Orders", "Assisted Order Entry", "Payments", "Refunds", "Expenses", "Cash-up", "Ledger", "Tax summary", "Outstanding balances", "Reports", "Customer requests", "Production", "Collection", "Logistics", "Products", "Customers", "Team & roles"],
  42  |   "Branch Manager 2 (branch 2)": ["Overview", "Orders", "Assisted Order Entry", "Payments", "Refunds", "Expenses", "Cash-up", "Ledger", "Tax summary", "Outstanding balances", "Reports", "Customer requests", "Production", "Collection", "Logistics", "Products", "Customers", "Team & roles"],
  43  |   "Customer Service": ["Overview", "Orders", "Assisted Order Entry", "Payments", "Refunds", "Reports", "Customer requests", "Production", "Collection", "Logistics", "Products", "Customers"],
  44  |   "Production Manager": ["Overview", "Orders", "Reports", "Production", "Collection", "Products"],
  45  |   Baker: ["Production", "Products"], Decorator: ["Production", "Products"],
  46  |   "Collection Officer": ["Overview", "Orders", "Production", "Collection", "Logistics", "Products"],
  47  |   "Logistics Officer": ["Overview", "Orders", "Reports", "Collection", "Logistics", "Products", "Customers"],
  48  |   "Rider 1": ["My Rider Route"], "Rider 2": ["My Rider Route"],
  49  |   "Store Keeper": ["Reports", "Production", "Products", "Inventory"], Marketing: ["Reports", "Categories", "Products", "Coupons", "Storefront content", "Reviews", "Notifications", "Settings"],
  50  | };
  51  | 
  52  | async function signIn(page: Page, row: Credential) {
  53  |   await page.context().setExtraHTTPHeaders({ "x-forwarded-host": row.host });
  54  |   const origin = `http://${row.host}:3000`;
  55  |   if (row.type === "customer") {
  56  |     await page.goto(`${origin}/login`, { waitUntil: "domcontentloaded" });
  57  |     await page.getByLabel("Email or phone").fill(row.email);
  58  |     await page.getByLabel("Password").fill(row.password);
  59  |     const login = page.waitForResponse(response => response.url().includes("/api/auth/customer/login") && response.request().method() === "POST", { timeout: 20_000 });
  60  |     await page.getByRole("button", { name: "Sign in" }).click({ timeout: 15_000 });
  61  |     const loginResponse = await login;
  62  |     expect(loginResponse.ok()).toBe(true);
  63  |     await expect.poll(async () => (await page.context().cookies()).some(cookie => cookie.name === "customer_access_token")).toBe(true);
  64  |     await expect(page).toHaveURL(/\/account(?:$|\?)/, { timeout: 30_000 });
  65  |     await expect(page.getByRole("heading", { name: /Welcome,/ })).toBeVisible({ timeout: 45_000 });
  66  |     return;
  67  |   }
  68  |   const master = row.host === "localhost";
  69  |   await page.goto(master ? `${origin}/` : `${origin}/admin/login`, { waitUntil: "domcontentloaded" });
> 70  |   await expect(page.getByRole("heading", { name: master ? "Super Admin sign in" : "Staff sign in" })).toBeVisible();
      |                                                                                                       ^ Error: expect(locator).toBeVisible() failed
  71  |   await page.getByLabel("Work email").fill(row.email);
  72  |   await page.getByLabel("Password").fill(row.password);
  73  |   await page.getByRole("button", { name: "Sign in" }).click();
  74  |   await expect(page).toHaveURL(master ? /\/platform$/ : /\/admin$/, { timeout: 90_000 });
  75  | }
  76  | 
  77  | test.describe("seeded role walkthroughs", () => {
  78  |   test.setTimeout(15 * 60_000);
  79  |   for (const row of credentials) {
  80  |     test(row.host + " · " + row.role + " · " + row.email, async ({ page }) => {
  81  |       await signIn(page, row);
  82  |       if (row.type === "customer") {
  83  |         await expect(page.getByRole("heading", { name: /Welcome,/ })).toBeVisible({ timeout: 45_000 });
  84  |         await expect(page.getByRole("link", { name: "View all orders" })).toBeVisible();
  85  |         await page.getByRole("button", { name: /My account/i }).click();
  86  |         await expect(page.getByRole("navigation", { name: "Customer menu" }).getByRole("button", { name: "Sign out" })).toBeVisible();
  87  |         return;
  88  |       }
  89  |       if (row.host === "localhost") {
  90  |         const nav = page.getByRole("navigation", { name: "Platform navigation" });
  91  |         await expect(nav.getByRole("link", { name: "Dashboard" })).toBeVisible();
  92  |         await expect(nav.getByRole("link", { name: "Tenants" })).toBeVisible();
  93  |         await expect(nav.getByRole("link", { name: "Domains" })).toBeVisible();
  94  |         await expect(page.getByText("Coming in Phase 6").first()).toBeVisible();
  95  |         if (row.role === "Platform Support") await expect(page.getByRole("button", { name: "Create tenant" })).toHaveCount(0);
  96  |         return;
  97  |       }
  98  |       const session = await page.evaluate(async () => fetch("/api/auth/admin/session").then(response => response.json() as Promise<{ permissions: string[] }>));
  99  |       const nav = page.getByRole("navigation", { name: "Admin navigation" });
  100 |       const actual = (await nav.getByRole("link").allTextContents()).map(label => label.trim());
  101 |       const expected = expectedMenuByRole[row.role];
  102 |       expect(expected, "A6 menu definition for " + row.role).toBeDefined();
  103 |       const calculated = adminMenu.filter(item => item.permission
  104 |         ? session.permissions.includes(item.permission)
  105 |         : item.any!.some(permission => session.permissions.includes(permission))).map(item => item.label);
  106 |       expect(actual).toEqual(calculated);
  107 |       expect(actual).toEqual(expected);
  108 |       await expect(page.getByRole("main").getByRole("heading", { name: /dashboard|workspace/i }).first()).toBeVisible();
  109 |       const primaryPath: Record<string, string> = {
  110 |         "Business Owner": "/admin/reports", "Finance Manager": "/admin/refunds",
  111 |         "Branch Manager 1 (branch 1)": "/admin/orders", "Branch Manager 2 (branch 2)": "/admin/orders",
  112 |         "Customer Service": "/admin/orders/new", "Production Manager": "/admin/production",
  113 |         Baker: "/admin/production", Decorator: "/admin/production", "Collection Officer": "/admin/collection",
  114 |         "Logistics Officer": "/admin/logistics", "Rider 1": "/admin/rider", "Rider 2": "/admin/rider",
  115 |         "Store Keeper": "/admin/inventory/ingredients", Marketing: "/admin/cms",
  116 |       };
  117 |       if (primaryPath[row.role]) {
  118 |         await page.goto(`http://${row.host}:3000${primaryPath[row.role]}`);
  119 |         await expect(page.getByRole("heading").first()).toBeVisible();
  120 |         await expect(page.getByRole("alert").filter({ hasText: /\S/ })).toHaveCount(0);
  121 |       }
  122 |     });
  123 |   }
  124 | });
  125 | 
```