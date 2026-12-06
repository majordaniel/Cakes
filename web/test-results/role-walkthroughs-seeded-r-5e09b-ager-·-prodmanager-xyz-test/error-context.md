# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: role-walkthroughs.spec.ts >> seeded role walkthroughs >> xyz.localhost · Production Manager · prodmanager@xyz.test
- Location: tests\role-walkthroughs.spec.ts:76:9

# Error details

```
Error: expect(received).toEqual(expected) // deep equality

- Expected  - 0
+ Received  + 1

@@ -3,6 +3,7 @@
    "Orders",
    "Reports",
    "Production",
    "Collection",
    "Products",
+   "Inventory",
  ]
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
        - link "Reports" [ref=f1e11] [cursor=pointer]:
          - /url: /admin/reports
        - link "Production" [ref=f1e12] [cursor=pointer]:
          - /url: /admin/production
        - link "Collection" [ref=f1e13] [cursor=pointer]:
          - /url: /admin/collection
        - link "Products" [ref=f1e14] [cursor=pointer]:
          - /url: /admin/products
        - link "Inventory" [ref=f1e15] [cursor=pointer]:
          - /url: /admin/inventory
      - paragraph [ref=f1e16]: Your workspace is tailored to your role and assigned permissions.
    - generic [ref=f1e17]:
      - banner [ref=f1e18]:
        - generic [ref=f1e19]: Business workspace
        - link "View shop" [ref=f1e20] [cursor=pointer]:
          - /url: /
      - main [ref=f1e21]:
        - generic [ref=f1e22]:
          - generic [ref=f1e24]:
            - paragraph [ref=f1e25]: Daily operations · 04/12/2026
            - heading "Your workspace" [level=1] [ref=f1e26]
          - generic [ref=f1e27]:
            - article [ref=f1e28]:
              - generic [ref=f1e29]:
                - heading "Customer Service" [level=2] [ref=f1e30]
                - generic [ref=f1e31]: "26"
              - paragraph [ref=f1e32]: Open orders across your branches
              - link "View orders" [ref=f1e33] [cursor=pointer]:
                - /url: /admin/orders
            - article [ref=f1e34]:
              - generic [ref=f1e35]:
                - heading "Production" [level=2] [ref=f1e36]
                - generic [ref=f1e37]: "0"
              - paragraph [ref=f1e38]: Tickets due today
              - link "Open production board" [ref=f1e39] [cursor=pointer]:
                - /url: /admin/production
            - article [ref=f1e40]:
              - generic [ref=f1e41]:
                - heading "Collection" [level=2] [ref=f1e42]
                - generic [ref=f1e43]: "0"
              - paragraph [ref=f1e44]: Orders waiting for quality check
              - link "Open collection queue" [ref=f1e45] [cursor=pointer]:
                - /url: /admin/collection
          - generic [ref=f1e46]:
            - heading "Recent orders" [level=2] [ref=f1e47]
            - generic [ref=f1e48]:
              - link "DEMO-C29CAA-07-DELIVERYShared Demo Customer Out For Delivery" [ref=f1e49] [cursor=pointer]:
                - /url: /admin/orders/7bb9828c-5f66-4161-b51c-c851fafd1ae8
                - generic [ref=f1e50]:
                  - strong [ref=f1e51]: DEMO-C29CAA-07-DELIVERY
                  - text: Shared Demo Customer
                - generic [ref=f1e52]: Out For Delivery
              - link "SHARED-C29CAA-07-DELIVERYShared Demo Customer Out For Delivery" [ref=f1e53] [cursor=pointer]:
                - /url: /admin/orders/a2cb60bb-6a39-4a32-8faf-8fba4389be83
                - generic [ref=f1e54]:
                  - strong [ref=f1e55]: SHARED-C29CAA-07-DELIVERY
                  - text: Shared Demo Customer
                - generic [ref=f1e56]: Out For Delivery
              - link "DEMO-REPORT-C29CAA-IKEJAShared Demo Customer Completed" [ref=f1e57] [cursor=pointer]:
                - /url: /admin/orders/4dd008c2-8a1d-4726-92fb-acbd39aa1c08
                - generic [ref=f1e58]:
                  - strong [ref=f1e59]: DEMO-REPORT-C29CAA-IKEJA
                  - text: Shared Demo Customer
                - generic [ref=f1e60]: Completed
              - link "DEMO-C29CAA-10-DELIVERYShared Demo Customer Completed" [ref=f1e61] [cursor=pointer]:
                - /url: /admin/orders/6587dcf1-90cd-4ed2-b91f-67948431604b
                - generic [ref=f1e62]:
                  - strong [ref=f1e63]: DEMO-C29CAA-10-DELIVERY
                  - text: Shared Demo Customer
                - generic [ref=f1e64]: Completed
              - link "SHARED-C29CAA-10-DELIVERYShared Demo Customer Completed" [ref=f1e65] [cursor=pointer]:
                - /url: /admin/orders/fb43a758-2184-4f94-b48a-9f355ba626c4
                - generic [ref=f1e66]:
                  - strong [ref=f1e67]: SHARED-C29CAA-10-DELIVERY
                  - text: Shared Demo Customer
                - generic [ref=f1e68]: Completed
              - link "DEMO-C29CAA-09-DELIVERYShared Demo Customer Collected" [ref=f1e69] [cursor=pointer]:
                - /url: /admin/orders/bf85c5b4-89bb-4460-bf31-6b028dbdddb8
                - generic [ref=f1e70]:
                  - strong [ref=f1e71]: DEMO-C29CAA-09-DELIVERY
                  - text: Shared Demo Customer
                - generic [ref=f1e72]: Collected
  - button "Open Next.js Dev Tools" [ref=f1e78] [cursor=pointer]
  - alert [ref=f1e82]
```

# Test source

```ts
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
  31  |   { label: "Customers", permission: "customers.view" }, { label: "Team & roles", permission: "staff.manage" },
  32  |   { label: "Settings", permission: "tenant.settings.view" },
  33  | ];
  34  | const expectedMenuByRole: Record<string, string[]> = {
  35  |   "Business Owner": adminMenu.map(item => item.label),
  36  |   "Finance Manager": ["Overview", "Orders", "Payments", "Refunds", "Expenses", "Cash-up", "Ledger", "Reconciliation", "Tax summary", "Outstanding balances", "Period close", "Reports", "Products", "Customers"],
  37  |   "Branch Manager 1 (branch 1)": ["Overview", "Orders", "Assisted Order Entry", "Payments", "Refunds", "Expenses", "Cash-up", "Ledger", "Tax summary", "Outstanding balances", "Reports", "Customer requests", "Production", "Collection", "Logistics", "Products", "Customers", "Team & roles"],
  38  |   "Branch Manager 2 (branch 2)": ["Overview", "Orders", "Assisted Order Entry", "Payments", "Refunds", "Expenses", "Cash-up", "Ledger", "Tax summary", "Outstanding balances", "Reports", "Customer requests", "Production", "Collection", "Logistics", "Products", "Customers", "Team & roles"],
  39  |   "Customer Service": ["Overview", "Orders", "Assisted Order Entry", "Payments", "Refunds", "Reports", "Customer requests", "Production", "Collection", "Logistics", "Products", "Customers"],
  40  |   "Production Manager": ["Overview", "Orders", "Reports", "Production", "Collection", "Products"],
  41  |   Baker: ["Production", "Products"], Decorator: ["Production", "Products"],
  42  |   "Collection Officer": ["Overview", "Orders", "Production", "Collection", "Logistics", "Products"],
  43  |   "Logistics Officer": ["Overview", "Orders", "Reports", "Collection", "Logistics", "Products", "Customers"],
  44  |   "Rider 1": ["My Rider Route"], "Rider 2": ["My Rider Route"],
  45  |   "Store Keeper": ["Reports", "Production", "Products"], Marketing: ["Reports", "Categories", "Products", "Settings"],
  46  | };
  47  | 
  48  | async function signIn(page: Page, row: Credential) {
  49  |   await page.context().setExtraHTTPHeaders({ "x-forwarded-host": row.host });
  50  |   const origin = `http://${row.host}:3000`;
  51  |   if (row.type === "customer") {
  52  |     await page.goto(`${origin}/login`, { waitUntil: "domcontentloaded" });
  53  |     await page.getByLabel("Email or phone").fill(row.email);
  54  |     await page.getByLabel("Password").fill(row.password);
  55  |     const login = page.waitForResponse(response => response.url().includes("/api/auth/customer/login") && response.request().method() === "POST", { timeout: 20_000 });
  56  |     await page.getByRole("button", { name: "Sign in" }).click({ timeout: 15_000 });
  57  |     const loginResponse = await login;
  58  |     expect(loginResponse.ok()).toBe(true);
  59  |     await expect.poll(async () => (await page.context().cookies()).some(cookie => cookie.name === "customer_access_token")).toBe(true);
  60  |     await expect(page).toHaveURL(/\/account(?:$|\?)/, { timeout: 30_000 });
  61  |     await expect(page.getByRole("heading", { name: /Welcome,/ })).toBeVisible({ timeout: 45_000 });
  62  |     return;
  63  |   }
  64  |   const master = row.host === "localhost";
  65  |   await page.goto(master ? `${origin}/` : `${origin}/admin/login`, { waitUntil: "domcontentloaded" });
  66  |   await expect(page.getByRole("heading", { name: master ? "Super Admin sign in" : "Staff sign in" })).toBeVisible();
  67  |   await page.getByLabel("Work email").fill(row.email);
  68  |   await page.getByLabel("Password").fill(row.password);
  69  |   await page.getByRole("button", { name: "Sign in" }).click();
  70  |   await expect(page).toHaveURL(master ? /\/platform$/ : /\/admin$/, { timeout: 90_000 });
  71  | }
  72  | 
  73  | test.describe("seeded role walkthroughs", () => {
  74  |   test.setTimeout(15 * 60_000);
  75  |   for (const row of credentials) {
  76  |     test(row.host + " · " + row.role + " · " + row.email, async ({ page }) => {
  77  |       await signIn(page, row);
  78  |       if (row.type === "customer") {
  79  |         await expect(page.getByRole("heading", { name: /Welcome,/ })).toBeVisible({ timeout: 45_000 });
  80  |         await expect(page.getByRole("link", { name: "View all orders" })).toBeVisible();
  81  |         await page.getByRole("button", { name: /My account/i }).click();
  82  |         await expect(page.getByRole("navigation", { name: "Customer menu" }).getByRole("button", { name: "Sign out" })).toBeVisible();
  83  |         return;
  84  |       }
  85  |       if (row.host === "localhost") {
  86  |         const nav = page.getByRole("navigation", { name: "Platform navigation" });
  87  |         await expect(nav.getByRole("link", { name: "Dashboard" })).toBeVisible();
  88  |         await expect(nav.getByRole("link", { name: "Tenants" })).toBeVisible();
  89  |         await expect(nav.getByRole("link", { name: "Domains" })).toBeVisible();
  90  |         await expect(page.getByText("Coming in Phase 6").first()).toBeVisible();
  91  |         if (row.role === "Platform Support") await expect(page.getByRole("button", { name: "Create tenant" })).toHaveCount(0);
  92  |         return;
  93  |       }
  94  |       const session = await page.evaluate(async () => fetch("/api/auth/admin/session").then(response => response.json() as Promise<{ permissions: string[] }>));
  95  |       const nav = page.getByRole("navigation", { name: "Admin navigation" });
  96  |       const actual = (await nav.getByRole("link").allTextContents()).map(label => label.trim());
  97  |       const expected = expectedMenuByRole[row.role];
  98  |       expect(expected, "A6 menu definition for " + row.role).toBeDefined();
  99  |       const calculated = adminMenu.filter(item => item.permission
  100 |         ? session.permissions.includes(item.permission)
  101 |         : item.any!.some(permission => session.permissions.includes(permission))).map(item => item.label);
> 102 |       expect(actual).toEqual(calculated);
      |                      ^ Error: expect(received).toEqual(expected) // deep equality
  103 |       expect(actual).toEqual(expected);
  104 |       await expect(page.getByRole("main").getByRole("heading", { name: /dashboard|workspace/i }).first()).toBeVisible();
  105 |       const primaryPath: Record<string, string> = {
  106 |         "Business Owner": "/admin/reports", "Finance Manager": "/admin/refunds",
  107 |         "Branch Manager 1 (branch 1)": "/admin/orders", "Branch Manager 2 (branch 2)": "/admin/orders",
  108 |         "Customer Service": "/admin/orders/new", "Production Manager": "/admin/production",
  109 |         Baker: "/admin/production", Decorator: "/admin/production", "Collection Officer": "/admin/collection",
  110 |         "Logistics Officer": "/admin/logistics", "Rider 1": "/admin/rider", "Rider 2": "/admin/rider",
  111 |         "Store Keeper": "/admin/reports", Marketing: "/admin/reports",
  112 |       };
  113 |       if (primaryPath[row.role]) {
  114 |         await page.goto(`http://${row.host}:3000${primaryPath[row.role]}`);
  115 |         await expect(page.getByRole("heading").first()).toBeVisible();
  116 |         await expect(page.getByRole("alert").filter({ hasText: /\S/ })).toHaveCount(0);
  117 |       }
  118 |     });
  119 |   }
  120 | });
  121 | 
```