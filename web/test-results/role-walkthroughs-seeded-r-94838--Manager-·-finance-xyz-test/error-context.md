# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: role-walkthroughs.spec.ts >> seeded role walkthroughs >> xyz.localhost · Finance Manager · finance@xyz.test
- Location: tests\role-walkthroughs.spec.ts:76:9

# Error details

```
Error: expect(received).toEqual(expected) // deep equality

- Expected  - 0
+ Received  + 2

@@ -10,7 +10,9 @@
    "Tax summary",
    "Outstanding balances",
    "Period close",
    "Reports",
    "Products",
+   "Inventory",
    "Customers",
+   "Customer care",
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
        - link "Payments" [ref=f1e11] [cursor=pointer]:
          - /url: /admin/payments
        - link "Refunds" [ref=f1e12] [cursor=pointer]:
          - /url: /admin/refunds
        - link "Expenses" [ref=f1e13] [cursor=pointer]:
          - /url: /admin/expenses
        - link "Cash-up" [ref=f1e14] [cursor=pointer]:
          - /url: /admin/cash-ups
        - link "Ledger" [ref=f1e15] [cursor=pointer]:
          - /url: /admin/ledger
        - link "Reconciliation" [ref=f1e16] [cursor=pointer]:
          - /url: /admin/reconciliation
        - link "Tax summary" [ref=f1e17] [cursor=pointer]:
          - /url: /admin/tax
        - link "Outstanding balances" [ref=f1e18] [cursor=pointer]:
          - /url: /admin/outstanding
        - link "Period close" [ref=f1e19] [cursor=pointer]:
          - /url: /admin/periods
        - link "Reports" [ref=f1e20] [cursor=pointer]:
          - /url: /admin/reports
        - link "Products" [ref=f1e21] [cursor=pointer]:
          - /url: /admin/products
        - link "Inventory" [ref=f1e22] [cursor=pointer]:
          - /url: /admin/inventory
        - link "Customers" [ref=f1e23] [cursor=pointer]:
          - /url: /admin/customers
        - link "Customer care" [ref=f1e24] [cursor=pointer]:
          - /url: /admin/customer-care
      - paragraph [ref=f1e25]: Your workspace is tailored to your role and assigned permissions.
    - generic [ref=f1e26]:
      - banner [ref=f1e27]:
        - generic [ref=f1e28]: Business workspace
        - link "View shop" [ref=f1e29] [cursor=pointer]:
          - /url: /
      - main [ref=f1e30]:
        - generic [ref=f1e31]:
          - generic [ref=f1e32]:
            - generic [ref=f1e33]:
              - paragraph [ref=f1e34]: Business performance
              - heading "Finance dashboard" [level=1] [ref=f1e35]
              - paragraph [ref=f1e36]: 2026-11-05 to 2026-12-04
            - link "Open reports" [ref=f1e37] [cursor=pointer]:
              - /url: /admin/reports
          - generic [ref=f1e38]:
            - generic [ref=f1e39]:
              - text: From
              - textbox "From" [ref=f1e40]: 2026-11-05
            - generic [ref=f1e41]:
              - text: To
              - textbox "To" [ref=f1e42]: 2026-12-04
            - button "Updating…" [disabled] [ref=f1e44]
          - generic [ref=f1e45]:
            - article [ref=f1e46]:
              - paragraph [ref=f1e47]: Revenue
              - paragraph [ref=f1e48]: ₦1,004,934
              - paragraph [ref=f1e49]: Ledger sales revenue
            - article [ref=f1e50]:
              - paragraph [ref=f1e51]: Expenses
              - paragraph [ref=f1e52]: ₦222,750
              - paragraph [ref=f1e53]: Approved expenses posted to ledger
            - link [ref=f1e54] [cursor=pointer]:
              - /url: /admin/outstanding
              - paragraph [ref=f1e55]: Outstanding balances
              - paragraph [ref=f1e56]: ₦651,000
            - link [ref=f1e57] [cursor=pointer]:
              - /url: /admin/refunds
              - paragraph [ref=f1e58]: Awaiting finance review
              - paragraph [ref=f1e59]: — refunds · — expenses
          - generic [ref=f1e60]:
            - article [ref=f1e61]:
              - heading "Revenue versus expenses" [level=2] [ref=f1e62]
              - img "Report values shown as horizontal bars" [ref=f1e63]:
                - generic [ref=f1e64]:
                  - generic "Sales revenue" [ref=f1e65]
                  - strong [ref=f1e68]: NGN 1,004,934.48
                - generic [ref=f1e69]:
                  - generic "Tax payable" [ref=f1e70]
                  - strong [ref=f1e73]: NGN 62,609.27
                - generic [ref=f1e74]:
                  - generic "Store credit liability" [ref=f1e75]
                  - strong [ref=f1e78]: 6,000
                - generic [ref=f1e79]:
                  - generic "Discounts and goodwill" [ref=f1e80]
                  - strong [ref=f1e83]: "-6,000"
                - generic [ref=f1e84]:
                  - generic "Utilities expense" [ref=f1e85]
                  - strong [ref=f1e88]: NGN -74,250
                - generic [ref=f1e89]:
                  - generic "Cash" [ref=f1e90]
                  - strong [ref=f1e93]: "-87,406.25"
                - generic [ref=f1e94]:
                  - generic "Bank" [ref=f1e95]
                  - strong [ref=f1e98]: "-98,700"
                - generic [ref=f1e99]:
                  - generic "Refunds" [ref=f1e100]
                  - strong [ref=f1e103]: NGN -136,500
                - generic [ref=f1e104]:
                  - generic "Ingredients expense" [ref=f1e105]
                  - strong [ref=f1e108]: NGN -148,500
                - generic [ref=f1e109]:
                  - generic "Gateway clearing" [ref=f1e110]
                  - strong [ref=f1e113]: "-522,187.5"
            - article [ref=f1e114]:
              - heading "Outstanding balance ageing" [level=2] [ref=f1e115]
              - img "Report values shown as horizontal bars" [ref=f1e116]:
                - generic [ref=f1e117]:
                  - generic "0-30" [ref=f1e118]
                  - strong [ref=f1e121]: 651,000
            - article [ref=f1e122]:
              - heading "Pending and paid refunds" [level=2] [ref=f1e123]
              - img "Report values shown as horizontal bars" [ref=f1e124]:
                - generic [ref=f1e125]:
                  - generic "Demo full refund" [ref=f1e126]
                  - strong [ref=f1e129]: NGN 146,362.5
            - article [ref=f1e130]:
              - heading "Cash-up variances" [level=2] [ref=f1e131]
              - img "Report values shown as horizontal bars" [ref=f1e132]:
                - generic [ref=f1e133]:
                  - generic "XYZ Cakes & Pastries — Lekki" [ref=f1e134]
                  - strong [ref=f1e137]: 2,500
                - generic [ref=f1e138]:
                  - generic "XYZ Cakes & Pastries — Lekki" [ref=f1e139]
                  - strong [ref=f1e142]: 2,500
                - generic [ref=f1e143]:
                  - generic "XYZ Cakes & Pastries — Lekki" [ref=f1e144]
                  - strong [ref=f1e147]: 2,500
                - generic [ref=f1e148]:
                  - generic "XYZ Cakes & Pastries — Ikeja" [ref=f1e149]
                  - strong [ref=f1e152]: "0"
                - generic [ref=f1e153]:
                  - generic "XYZ Cakes & Pastries — Ikeja" [ref=f1e154]
                  - strong [ref=f1e157]: "0"
                - generic [ref=f1e158]:
                  - generic "XYZ Cakes & Pastries — Surulere" [ref=f1e159]
                  - strong [ref=f1e162]: "0"
                - generic [ref=f1e163]:
                  - generic "XYZ Cakes & Pastries — Surulere" [ref=f1e164]
                  - strong [ref=f1e167]: "0"
                - generic [ref=f1e168]:
                  - generic "XYZ Cakes & Pastries — Ikeja" [ref=f1e169]
                  - strong [ref=f1e172]: "0"
                - generic [ref=f1e173]:
                  - generic "XYZ Cakes & Pastries — Surulere" [ref=f1e174]
                  - strong [ref=f1e177]: "0"
          - generic [ref=f1e178]:
            - link "Review expenses" [ref=f1e179] [cursor=pointer]:
              - /url: /admin/expenses
            - link "Review refunds" [ref=f1e180] [cursor=pointer]:
              - /url: /admin/refunds
            - link "Cash-ups" [ref=f1e181] [cursor=pointer]:
              - /url: /admin/cash-ups
          - status [ref=f1e182]: Refreshing dashboard data
  - generic [ref=f1e187] [cursor=pointer]:
    - button "Open Next.js Dev Tools" [ref=f1e188]
    - generic [ref=f1e192]:
      - button "Open issues overlay" [ref=f1e193]:
        - generic [ref=f1e194]:
          - generic [aria-hidden] [ref=f1e195]: "5"
          - generic [ref=f1e196]: "6"
        - generic [ref=f1e197]:
          - text: Issue
          - generic [aria-hidden] [ref=f1e198]: s
      - button "Collapse issues badge" [ref=f1e199]
  - alert [ref=f1e202]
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