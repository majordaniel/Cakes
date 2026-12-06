# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: role-walkthroughs.spec.ts >> seeded role walkthroughs >> abc.localhost · Branch Manager 1 (branch 1) · branchmanager1@abc.test
- Location: tests\role-walkthroughs.spec.ts:76:9

# Error details

```
Error: expect(received).toEqual(expected) // deep equality

- Expected  - 0
+ Received  + 2

@@ -13,8 +13,10 @@
    "Customer requests",
    "Production",
    "Collection",
    "Logistics",
    "Products",
+   "Inventory",
    "Customers",
+   "Customer care",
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
        - link "Team & roles" [ref=f1e28] [cursor=pointer]:
          - /url: /admin/users
      - paragraph [ref=f1e29]: Your workspace is tailored to your role and assigned permissions.
    - generic [ref=f1e30]:
      - banner [ref=f1e31]:
        - generic [ref=f1e32]: Business workspace
        - link "View shop" [ref=f1e33] [cursor=pointer]:
          - /url: /
      - main [ref=f1e34]:
        - generic [ref=f1e35]:
          - generic [ref=f1e36]:
            - generic [ref=f1e37]:
              - paragraph [ref=f1e38]: Business performance
              - heading "Branch dashboard" [level=1] [ref=f1e39]
              - paragraph [ref=f1e40]: 2026-11-05 to 2026-12-04 · ABC Bakery & Confectionery — Ikeja
            - link "Open reports" [ref=f1e41] [cursor=pointer]:
              - /url: /admin/reports
          - generic [ref=f1e42]:
            - generic [ref=f1e43]:
              - text: From
              - textbox "From" [ref=f1e44]: 2026-11-05
            - generic [ref=f1e45]:
              - text: To
              - textbox "To" [ref=f1e46]: 2026-12-04
            - generic [ref=f1e47]:
              - text: Assigned branch
              - combobox "Assigned branch" [ref=f1e48]:
                - option "ABC Bakery & Confectionery — Ikeja" [selected]
            - button "Update dashboard" [ref=f1e50]
          - generic [ref=f1e51]:
            - article [ref=f1e52]:
              - paragraph [ref=f1e53]: Sales in period
              - paragraph [ref=f1e54]: ₦872,213
              - paragraph [ref=f1e55]: Assigned branch only
            - article [ref=f1e56]:
              - paragraph [ref=f1e57]: Orders by status
              - paragraph [ref=f1e58]: "33"
              - paragraph [ref=f1e59]: Assigned branch only
            - link [ref=f1e60] [cursor=pointer]:
              - /url: /admin/production
              - paragraph [ref=f1e61]: Production tickets
              - paragraph [ref=f1e62]: "0"
            - link [ref=f1e63] [cursor=pointer]:
              - /url: /admin/logistics
              - paragraph [ref=f1e64]: Delivery success
              - paragraph [ref=f1e65]: 0%
          - generic [ref=f1e66]:
            - article [ref=f1e67]:
              - heading "Sales trend" [level=2] [ref=f1e68]
              - img "Report values shown as horizontal bars" [ref=f1e69]:
                - generic [ref=f1e70]:
                  - generic "2026-11-17" [ref=f1e71]
                  - strong [ref=f1e74]: 98,525
                - generic [ref=f1e75]:
                  - generic "2026-11-10" [ref=f1e76]
                  - strong [ref=f1e79]: 93,525
                - generic [ref=f1e80]:
                  - generic "2026-11-27" [ref=f1e81]
                  - strong [ref=f1e84]: 89,387.5
                - generic [ref=f1e85]:
                  - generic "2026-11-13" [ref=f1e86]
                  - strong [ref=f1e89]: 89,387.5
                - generic [ref=f1e90]:
                  - generic "2026-11-20" [ref=f1e91]
                  - strong [ref=f1e94]: 84,387.5
                - generic [ref=f1e95]:
                  - generic "2026-11-23" [ref=f1e96]
                  - strong [ref=f1e99]: 80,250
                - generic [ref=f1e100]:
                  - generic "2026-11-21" [ref=f1e101]
                  - strong [ref=f1e104]: 77,562.5
                - generic [ref=f1e105]:
                  - generic "2026-11-05" [ref=f1e106]
                  - strong [ref=f1e109]: 71,112.5
                - generic [ref=f1e110]:
                  - generic "2026-11-25" [ref=f1e111]
                  - strong [ref=f1e114]: 52,837.5
                - generic [ref=f1e115]:
                  - generic "2026-11-11" [ref=f1e116]
                  - strong [ref=f1e119]: 52,837.5
            - article [ref=f1e120]:
              - heading "Orders by status" [level=2] [ref=f1e121]
              - img "Report values shown as horizontal bars" [ref=f1e122]:
                - generic [ref=f1e123]:
                  - generic "ReadyForCollection" [ref=f1e124]
                  - strong [ref=f1e127]: 182,912.5
                - generic [ref=f1e128]:
                  - generic "Refunded" [ref=f1e129]
                  - strong [ref=f1e132]: NGN 146,362.5
                - generic [ref=f1e133]:
                  - generic "Confirmed" [ref=f1e134]
                  - strong [ref=f1e137]: 137,225
                - generic [ref=f1e138]:
                  - generic "Cancelled" [ref=f1e139]
                  - strong [ref=f1e142]: 133,087.5
                - generic [ref=f1e143]:
                  - generic "Draft" [ref=f1e144]
                  - strong [ref=f1e147]: 91,537.5
                - generic [ref=f1e148]:
                  - generic "Collected" [ref=f1e149]
                  - strong [ref=f1e152]: 89,387.5
                - generic [ref=f1e153]:
                  - generic "PaymentReview" [ref=f1e154]
                  - strong [ref=f1e157]: 89,387.5
                - generic [ref=f1e158]:
                  - generic "QualityCheck" [ref=f1e159]
                  - strong [ref=f1e162]: 80,250
                - generic [ref=f1e163]:
                  - generic "Completed" [ref=f1e164]
                  - strong [ref=f1e167]: 77,562.5
                - generic [ref=f1e168]:
                  - generic "Delivered" [ref=f1e169]
                  - strong [ref=f1e172]: 71,112.5
            - article [ref=f1e173]:
              - heading "Production throughput" [level=2] [ref=f1e174]
              - generic [ref=f1e175]: No chart data for this period.
            - article [ref=f1e176]:
              - heading "Delivery success" [level=2] [ref=f1e177]
              - img "Report values shown as horizontal bars" [ref=f1e178]:
                - generic [ref=f1e179]:
                  - generic "OutForDelivery" [ref=f1e180]
                  - strong [ref=f1e183]: "1"
                - generic [ref=f1e184]:
                  - generic "delivery-success-percent" [ref=f1e185]
                  - strong [ref=f1e188]: "0"
          - paragraph [ref=f1e189]: The report API limits these results to your assigned branch permissions.
  - button "Open Next.js Dev Tools" [ref=f1e195] [cursor=pointer]
  - alert [ref=f1e199]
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