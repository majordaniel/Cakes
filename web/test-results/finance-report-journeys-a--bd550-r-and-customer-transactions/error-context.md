# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: finance-report-journeys.spec.ts >> a cancelled paid order is refunded and appears in both ledger and customer transactions
- Location: tests\finance-report-journeys.spec.ts:44:5

# Error details

```
Test timeout of 120000ms exceeded.
```

```
Error: locator.click: Test timeout of 120000ms exceeded.
Call log:
  - waiting for getByRole('button', { name: 'Cancel', exact: true })

```

# Page snapshot

```yaml
- generic [ref=e2]:
  - banner [ref=e3]:
    - generic [ref=e4]:
      - link "CakeShop" [ref=e5] [cursor=pointer]:
        - /url: /
      - navigation [ref=e6]:
        - link "Shop" [ref=e7] [cursor=pointer]:
          - /url: /shop
        - link "Cart, 0 items" [ref=e8] [cursor=pointer]:
          - /url: /cart
          - text: Cart
          - generic [ref=e9]: "0"
        - link "Sign in" [ref=e10] [cursor=pointer]:
          - /url: /login
  - status [ref=e11]:
    - generic [ref=e12]: Preparing your storefront…
```

# Test source

```ts
  1   | import { expect, test, type Page } from "@playwright/test";
  2   | 
  3   | const branchA = "d1111111-1111-4111-8111-111111111111";
  4   | const branchB = "d1111111-1111-4111-8111-111111111112";
  5   | const orderId = "d3333333-3333-4333-8333-333333333333";
  6   | const paymentId = "d4444444-4444-4444-8444-444444444444";
  7   | const refundId = "d5555555-5555-4555-8555-555555555555";
  8   | const expenseId = "d6666666-6666-4666-8666-666666666666";
  9   | const periodId = "d7777777-7777-4777-8777-777777777777";
  10  | 
  11  | const day = new Date().toISOString().slice(0, 10);
  12  | const api = process.env.DEMO_API_BASE_URL ?? "http://127.0.0.1:5080";
  13  | const internalKey = process.env.INTERNAL_API_KEY ?? "CakeShop_Local_Internal_Api_Key_2026_ChangeMe!";
  14  | const report = (type: string, metric: string, items: unknown[] = []) => ({ reportType: type, from: day, to: day, summary: { value: 0, count: items.length, average: 0 }, items, page: 1, pageSize: 50, totalCount: items.length });
  15  | const pageResult = (items: unknown[]) => ({ items, page: 1, pageSize: 100, totalCount: items.length, totalPages: 1 });
  16  | 
  17  | async function staffCookie(page: Page, request: import("@playwright/test").APIRequestContext, baseURL: string | undefined, email: string) {
  18  |   const response = await request.post(`${api}/api/v1/auth/staff/login`, {
  19  |     headers: { "X-Tenant-Host": "xyz.localhost", "X-Internal-Api-Key": internalKey },
  20  |     data: { email, password: "Test@12345!" },
  21  |   });
  22  |   expect(response.status(), `seeded staff login for ${email}`).toBe(200);
  23  |   const session = await response.json() as { accessToken: string; refreshToken: string };
  24  |   const url = baseURL ?? "http://127.0.0.1:3000";
  25  |   await page.context().addCookies([
  26  |     { name: "staff_access_token", value: session.accessToken, url, httpOnly: true, sameSite: "Lax" },
  27  |     { name: "staff_refresh_token", value: session.refreshToken, url, httpOnly: true, sameSite: "Lax" },
  28  |   ]);
  29  | }
  30  | 
  31  | function customerOrder(status: string, availableActions: string[]) {
  32  |   return {
  33  |     id: orderId, orderNumber: "CC-FIN-0001", createdAtUtc: new Date().toISOString(), status, statusLabel: status,
  34  |     paymentStatus: status === "Cancelled" ? "PartRefunded" : "Paid", fulfilmentType: "pickup", branchName: "Ikeja",
  35  |     branchAddress: "1 Demo Street", requestedDate: day, slotStartsAt: "10:00", slotEndsAt: "11:00", subtotal: 60000,
  36  |     discountTotal: 0, deliveryFee: 0, taxTotal: 0, grandTotal: 60000, amountPaid: 60000, balanceDue: 0,
  37  |     items: [{ id: "item-1", name: "Celebration Cake", quantity: 1, unitPrice: 60000, lineTotal: 60000, options: ["Chocolate"], addOns: [], attachments: [] }],
  38  |     timeline: [{ status, label: status, atUtc: new Date().toISOString() }],
  39  |     payments: [{ id: paymentId, method: "Gateway", status: "Confirmed", amount: 60000, reference: "CC-FIN-0001-PAY", initiatedAtUtc: new Date().toISOString() }],
  40  |     availableActions,
  41  |   };
  42  | }
  43  | 
  44  | test("a cancelled paid order is refunded and appears in both ledger and customer transactions", async ({ page, baseURL, request }) => {
  45  |   await page.context().addCookies([{ name: "customer_access_token", value: "customer-demo-token", url: baseURL ?? "http://127.0.0.1:3000" }]);
  46  |   await page.route("**/api/auth/customer/session", route => route.fulfill({ json: { authenticated: true } }));
  47  |   let orderStatus = "Confirmed";
  48  |   let refundStatus = "Requested";
  49  |   let ledgerRequested = false;
  50  |   await page.route("**/api/store/**", async route => {
  51  |     const request = route.request(); const path = new URL(request.url()).pathname.replace(/^\/api\/store/, "");
  52  |     if (path === `/me/orders/${orderId}` && request.method() === "GET") return route.fulfill({ json: customerOrder(orderStatus, orderStatus === "Confirmed" ? ["cancel"] : []) });
  53  |     if (path === `/me/orders/${orderId}/cancellation-quote`) return route.fulfill({ json: { orderId, orderNumber: "CC-FIN-0001", amountPaid: 60000, refundAmount: 60000, feeAmount: 0, destination: "OriginalPaymentMethod", policy: "Full" } });
  54  |     if (path === `/me/orders/${orderId}/cancel` && request.method() === "POST") { orderStatus = "Cancelled"; return route.fulfill({ json: { orderId, orderNumber: "CC-FIN-0001", status: "Cancelled", refundRecordId: refundId, refundAmount: 60000 } }); }
  55  |     if (path === `/payments/orders/${orderId}/documents`) return route.fulfill({ json: { invoice: null, receipts: [] } });
  56  |     if (path === "/me/transactions" && request.method() === "GET") return route.fulfill({ json: pageResult(refundStatus === "Paid" ? [{ id: refundId, type: "Refund", status: "Successful", reference: "CC-FIN-0001-REFUND", amount: 60000, currency: "NGN", atUtc: new Date().toISOString(), orderId, orderNumber: "CC-FIN-0001", description: "Order cancellation refund" }] : []) });
  57  |     if (path === "/me/wallet") return route.fulfill({ json: { customerId: "demo", balance: 0, currency: "NGN", enabled: false } });
  58  |     return route.fulfill({ status: 404, json: { message: `Unmocked ${path}` } });
  59  |   });
  60  | 
  61  |   await page.goto(`/account/orders/${orderId}`);
> 62  |   await page.getByRole("button", { name: "Cancel", exact: true }).click();
      |                                                                   ^ Error: locator.click: Test timeout of 120000ms exceeded.
  63  |   await expect(page.getByRole("heading", { name: "Cancellation quote" })).toBeVisible();
  64  |   await page.getByLabel("Reason").fill("Customer changed the event date");
  65  |   await page.getByRole("button", { name: "Confirm cancellation" }).click();
  66  |   await expect(page.getByText("Your order was cancelled.")).toBeVisible();
  67  | 
  68  |   await staffCookie(page, request, baseURL, "finance@xyz.test");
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
```