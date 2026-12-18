# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: role-walkthroughs.spec.ts >> seeded role walkthroughs >> abc.localhost · Customer 2 (has store credit) · customer2@abc.test
- Location: tests\role-walkthroughs.spec.ts:81:9

# Error details

```
TimeoutError: locator.click: Timeout 15000ms exceeded.
Call log:
  - waiting for getByRole('button', { name: 'Sign in' })
    - locator resolved to <button disabled class="inline-flex h-10 items-center justify-center rounded-md px-4 py-2 text-sm font-medium transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring disabled:pointer-events-none disabled:opacity-50 bg-primary text-primary-foreground hover:opacity-90 w-full">Sign in</button>
  - attempting click action
    2 × waiting for element to be visible, enabled and stable
      - element is not enabled
    - retrying click action
    - waiting 20ms
    2 × waiting for element to be visible, enabled and stable
      - element is not enabled
    - retrying click action
      - waiting 100ms
    17 × waiting for element to be visible, enabled and stable
       - element is not enabled
     - retrying click action
       - waiting 500ms
    - waiting for element to be visible, enabled and stable

```

```
TimeoutError: page.waitForResponse: Timeout 20000ms exceeded while waiting for event "response"
```

# Page snapshot

```yaml
- generic [ref=e1]:
  - generic [ref=e2]:
    - banner [ref=e3]:
      - generic [ref=e4]:
        - link "ABC Bakery & Confectionery home" [ref=e5] [cursor=pointer]:
          - /url: /
          - img "ABC Bakery & Confectionery" [ref=e6]
          - generic [ref=e7]: ABC Bakery & Confectionery
        - navigation "Storefront" [ref=e8]:
          - link "Shop all" [ref=e9] [cursor=pointer]:
            - /url: /shop
          - link "My orders" [ref=e10] [cursor=pointer]:
            - /url: /account
          - link "Cart, 0 items" [ref=e11] [cursor=pointer]:
            - /url: /cart
            - text: Cart
            - generic [ref=e12]: "0"
          - link "Sign in" [ref=e13] [cursor=pointer]:
            - /url: /login
      - generic [ref=e15]:
        - generic [ref=e16]: Made to order, finished with care
        - generic [ref=e17]: Pickup and local delivery available
    - main [ref=e19]:
      - generic [ref=e20]:
        - generic [ref=e21]:
          - paragraph [ref=e22]: Welcome back
          - heading "Sign in to your account" [level=1] [ref=e23]
          - paragraph [ref=e24]: Your cake orders and favourites are waiting.
        - generic [ref=e25]:
          - generic [ref=e26]:
            - text: Email or phone
            - textbox "Email or phone" [ref=e27]: customer2@abc.test
          - generic [ref=e28]:
            - text: Password
            - textbox "Password" [active] [ref=e29]: Test@12345!
          - button "Sign in" [ref=e30]
        - paragraph [ref=e31]:
          - text: New here?
          - link "Create an account" [ref=e32] [cursor=pointer]:
            - /url: /register
    - contentinfo [ref=e33]:
      - generic [ref=e34]:
        - generic [ref=e35]:
          - paragraph [ref=e36]: ABC Bakery & Confectionery
          - paragraph [ref=e37]: Freshly made cakes and pastries for your celebrations.
          - link "hello@abc.test" [ref=e38] [cursor=pointer]:
            - /url: mailto:hello@abc.test
          - link "+2348000000100" [ref=e39] [cursor=pointer]:
            - /url: tel:+2348000000100
        - navigation "Store information" [ref=e40]:
          - link "Shop" [ref=e41] [cursor=pointer]:
            - /url: /shop
          - link "Track an order" [ref=e42] [cursor=pointer]:
            - /url: /track-order
          - link "FAQs" [ref=e43] [cursor=pointer]:
            - /url: /faq
          - link "Contact" [ref=e44] [cursor=pointer]:
            - /url: /contact
          - link "My account" [ref=e45] [cursor=pointer]:
            - /url: /account
        - navigation "Social media" [ref=e46]:
          - link "Instagram" [ref=e47] [cursor=pointer]:
            - /url: https://instagram.com/demo
  - button "Open Next.js Dev Tools" [ref=e53] [cursor=pointer]
  - alert [ref=e57]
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
> 60  |     const login = page.waitForResponse(response => response.url().includes("/api/auth/customer/login") && response.request().method() === "POST", { timeout: 20_000 });
      |                        ^ TimeoutError: page.waitForResponse: Timeout 20000ms exceeded while waiting for event "response"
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
  100 |       await expect(page.getByRole("button", { name: "Sign out" })).toBeVisible();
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