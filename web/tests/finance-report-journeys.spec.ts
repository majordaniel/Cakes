import { expect, test, type Page } from "@playwright/test";

const branchA = "d1111111-1111-4111-8111-111111111111";
const branchB = "d1111111-1111-4111-8111-111111111112";
const orderId = "d3333333-3333-4333-8333-333333333333";
const paymentId = "d4444444-4444-4444-8444-444444444444";
const refundId = "d5555555-5555-4555-8555-555555555555";
const expenseId = "d6666666-6666-4666-8666-666666666666";
const periodId = "d7777777-7777-4777-8777-777777777777";

const day = new Date().toISOString().slice(0, 10);
const api = process.env.DEMO_API_BASE_URL ?? "http://127.0.0.1:5080";
const internalKey = process.env.INTERNAL_API_KEY ?? "CakeShop_Local_Internal_Api_Key_2026_ChangeMe!";
const report = (type: string, metric: string, items: unknown[] = []) => ({ reportType: type, from: day, to: day, summary: { value: 0, count: items.length, average: 0 }, items, page: 1, pageSize: 50, totalCount: items.length });
const pageResult = (items: unknown[]) => ({ items, page: 1, pageSize: 100, totalCount: items.length, totalPages: 1 });

async function staffCookie(page: Page, request: import("@playwright/test").APIRequestContext, baseURL: string | undefined, email: string) {
  const response = await request.post(`${api}/api/v1/auth/staff/login`, {
    headers: { "X-Tenant-Host": "xyz.localhost", "X-Internal-Api-Key": internalKey },
    data: { email, password: "Test@12345!" },
  });
  expect(response.status(), `seeded staff login for ${email}`).toBe(200);
  const session = await response.json() as { accessToken: string; refreshToken: string };
  const url = baseURL ?? "http://127.0.0.1:3000";
  await page.context().addCookies([
    { name: "staff_access_token", value: session.accessToken, url, httpOnly: true, sameSite: "Lax" },
    { name: "staff_refresh_token", value: session.refreshToken, url, httpOnly: true, sameSite: "Lax" },
  ]);
}

function customerOrder(status: string, availableActions: string[]) {
  return {
    id: orderId, orderNumber: "CC-FIN-0001", createdAtUtc: new Date().toISOString(), status, statusLabel: status,
    paymentStatus: status === "Cancelled" ? "PartRefunded" : "Paid", fulfilmentType: "pickup", branchName: "Ikeja",
    branchAddress: "1 Demo Street", requestedDate: day, slotStartsAt: "10:00", slotEndsAt: "11:00", subtotal: 60000,
    discountTotal: 0, deliveryFee: 0, taxTotal: 0, grandTotal: 60000, amountPaid: 60000, balanceDue: 0,
    items: [{ id: "item-1", name: "Celebration Cake", quantity: 1, unitPrice: 60000, lineTotal: 60000, options: ["Chocolate"], addOns: [], attachments: [] }],
    timeline: [{ status, label: status, atUtc: new Date().toISOString() }],
    payments: [{ id: paymentId, method: "Gateway", status: "Confirmed", amount: 60000, reference: "CC-FIN-0001-PAY", initiatedAtUtc: new Date().toISOString() }],
    availableActions,
  };
}

test("a cancelled paid order is refunded and appears in both ledger and customer transactions", async ({ page, baseURL, request }) => {
  await page.context().addCookies([{ name: "customer_access_token", value: "customer-demo-token", url: baseURL ?? "http://127.0.0.1:3000" }]);
  await page.route("**/api/auth/customer/session", route => route.fulfill({ json: { authenticated: true } }));
  let orderStatus = "Confirmed";
  let refundStatus = "Requested";
  let ledgerRequested = false;
  await page.route("**/api/store/**", async route => {
    const request = route.request(); const path = new URL(request.url()).pathname.replace(/^\/api\/store/, "");
    if (path === `/me/orders/${orderId}` && request.method() === "GET") return route.fulfill({ json: customerOrder(orderStatus, orderStatus === "Confirmed" ? ["cancel"] : []) });
    if (path === `/me/orders/${orderId}/cancellation-quote`) return route.fulfill({ json: { orderId, orderNumber: "CC-FIN-0001", amountPaid: 60000, refundAmount: 60000, feeAmount: 0, destination: "OriginalPaymentMethod", policy: "Full" } });
    if (path === `/me/orders/${orderId}/cancel` && request.method() === "POST") { orderStatus = "Cancelled"; return route.fulfill({ json: { orderId, orderNumber: "CC-FIN-0001", status: "Cancelled", refundRecordId: refundId, refundAmount: 60000 } }); }
    if (path === `/payments/orders/${orderId}/documents`) return route.fulfill({ json: { invoice: null, receipts: [] } });
    if (path === "/me/transactions" && request.method() === "GET") return route.fulfill({ json: pageResult(refundStatus === "Paid" ? [{ id: refundId, type: "Refund", status: "Successful", reference: "CC-FIN-0001-REFUND", amount: 60000, currency: "NGN", atUtc: new Date().toISOString(), orderId, orderNumber: "CC-FIN-0001", description: "Order cancellation refund" }] : []) });
    if (path === "/me/wallet") return route.fulfill({ json: { customerId: "demo", balance: 0, currency: "NGN", enabled: false } });
    return route.fulfill({ status: 404, json: { message: `Unmocked ${path}` } });
  });

  await page.goto(`/account/orders/${orderId}`);
  await page.getByRole("button", { name: "Cancel", exact: true }).click();
  await expect(page.getByRole("heading", { name: "Cancellation quote" })).toBeVisible();
  await page.getByLabel("Reason").fill("Customer changed the event date");
  await page.getByRole("button", { name: "Confirm cancellation" }).click();
  await expect(page.getByText("Your order was cancelled.")).toBeVisible();

  await staffCookie(page, request, baseURL, "finance@xyz.test");
  await page.route("**/api/auth/admin/**", async route => {
    const request = route.request(); const path = new URL(request.url()).pathname;
    const refund = { id: refundId, orderId, paymentId, amount: 60000, currency: "NGN", reason: "Customer changed the event date", destination: "OriginalPaymentMethod", status: refundStatus, createdAt: new Date().toISOString(), executionReference: refundStatus === "Paid" ? "CC-FIN-0001-REFUND" : null };
    if (path.endsWith("/v1/admin/branches")) return route.fulfill({ json: pageResult([{ id: branchA, name: "Ikeja" }]) });
    if (path.endsWith("/v1/admin/refunds") && request.method() === "GET") return route.fulfill({ json: pageResult([refund]) });
    if (path.endsWith(`/v1/admin/refunds/${refundId}/approve`)) { refundStatus = "Approved"; return route.fulfill({ json: { ...refund, status: refundStatus } }); }
    if (path.endsWith(`/v1/admin/refunds/${refundId}/execute`)) { refundStatus = "Paid"; return route.fulfill({ json: { ...refund, status: refundStatus } }); }
    if (path.endsWith("/v1/admin/ledger")) { ledgerRequested = true; return route.fulfill({ json: pageResult(refundStatus === "Paid" ? [
      { id: "ledger-refund-debit", entryDate: day, branchId: branchA, accountCode: "refunds", accountName: "Refunds", debit: 60000, credit: 0, currency: "NGN", sourceType: "Refund", sourceId: refundId, memo: "Paid refund: Customer changed the event date", orderNumber: "CC-FIN-0001", refundReason: "Customer changed the event date" },
      { id: "ledger-refund-credit", entryDate: day, branchId: branchA, accountCode: "gateway-clearing", accountName: "Gateway clearing", debit: 0, credit: 60000, currency: "NGN", sourceType: "Refund", sourceId: refundId, memo: "Paid refund", orderNumber: "CC-FIN-0001", refundReason: "Customer changed the event date" },
    ] : []) }); }
    return route.fulfill({ status: 404, json: { message: `Unmocked ${path}` } });
  });
  await page.goto("/admin/refunds");
  await page.getByRole("button", { name: "Approve" }).click();
  await expect(page.getByRole("cell", { name: "Approved" })).toBeVisible();
  page.once("dialog", dialog => dialog.accept("Gateway"));
  await page.getByRole("button", { name: "Execute" }).click();
  await expect(page.getByRole("cell", { name: "Paid" })).toBeVisible();
  await page.goto("/admin/ledger");
  await expect.poll(() => ledgerRequested).toBe(true);
  await expect(page.getByRole("cell", { name: "Refund", exact: true }).first()).toBeVisible();
  await page.goto("/account/transactions");
  await expect(page.getByText("Order cancellation refund")).toBeVisible();
});

test("an approved expense changes the finance P&L report", async ({ page, baseURL, request }) => {
  await staffCookie(page, request, baseURL, "finance@xyz.test");
  let expenseStatus = "Pending";
  await page.route("**/api/auth/admin/**", async route => {
    const request = route.request(); const path = new URL(request.url()).pathname;
    if (path.endsWith("/v1/admin/branches")) return route.fulfill({ json: pageResult([{ id: branchA, name: "Ikeja" }]) });
    if (path.endsWith("/v1/admin/expenses/categories")) return route.fulfill({ json: [{ id: "category-ingredients", name: "Ingredients", code: "ingredients", isActive: true }] });
    if (path.endsWith("/v1/admin/expenses") && request.method() === "GET") return route.fulfill({ json: pageResult(expenseStatus === "Pending" ? [{ id: expenseId, branchId: branchA, expenseCategoryId: "category-ingredients", categoryName: "Ingredients", amount: 32000, expenseDate: day, vendor: "Lagos Flour Co", status: expenseStatus }] : []) });
    if (path.endsWith("/v1/admin/expenses") && request.method() === "POST") { expenseStatus = "Pending"; return route.fulfill({ status: 201, json: { id: expenseId, branchId: branchA, expenseCategoryId: "category-ingredients", categoryName: "Ingredients", amount: 32000, expenseDate: day, vendor: "Lagos Flour Co", status: expenseStatus } }); }
    if (path.endsWith(`/v1/admin/expenses/${expenseId}/approve`)) { expenseStatus = "Approved"; return route.fulfill({ json: { id: expenseId, status: expenseStatus } }); }
    if (path.endsWith("/v1/admin/reports/finance")) {
      const items = [{ key: "sales-revenue", label: "Sales revenue", value: 245000, count: 6 }];
      if (expenseStatus === "Approved") items.push({ key: "expense-ingredients", label: "Ingredients expense", value: -32000, count: 1 });
      return route.fulfill({ json: report("finance", "pnl", items) });
    }
    if (path.endsWith("/v1/admin/reports/saved")) return route.fulfill({ json: [] });
    return route.fulfill({ status: 404, json: { message: `Unmocked ${path}` } });
  });

  await page.goto("/admin/expenses");
  const form = page.locator("form").first();
  await form.locator("select").nth(0).selectOption(branchA);
  await form.locator("select").nth(1).selectOption("category-ingredients");
  await form.getByPlaceholder("Amount").fill("32000");
  await form.locator('input[type="date"]').fill(day);
  await form.getByPlaceholder("Vendor").fill("Lagos Flour Co");
  await form.getByRole("button", { name: "Save expense" }).click();
  await expect(page.getByText("Lagos Flour Co")).toBeVisible();
  await page.getByRole("button", { name: "Approve" }).click();
  await expect(page.getByText("Expense approved.")).toBeVisible();

  await page.goto("/admin/reports");
  await page.getByLabel("Report").selectOption("finance");
  await page.getByLabel("Measure").selectOption("pnl");
  await expect(page.getByRole("rowheader", { name: "Ingredients expense" })).toBeVisible();
  await expect(page.getByText(/32,000/).first()).toBeVisible();
});

test("a locked period rejects confirmation of a backdated bank payment", async ({ page, baseURL, request }) => {
  await staffCookie(page, request, baseURL, "finance@xyz.test");
  let locked = false;
  await page.route("**/api/auth/admin/**", async route => {
    const request = route.request(); const path = new URL(request.url()).pathname;
    if (path.endsWith("/v1/admin/branches")) return route.fulfill({ json: pageResult([{ id: branchA, name: "Ikeja" }]) });
    if (path.endsWith("/v1/admin/finance-periods") && request.method() === "GET") return route.fulfill({ json: locked ? [{ id: periodId, startDate: "2026-11-01", endDate: "2026-11-30", isLocked: true, closedAtUtc: new Date().toISOString() }] : [] });
    if (path.endsWith("/v1/admin/finance-periods/close") && request.method() === "POST") { locked = true; return route.fulfill({ json: { id: periodId, startDate: "2026-11-01", endDate: "2026-11-30", isLocked: true, closedAtUtc: new Date().toISOString() } }); }
    if (path.endsWith("/v1/admin/payments/pending-bank-transfers")) return route.fulfill({ json: pageResult([{ id: paymentId, orderId, amount: 60000, currency: "NGN", method: "BankTransfer", provider: "Manual", reference: "BACKDATED-TRANSFER", status: "PendingReview", proofUrl: null, initiatedAtUtc: "2026-11-10T10:00:00Z", confirmedAtUtc: null }]) });
    if (path.endsWith(`/v1/admin/payments/${paymentId}/confirm`)) return route.fulfill({ status: 409, json: { code: "FINANCE_PERIOD_LOCKED", message: "Payment date is inside a locked finance period." } });
    return route.fulfill({ status: 404, json: { message: `Unmocked ${path}` } });
  });

  await page.goto("/admin/periods");
  await page.getByRole("button", { name: "Close and lock period" }).click();
  await expect(page.getByText("Locked", { exact: true })).toBeVisible();
  await page.goto("/admin/payments");
  await expect(page.getByText("BACKDATED-TRANSFER")).toBeVisible();
  await page.getByRole("button", { name: "Confirm" }).click();
  await expect(page.getByRole("status").getByText("Payment date is inside a locked finance period.")).toBeVisible();
});

test("a branch manager only sees assigned branch reports and cannot request another branch", async ({ page, baseURL, request }) => {
  await staffCookie(page, request, baseURL, "branchmanager1@xyz.test");
  await page.route("**/api/auth/admin/**", async route => {
    const request = route.request(); const url = new URL(request.url()); const path = url.pathname;
    if (path.endsWith("/v1/admin/branches")) return route.fulfill({ json: pageResult([{ id: branchA, name: "Ikeja" }]) });
    if (path.endsWith("/v1/admin/reports/saved")) return route.fulfill({ json: [] });
    if (path.endsWith("/v1/admin/reports/sales")) {
      if (url.searchParams.get("branchId") === branchB) return route.fulfill({ status: 403, json: { code: "FORBIDDEN", message: "Branch access denied." } });
      return route.fulfill({ json: report("sales", "day", [{ key: day, label: "Ikeja", value: 125000, count: 4, branchId: branchA }]) });
    }
    return route.fulfill({ status: 404, json: { message: `Unmocked ${path}` } });
  });
  await page.goto("/admin/reports");
  await expect(page.getByRole("heading", { name: "Reports", exact: true })).toBeVisible();
  await expect(page.getByRole("option", { name: "Ikeja" })).toBeAttached();
  await expect(page.getByRole("option", { name: "Lekki" })).toHaveCount(0);
  await expect(page.getByRole("rowheader", { name: "Ikeja" })).toBeVisible();
  const status = await page.evaluate(async id => (await fetch(`/api/auth/admin/v1/admin/reports/sales?from=${new Date().toISOString().slice(0, 10)}&to=${new Date().toISOString().slice(0, 10)}&branchId=${id}`)).status, branchB);
  expect(status).toBe(403);
  await expect(page.getByText("Lekki", { exact: true })).toHaveCount(0);
});

test("report workspace exports data and schedules an email report", async ({ page, baseURL, request }) => {
  await staffCookie(page, request, baseURL, "owner@xyz.test");
  let scheduled: unknown[] = [];
  await page.route("**/api/auth/admin/**", async route => {
    const request = route.request(); const path = new URL(request.url()).pathname;
    if (path.endsWith("/v1/admin/branches")) return route.fulfill({ json: pageResult([{ id: branchA, name: "Ikeja" }, { id: branchB, name: "Lekki" }]) });
    if (path.endsWith("/v1/admin/reports/saved") && request.method() === "GET") return route.fulfill({ json: scheduled });
    if (path.endsWith("/v1/admin/reports/saved") && request.method() === "POST") { const body = request.postDataJSON() as { reportType: string; email: string; format: string; deliverAtUtc: string }; scheduled = [{ id: "saved-1", ...body, from: day, to: day, status: "Scheduled" }]; return route.fulfill({ status: 201, json: scheduled[0] }); }
    if (path.endsWith("/v1/admin/reports/sales/export")) return route.fulfill({ status: 200, contentType: "text/csv; charset=utf-8", body: "Key,Value\nIkeja,125000\n" });
    if (path.endsWith("/v1/admin/reports/sales")) return route.fulfill({ json: report("sales", "day", [{ key: day, label: "Ikeja", value: 125000, count: 4, branchId: branchA }]) });
    return route.fulfill({ status: 404, json: { message: `Unmocked ${path}` } });
  });
  await page.goto("/admin/reports");
  await expect(page.getByRole("rowheader", { name: "Ikeja" })).toBeVisible();
  const downloadPromise = page.waitForEvent("download");
  await page.getByRole("button", { name: "Export CSV" }).click();
  const download = await downloadPromise;
  expect(download.suggestedFilename()).toContain("sales-");
  await page.getByLabel("Send to").fill("finance@example.test");
  await page.getByLabel("Deliver at").fill(new Date(Date.now() + 48 * 60 * 60 * 1000).toISOString().slice(0, 16));
  await page.getByRole("button", { name: "Schedule email" }).click();
  await expect(page.getByText("Report scheduled for email delivery.")).toBeVisible();
  await expect(page.getByText("finance@example.test")).toBeVisible();
});
