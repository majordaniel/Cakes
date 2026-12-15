# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: finance-report-journeys.spec.ts >> a branch manager only sees assigned branch reports and cannot request another branch
- Location: tests\finance-report-journeys.spec.ts:155:5

# Error details

```
Error: expect(locator).toBeAttached() failed

Locator: getByRole('option', { name: 'Ikeja' })
Expected: attached
Timeout: 15000ms
Error: element(s) not found

Call log:
  - Expect "toBeAttached" getByRole('option', { name: 'Ikeja' }) with timeout 15000ms
  - waiting for getByRole('option', { name: 'Ikeja' })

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
    - link "Tax summary":
      - /url: /admin/tax
    - link "Outstanding balances":
      - /url: /admin/outstanding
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
    - link "Products":
      - /url: /admin/products
    - link "Inventory":
      - /url: /admin/inventory
    - link "Customers":
      - /url: /admin/customers
    - link "Customer care":
      - /url: /admin/customer-care
    - link "Notifications":
      - /url: /admin/notifications
    - link "Team & roles":
      - /url: /admin/users
  - paragraph: Your workspace is tailored to your role and assigned permissions.
- banner:
  - text: Business workspace
  - link "View shop":
    - /url: /
- main:
  - paragraph: Insights
  - heading "Reports" [level=1]
  - paragraph: Compare activity by period and branch. Your access scope is enforced by the server.
  - text: Report
  - combobox "Report":
    - option "Sales" [selected]
    - option "Orders"
    - option "Production"
    - option "Collection & logistics"
    - option "Finance"
    - option "Customers"
  - text: Measure
  - combobox "Measure":
    - option "By day" [selected]
    - option "By week"
    - option "By month"
    - option "By branch"
    - option "By category"
    - option "By product"
    - option "By channel"
    - option "Payment method"
    - option "Average order value"
    - option "Top products"
    - option "Top customers"
  - text: From
  - textbox "From": 2026-11-16
  - text: To
  - textbox "To": 2026-12-15
  - text: Branch
  - combobox "Branch":
    - option "All permitted branches" [selected]
  - button "Loading…" [disabled]
  - button "Export CSV" [disabled]
  - button "Export XLSX" [disabled]
  - button "Export PDF" [disabled]
  - heading "Saved and scheduled reports" [level=2]
  - paragraph: Email this report with the current date, branch and measure filters.
  - text: Send to
  - textbox "Send to":
    - /placeholder: finance@example.com
  - text: Deliver at
  - textbox "Deliver at"
  - text: Attachment format
  - combobox "Attachment format":
    - option "Excel" [selected]
    - option "CSV"
    - option "PDF"
  - button "Schedule email" [disabled]
  - heading "Scheduled delivery queue" [level=3]
  - paragraph: No scheduled reports yet.
```

# Test source

```ts
  69  |   await page.route("**/api/auth/admin/**", async route => {
  70  |     const request = route.request(); const path = new URL(request.url()).pathname;
  71  |     const refund = { id: refundId, orderId, paymentId, amount: 60000, currency: "NGN", reason: "Customer changed the event date", destination: "OriginalPaymentMethod", status: refundStatus, createdAt: new Date().toISOString(), executionReference: refundStatus === "Paid" ? "CC-FIN-0001-REFUND" : null };
  72  |     if (path.endsWith("/v1/admin/branches")) return route.fulfill({ json: pageResult([{ id: branchA, name: "Ikeja" }]) });
  73  |     if (path.endsWith("/v1/admin/refunds") && request.method() === "GET") return route.fulfill({ json: pageResult([refund]) });
  74  |     if (path.endsWith(`/v1/admin/refunds/${refundId}/approve`)) { refundStatus = "Approved"; return route.fulfill({ json: { ...refund, status: refundStatus } }); }
  75  |     if (path.endsWith(`/v1/admin/refunds/${refundId}/execute`)) { refundStatus = "Paid"; return route.fulfill({ json: { ...refund, status: refundStatus } }); }
  76  |     if (path.endsWith("/v1/admin/ledger")) { ledgerRequested = true; return route.fulfill({ json: pageResult(refundStatus === "Paid" ? [
  77  |       { id: "ledger-refund-debit", entryDate: day, branchId: branchA, accountCode: "refunds", accountName: "Refunds", debit: 60000, credit: 0, currency: "NGN", sourceType: "Refund", sourceId: refundId, memo: "Paid refund: Customer changed the event date", orderNumber: "CC-FIN-0001", refundReason: "Customer changed the event date" },
  78  |       { id: "ledger-refund-credit", entryDate: day, branchId: branchA, accountCode: "gateway-clearing", accountName: "Gateway clearing", debit: 0, credit: 60000, currency: "NGN", sourceType: "Refund", sourceId: refundId, memo: "Paid refund", orderNumber: "CC-FIN-0001", refundReason: "Customer changed the event date" },
  79  |     ] : []) }); }
  80  |     return route.fulfill({ status: 404, json: { message: `Unmocked ${path}` } });
  81  |   });
  82  |   await page.goto("/admin/refunds");
  83  |   await page.getByRole("button", { name: "Approve" }).click();
  84  |   await expect(page.getByRole("cell", { name: "Approved" })).toBeVisible();
  85  |   page.once("dialog", dialog => dialog.accept("Gateway"));
  86  |   await page.getByRole("button", { name: "Execute" }).click();
  87  |   await expect(page.getByRole("cell", { name: "Paid" })).toBeVisible();
  88  |   await page.goto("/admin/ledger");
  89  |   await expect.poll(() => ledgerRequested).toBe(true);
  90  |   await expect(page.getByRole("cell", { name: "Refund", exact: true }).first()).toBeVisible();
  91  |   await page.goto("/account/transactions");
  92  |   await expect(page.getByText("Order cancellation refund")).toBeVisible();
  93  | });
  94  | 
  95  | test("an approved expense changes the finance P&L report", async ({ page, baseURL, request }) => {
  96  |   await staffCookie(page, request, baseURL, "finance@xyz.test");
  97  |   let expenseStatus = "Pending";
  98  |   await page.route("**/api/auth/admin/**", async route => {
  99  |     const request = route.request(); const path = new URL(request.url()).pathname;
  100 |     if (path.endsWith("/v1/admin/branches")) return route.fulfill({ json: pageResult([{ id: branchA, name: "Ikeja" }]) });
  101 |     if (path.endsWith("/v1/admin/expenses/categories")) return route.fulfill({ json: [{ id: "category-ingredients", name: "Ingredients", code: "ingredients", isActive: true }] });
  102 |     if (path.endsWith("/v1/admin/expenses") && request.method() === "GET") return route.fulfill({ json: pageResult(expenseStatus === "Pending" ? [{ id: expenseId, branchId: branchA, expenseCategoryId: "category-ingredients", categoryName: "Ingredients", amount: 32000, expenseDate: day, vendor: "Lagos Flour Co", status: expenseStatus }] : []) });
  103 |     if (path.endsWith("/v1/admin/expenses") && request.method() === "POST") { expenseStatus = "Pending"; return route.fulfill({ status: 201, json: { id: expenseId, branchId: branchA, expenseCategoryId: "category-ingredients", categoryName: "Ingredients", amount: 32000, expenseDate: day, vendor: "Lagos Flour Co", status: expenseStatus } }); }
  104 |     if (path.endsWith(`/v1/admin/expenses/${expenseId}/approve`)) { expenseStatus = "Approved"; return route.fulfill({ json: { id: expenseId, status: expenseStatus } }); }
  105 |     if (path.endsWith("/v1/admin/reports/finance")) {
  106 |       const items = [{ key: "sales-revenue", label: "Sales revenue", value: 245000, count: 6 }];
  107 |       if (expenseStatus === "Approved") items.push({ key: "expense-ingredients", label: "Ingredients expense", value: -32000, count: 1 });
  108 |       return route.fulfill({ json: report("finance", "pnl", items) });
  109 |     }
  110 |     if (path.endsWith("/v1/admin/reports/saved")) return route.fulfill({ json: [] });
  111 |     return route.fulfill({ status: 404, json: { message: `Unmocked ${path}` } });
  112 |   });
  113 | 
  114 |   await page.goto("/admin/expenses");
  115 |   const form = page.locator("form").first();
  116 |   await form.locator("select").nth(0).selectOption(branchA);
  117 |   await form.locator("select").nth(1).selectOption("category-ingredients");
  118 |   await form.getByPlaceholder("Amount").fill("32000");
  119 |   await form.locator('input[type="date"]').fill(day);
  120 |   await form.getByPlaceholder("Vendor").fill("Lagos Flour Co");
  121 |   await form.getByRole("button", { name: "Save expense" }).click();
  122 |   await expect(page.getByText("Lagos Flour Co")).toBeVisible();
  123 |   await page.getByRole("button", { name: "Approve" }).click();
  124 |   await expect(page.getByText("Expense approved.")).toBeVisible();
  125 | 
  126 |   await page.goto("/admin/reports");
  127 |   await page.getByLabel("Report").selectOption("finance");
  128 |   await page.getByLabel("Measure").selectOption("pnl");
  129 |   await expect(page.getByRole("rowheader", { name: "Ingredients expense" })).toBeVisible();
  130 |   await expect(page.getByText(/32,000/).first()).toBeVisible();
  131 | });
  132 | 
  133 | test("a locked period rejects confirmation of a backdated bank payment", async ({ page, baseURL, request }) => {
  134 |   await staffCookie(page, request, baseURL, "finance@xyz.test");
  135 |   let locked = false;
  136 |   await page.route("**/api/auth/admin/**", async route => {
  137 |     const request = route.request(); const path = new URL(request.url()).pathname;
  138 |     if (path.endsWith("/v1/admin/branches")) return route.fulfill({ json: pageResult([{ id: branchA, name: "Ikeja" }]) });
  139 |     if (path.endsWith("/v1/admin/finance-periods") && request.method() === "GET") return route.fulfill({ json: locked ? [{ id: periodId, startDate: "2026-11-01", endDate: "2026-11-30", isLocked: true, closedAtUtc: new Date().toISOString() }] : [] });
  140 |     if (path.endsWith("/v1/admin/finance-periods/close") && request.method() === "POST") { locked = true; return route.fulfill({ json: { id: periodId, startDate: "2026-11-01", endDate: "2026-11-30", isLocked: true, closedAtUtc: new Date().toISOString() } }); }
  141 |     if (path.endsWith("/v1/admin/payments/pending-bank-transfers")) return route.fulfill({ json: pageResult([{ id: paymentId, orderId, amount: 60000, currency: "NGN", method: "BankTransfer", provider: "Manual", reference: "BACKDATED-TRANSFER", status: "PendingReview", proofUrl: null, initiatedAtUtc: "2026-11-10T10:00:00Z", confirmedAtUtc: null }]) });
  142 |     if (path.endsWith(`/v1/admin/payments/${paymentId}/confirm`)) return route.fulfill({ status: 409, json: { code: "FINANCE_PERIOD_LOCKED", message: "Payment date is inside a locked finance period." } });
  143 |     return route.fulfill({ status: 404, json: { message: `Unmocked ${path}` } });
  144 |   });
  145 | 
  146 |   await page.goto("/admin/periods");
  147 |   await page.getByRole("button", { name: "Close and lock period" }).click();
  148 |   await expect(page.getByText("Locked", { exact: true })).toBeVisible();
  149 |   await page.goto("/admin/payments");
  150 |   await expect(page.getByText("BACKDATED-TRANSFER")).toBeVisible();
  151 |   await page.getByRole("button", { name: "Confirm" }).click();
  152 |   await expect(page.getByRole("status").getByText("Payment date is inside a locked finance period.")).toBeVisible();
  153 | });
  154 | 
  155 | test("a branch manager only sees assigned branch reports and cannot request another branch", async ({ page, baseURL, request }) => {
  156 |   await staffCookie(page, request, baseURL, "branchmanager1@xyz.test");
  157 |   await page.route("**/api/auth/admin/**", async route => {
  158 |     const request = route.request(); const url = new URL(request.url()); const path = url.pathname;
  159 |     if (path.endsWith("/v1/admin/branches")) return route.fulfill({ json: pageResult([{ id: branchA, name: "Ikeja" }]) });
  160 |     if (path.endsWith("/v1/admin/reports/saved")) return route.fulfill({ json: [] });
  161 |     if (path.endsWith("/v1/admin/reports/sales")) {
  162 |       if (url.searchParams.get("branchId") === branchB) return route.fulfill({ status: 403, json: { code: "FORBIDDEN", message: "Branch access denied." } });
  163 |       return route.fulfill({ json: report("sales", "day", [{ key: day, label: "Ikeja", value: 125000, count: 4, branchId: branchA }]) });
  164 |     }
  165 |     return route.fulfill({ status: 404, json: { message: `Unmocked ${path}` } });
  166 |   });
  167 |   await page.goto("/admin/reports");
  168 |   await expect(page.getByRole("heading", { name: "Reports", exact: true })).toBeVisible();
> 169 |   await expect(page.getByRole("option", { name: "Ikeja" })).toBeAttached();
      |                                                             ^ Error: expect(locator).toBeAttached() failed
  170 |   await expect(page.getByRole("option", { name: "Lekki" })).toHaveCount(0);
  171 |   await expect(page.getByRole("rowheader", { name: "Ikeja" })).toBeVisible();
  172 |   const status = await page.evaluate(async id => (await fetch(`/api/auth/admin/v1/admin/reports/sales?from=${new Date().toISOString().slice(0, 10)}&to=${new Date().toISOString().slice(0, 10)}&branchId=${id}`)).status, branchB);
  173 |   expect(status).toBe(403);
  174 |   await expect(page.getByText("Lekki", { exact: true })).toHaveCount(0);
  175 | });
  176 | 
  177 | test("report workspace exports data and schedules an email report", async ({ page, baseURL, request }) => {
  178 |   await staffCookie(page, request, baseURL, "owner@xyz.test");
  179 |   let scheduled: unknown[] = [];
  180 |   await page.route("**/api/auth/admin/**", async route => {
  181 |     const request = route.request(); const path = new URL(request.url()).pathname;
  182 |     if (path.endsWith("/v1/admin/branches")) return route.fulfill({ json: pageResult([{ id: branchA, name: "Ikeja" }, { id: branchB, name: "Lekki" }]) });
  183 |     if (path.endsWith("/v1/admin/reports/saved") && request.method() === "GET") return route.fulfill({ json: scheduled });
  184 |     if (path.endsWith("/v1/admin/reports/saved") && request.method() === "POST") { const body = request.postDataJSON() as { reportType: string; email: string; format: string; deliverAtUtc: string }; scheduled = [{ id: "saved-1", ...body, from: day, to: day, status: "Scheduled" }]; return route.fulfill({ status: 201, json: scheduled[0] }); }
  185 |     if (path.endsWith("/v1/admin/reports/sales/export")) return route.fulfill({ status: 200, contentType: "text/csv; charset=utf-8", body: "Key,Value\nIkeja,125000\n" });
  186 |     if (path.endsWith("/v1/admin/reports/sales")) return route.fulfill({ json: report("sales", "day", [{ key: day, label: "Ikeja", value: 125000, count: 4, branchId: branchA }]) });
  187 |     return route.fulfill({ status: 404, json: { message: `Unmocked ${path}` } });
  188 |   });
  189 |   await page.goto("/admin/reports");
  190 |   await expect(page.getByRole("rowheader", { name: "Ikeja" })).toBeVisible();
  191 |   const downloadPromise = page.waitForEvent("download");
  192 |   await page.getByRole("button", { name: "Export CSV" }).click();
  193 |   const download = await downloadPromise;
  194 |   expect(download.suggestedFilename()).toContain("sales-");
  195 |   await page.getByLabel("Send to").fill("finance@example.test");
  196 |   await page.getByLabel("Deliver at").fill(new Date(Date.now() + 48 * 60 * 60 * 1000).toISOString().slice(0, 16));
  197 |   await page.getByRole("button", { name: "Schedule email" }).click();
  198 |   await expect(page.getByText("Report scheduled for email delivery.")).toBeVisible();
  199 |   await expect(page.getByText("finance@example.test")).toBeVisible();
  200 | });
  201 | 
```