# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: role-walkthroughs.spec.ts >> seeded role walkthroughs >> abc.localhost · Branch Manager 1 (branch 1) · branchmanager1@abc.test
- Location: tests\role-walkthroughs.spec.ts:81:9

# Error details

```
Error: expect(received).toEqual(expected) // deep equality

- Expected  - 0
+ Received  + 3

@@ -13,8 +13,11 @@
    "Customer requests",
    "Production",
    "Collection",
    "Logistics",
    "Products",
+   "Inventory",
    "Customers",
+   "Customer care",
+   "Notifications",
    "Team & roles",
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
        - link "Expenses" [ref=f1e14] [cursor=pointer]:
          - /url: /admin/expenses
        - link "Cash-up" [ref=f1e15] [cursor=pointer]:
          - /url: /admin/cash-ups
        - link "Ledger" [ref=f1e16] [cursor=pointer]:
          - /url: /admin/ledger
        - link "Tax summary" [ref=f1e17] [cursor=pointer]:
          - /url: /admin/tax
        - link "Outstanding balances" [ref=f1e18] [cursor=pointer]:
          - /url: /admin/outstanding
        - link "Reports" [ref=f1e19] [cursor=pointer]:
          - /url: /admin/reports
        - link "Customer requests" [ref=f1e20] [cursor=pointer]:
          - /url: /admin/order-requests
        - link "Production" [ref=f1e21] [cursor=pointer]:
          - /url: /admin/production
        - link "Collection" [ref=f1e22] [cursor=pointer]:
          - /url: /admin/collection
        - link "Logistics" [ref=f1e23] [cursor=pointer]:
          - /url: /admin/logistics
        - link "Products" [ref=f1e24] [cursor=pointer]:
          - /url: /admin/products
        - link "Inventory" [ref=f1e25] [cursor=pointer]:
          - /url: /admin/inventory
        - link "Customers" [ref=f1e26] [cursor=pointer]:
          - /url: /admin/customers
        - link "Customer care" [ref=f1e27] [cursor=pointer]:
          - /url: /admin/customer-care
        - link "Notifications" [ref=f1e28] [cursor=pointer]:
          - /url: /admin/notifications
        - link "Team & roles" [ref=f1e29] [cursor=pointer]:
          - /url: /admin/users
      - generic [ref=f1e30]:
        - paragraph [ref=f1e31]: Your workspace is tailored to your role and assigned permissions.
        - button "Sign out" [ref=f1e32]
    - generic [ref=f1e33]:
      - banner [ref=f1e34]:
        - generic [ref=f1e35]: Business workspace
        - link "View shop" [ref=f1e36] [cursor=pointer]:
          - /url: /
      - main [ref=f1e37]:
        - generic [ref=f1e38]:
          - generic [ref=f1e39]:
            - generic [ref=f1e40]:
              - paragraph [ref=f1e41]: Business performance
              - heading "Branch dashboard" [level=1] [ref=f1e42]
              - paragraph [ref=f1e43]: 2026-11-19 to 2026-12-18 · ABC Bakery & Confectionery — Ikeja
            - link "Open reports" [ref=f1e44] [cursor=pointer]:
              - /url: /admin/reports
          - generic [ref=f1e45]:
            - generic [ref=f1e46]:
              - text: From
              - textbox "From" [ref=f1e47]: 2026-11-19
            - generic [ref=f1e48]:
              - text: To
              - textbox "To" [ref=f1e49]: 2026-12-18
            - generic [ref=f1e50]:
              - text: Assigned branch
              - combobox "Assigned branch" [ref=f1e51]:
                - option "ABC Bakery & Confectionery — Ikeja" [selected]
            - button "Update dashboard" [ref=f1e53]
          - generic [ref=f1e54]:
            - article [ref=f1e55]:
              - paragraph [ref=f1e56]: Sales in period
              - paragraph [ref=f1e57]: ₦801,100
              - paragraph [ref=f1e58]: Assigned branch only
            - article [ref=f1e59]:
              - paragraph [ref=f1e60]: Orders by status
              - paragraph [ref=f1e61]: "31"
              - paragraph [ref=f1e62]: Assigned branch only
            - link [ref=f1e63] [cursor=pointer]:
              - /url: /admin/production
              - paragraph [ref=f1e64]: Production tickets
              - paragraph [ref=f1e65]: "0"
            - link [ref=f1e66] [cursor=pointer]:
              - /url: /admin/logistics
              - paragraph [ref=f1e67]: Delivery success
              - paragraph [ref=f1e68]: 0%
          - generic [ref=f1e69]:
            - article [ref=f1e70]:
              - heading "Sales trend" [level=2] [ref=f1e71]
              - img "Report values shown as horizontal bars" [ref=f1e72]:
                - generic [ref=f1e73]:
                  - generic "2026-11-30" [ref=f1e74]
                  - strong [ref=f1e77]: 98,525
                - generic [ref=f1e78]:
                  - generic "2026-11-23" [ref=f1e79]
                  - strong [ref=f1e82]: 93,525
                - generic [ref=f1e83]:
                  - generic "2026-11-26" [ref=f1e84]
                  - strong [ref=f1e87]: 89,387.5
                - generic [ref=f1e88]:
                  - generic "2026-12-10" [ref=f1e89]
                  - strong [ref=f1e92]: 89,387.5
                - generic [ref=f1e93]:
                  - generic "2026-12-03" [ref=f1e94]
                  - strong [ref=f1e97]: 84,387.5
                - generic [ref=f1e98]:
                  - generic "2026-12-06" [ref=f1e99]
                  - strong [ref=f1e102]: 80,250
                - generic [ref=f1e103]:
                  - generic "2026-12-04" [ref=f1e104]
                  - strong [ref=f1e107]: 77,562.5
                - generic [ref=f1e108]:
                  - generic "2026-11-24" [ref=f1e109]
                  - strong [ref=f1e112]: 52,837.5
                - generic [ref=f1e113]:
                  - generic "2026-12-08" [ref=f1e114]
                  - strong [ref=f1e117]: 52,837.5
                - generic [ref=f1e118]:
                  - generic "2026-11-20" [ref=f1e119]
                  - strong [ref=f1e122]: 43,700
            - article [ref=f1e123]:
              - heading "Orders by status" [level=2] [ref=f1e124]
              - img "Report values shown as horizontal bars" [ref=f1e125]:
                - generic [ref=f1e126]:
                  - generic "ReadyForCollection" [ref=f1e127]
                  - strong [ref=f1e130]: 182,912.5
                - generic [ref=f1e131]:
                  - generic "Completed" [ref=f1e132]
                  - strong [ref=f1e135]: 166,950
                - generic [ref=f1e136]:
                  - generic "Refunded" [ref=f1e137]
                  - strong [ref=f1e140]: NGN 146,362.5
                - generic [ref=f1e141]:
                  - generic "Confirmed" [ref=f1e142]
                  - strong [ref=f1e145]: 137,225
                - generic [ref=f1e146]:
                  - generic "Cancelled" [ref=f1e147]
                  - strong [ref=f1e150]: 133,087.5
                - generic [ref=f1e151]:
                  - generic "Draft" [ref=f1e152]
                  - strong [ref=f1e155]: 91,537.5
                - generic [ref=f1e156]:
                  - generic "PaymentReview" [ref=f1e157]
                  - strong [ref=f1e160]: 89,387.5
                - generic [ref=f1e161]:
                  - generic "QualityCheck" [ref=f1e162]
                  - strong [ref=f1e165]: 80,250
                - generic [ref=f1e166]:
                  - generic "OutForDelivery" [ref=f1e167]
                  - strong [ref=f1e170]: 52,837.5
            - article [ref=f1e171]:
              - heading "Production throughput" [level=2] [ref=f1e172]
              - generic [ref=f1e173]: No chart data for this period.
            - article [ref=f1e174]:
              - heading "Delivery success" [level=2] [ref=f1e175]
              - img "Report values shown as horizontal bars" [ref=f1e176]:
                - generic [ref=f1e177]:
                  - generic "OutForDelivery" [ref=f1e178]
                  - strong [ref=f1e181]: "1"
                - generic [ref=f1e182]:
                  - generic "delivery-success-percent" [ref=f1e183]
                  - strong [ref=f1e186]: "0"
          - paragraph [ref=f1e187]: The report API limits these results to your assigned branch permissions.
  - button "Open Next.js Dev Tools" [ref=f1e193] [cursor=pointer]
  - alert [ref=f1e197]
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