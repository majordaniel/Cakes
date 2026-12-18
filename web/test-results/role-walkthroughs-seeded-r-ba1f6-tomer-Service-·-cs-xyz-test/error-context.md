# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: role-walkthroughs.spec.ts >> seeded role walkthroughs >> xyz.localhost · Customer Service · cs@xyz.test
- Location: tests\role-walkthroughs.spec.ts:81:9

# Error details

```
Error: expect(received).toEqual(expected) // deep equality

- Expected  - 0
+ Received  + 3

@@ -9,6 +9,9 @@
    "Production",
    "Collection",
    "Logistics",
    "Products",
    "Customers",
+   "Customer care",
+   "Reviews",
+   "Notifications",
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
        - link "Notifications" [ref=f1e23] [cursor=pointer]:
          - /url: /admin/notifications
      - generic [ref=f1e24]:
        - paragraph [ref=f1e25]: Your workspace is tailored to your role and assigned permissions.
        - button "Sign out" [ref=f1e26]
    - generic [ref=f1e27]:
      - banner [ref=f1e28]:
        - generic [ref=f1e29]: Business workspace
        - link "View shop" [ref=f1e30] [cursor=pointer]:
          - /url: /
      - main [ref=f1e31]:
        - generic [ref=f1e32]:
          - generic [ref=f1e33]:
            - generic [ref=f1e34]:
              - paragraph [ref=f1e35]: Daily operations · 18/12/2026
              - heading "Your workspace" [level=1] [ref=f1e36]
            - link "Create assisted order" [ref=f1e37] [cursor=pointer]:
              - /url: /admin/orders/new
          - generic [ref=f1e38]:
            - article [ref=f1e39]:
              - generic [ref=f1e40]:
                - heading "Customer Service" [level=2] [ref=f1e41]
                - generic [ref=f1e42]: "21"
              - paragraph [ref=f1e43]: Open orders across your branches
              - link "View orders" [ref=f1e44] [cursor=pointer]:
                - /url: /admin/orders
            - article [ref=f1e45]:
              - generic [ref=f1e46]:
                - heading "Production" [level=2] [ref=f1e47]
                - generic [ref=f1e48]: "0"
              - paragraph [ref=f1e49]: Tickets due today
              - link "Open production board" [ref=f1e50] [cursor=pointer]:
                - /url: /admin/production
            - article [ref=f1e51]:
              - generic [ref=f1e52]:
                - heading "Collection" [level=2] [ref=f1e53]
                - generic [ref=f1e54]: "0"
              - paragraph [ref=f1e55]: Orders waiting for quality check
              - link "Open collection queue" [ref=f1e56] [cursor=pointer]:
                - /url: /admin/collection
            - article [ref=f1e57]:
              - generic [ref=f1e58]:
                - heading "Logistics" [level=2] [ref=f1e59]
                - generic [ref=f1e60]: "0"
              - paragraph [ref=f1e61]: Signed-out delivery orders today
              - link "Open dispatch board" [ref=f1e62] [cursor=pointer]:
                - /url: /admin/logistics
          - link [ref=f1e63] [cursor=pointer]:
            - /url: /admin/payments
            - strong [ref=f1e64]: "Payments inbox:"
            - text: 2 bank transfer(s) awaiting review
          - generic [ref=f1e65]:
            - heading "Recent orders" [level=2] [ref=f1e66]
            - generic [ref=f1e67]:
              - link "DEMO-72B96A-07-DELIVERYShared Demo Customer Out For Delivery" [ref=f1e68] [cursor=pointer]:
                - /url: /admin/orders/f54be339-ffc8-41c5-8faf-692e0d64b50c
                - generic [ref=f1e69]:
                  - strong [ref=f1e70]: DEMO-72B96A-07-DELIVERY
                  - text: Shared Demo Customer
                - generic [ref=f1e71]: Out For Delivery
              - link "SHARED-72B96A-07-DELIVERYShared Demo Customer Out For Delivery" [ref=f1e72] [cursor=pointer]:
                - /url: /admin/orders/f713aca0-cbd3-401a-ab05-7e96afed1d31
                - generic [ref=f1e73]:
                  - strong [ref=f1e74]: SHARED-72B96A-07-DELIVERY
                  - text: Shared Demo Customer
                - generic [ref=f1e75]: Out For Delivery
              - link "DEMO-REPORT-72B96A-IKEJAShared Demo Customer Completed" [ref=f1e76] [cursor=pointer]:
                - /url: /admin/orders/f1d76443-27ba-4f88-a259-371f7346483b
                - generic [ref=f1e77]:
                  - strong [ref=f1e78]: DEMO-REPORT-72B96A-IKEJA
                  - text: Shared Demo Customer
                - generic [ref=f1e79]: Completed
              - link "DEMO-72B96A-10-DELIVERYShared Demo Customer Completed" [ref=f1e80] [cursor=pointer]:
                - /url: /admin/orders/118e230c-42ca-4088-bb9d-604f94d6b467
                - generic [ref=f1e81]:
                  - strong [ref=f1e82]: DEMO-72B96A-10-DELIVERY
                  - text: Shared Demo Customer
                - generic [ref=f1e83]: Completed
              - link "SHARED-72B96A-10-DELIVERYShared Demo Customer Completed" [ref=f1e84] [cursor=pointer]:
                - /url: /admin/orders/fcbacfa4-2eb3-443a-b838-eedf50904d8c
                - generic [ref=f1e85]:
                  - strong [ref=f1e86]: SHARED-72B96A-10-DELIVERY
                  - text: Shared Demo Customer
                - generic [ref=f1e87]: Completed
              - link "DEMO-72B96A-09-DELIVERYShared Demo Customer Completed" [ref=f1e88] [cursor=pointer]:
                - /url: /admin/orders/e22c95c2-0d0e-4c5a-9b05-a69b71792d34
                - generic [ref=f1e89]:
                  - strong [ref=f1e90]: DEMO-72B96A-09-DELIVERY
                  - text: Shared Demo Customer
                - generic [ref=f1e91]: Completed
  - button "Open Next.js Dev Tools" [ref=f1e97] [cursor=pointer]
  - alert [ref=f1e101]
```

# Test source

```ts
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
> 110 |       expect(actual).toEqual(expected);
      |                      ^ Error: expect(received).toEqual(expected) // deep equality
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