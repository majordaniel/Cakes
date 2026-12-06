import { expect, test } from "@playwright/test";

const staffToken = (permissions: string[]) => `header.${Buffer.from(JSON.stringify({ permission: permissions })).toString("base64url")}.signature`;
const orderId = "b1111111-1111-4111-8111-111111111111";
const branchId = "b2222222-2222-4222-8222-222222222222";
const order = {
  id: orderId, orderNumber: "CC-2026-0001", customerId: null, customerName: "Ada Baker", customerPhone: "+2348000000000", customerEmail: "ada@example.test",
  branchId, channel: "Phone", fulfilmentType: "pickup", deliveryZoneId: null, requestedDate: "2026-11-10", timeSlotId: "b3333333-3333-4333-8333-333333333333",
  status: "Confirmed", paymentStatus: "Unpaid", subtotal: 25000, discountTotal: 0, deliveryFee: 0, taxTotal: 0, grandTotal: 25000, amountPaid: 0, balanceDue: 25000,
  recipientName: "Ada Baker", recipientPhone: "+2348000000000", deliveryAddress: null, giftMessage: null, notes: null, createdAt: "2026-11-03T10:00:00Z",
  items: [{ id: "b4444444-4444-4444-8444-444444444444", productId: "b5555555-5555-4555-8555-555555555555", productName: "Vanilla cake", quantity: 1, unitPrice: 25000, lineTotal: 25000, messageOnCake: null, designNotes: null, options: [], addOns: [] }],
  timeline: [{ previousStatus: "PendingPayment", newStatus: "Confirmed", actorType: "Staff", reason: "Payment confirmed", changedAtUtc: "2026-11-03T10:00:00Z" }], orderNotes: [], attachments: [], payments: [],
};

async function signInAs(page: import("@playwright/test").Page, baseURL: string | undefined, permissions: string[]) {
  await page.context().addCookies([{ name: "staff_access_token", value: staffToken(permissions), url: baseURL ?? "http://127.0.0.1:3000" }]);
}

test("admin orders shows the kanban and table views with filters", async ({ page, baseURL }) => {
  await signInAs(page, baseURL, ["orders.view", "orders.create"]);
  await page.route("**/api/auth/admin/**", async route => {
    const path = new URL(route.request().url()).pathname;
    if (path.endsWith("/orders")) return route.fulfill({ json: { items: [{ id: orderId, orderNumber: order.orderNumber, customerName: order.customerName, customerPhone: order.customerPhone, branchId, channel: "Phone", fulfilmentType: "pickup", requestedDate: order.requestedDate, status: "Confirmed", paymentStatus: "Unpaid", grandTotal: 25000, amountPaid: 0, balanceDue: 25000, createdAt: order.createdAt }], page: 1, pageSize: 100, total: 1, totalPages: 1 } });
    if (path.endsWith("/branches")) return route.fulfill({ json: { items: [{ id: branchId, name: "Central" }], page: 1, pageSize: 100, total: 1, totalPages: 1 } });
    return route.fulfill({ status: 404, json: { message: `Unmocked ${path}` } });
  });
  await page.goto("/admin/orders");
  await expect(page.getByRole("heading", { name: "Orders", exact: true })).toBeVisible();
  await expect(page.getByRole("link", { name: /CC-2026-0001/ })).toBeVisible();
  await expect(page.getByRole("link", { name: "Assisted order", exact: true })).toBeVisible();
  await page.getByRole("button", { name: "View: Kanban" }).click();
  await expect(page.getByRole("table")).toBeVisible();
  await expect(page.getByLabel("Search orders")).toBeVisible();
});

test("payments inbox previews proof and confirms a bank transfer", async ({ page, baseURL }) => {
  await signInAs(page, baseURL, ["payments.view", "payments.confirm"]);
  let pending = true;
  await page.route("**/api/auth/admin/**", async route => {
    const path = new URL(route.request().url()).pathname;
    if (path.endsWith("/pending-bank-transfers")) return route.fulfill({ json: { items: pending ? [{ id: "b6666666-6666-4666-8666-666666666666", orderId, amount: 25000, currency: "NGN", method: "BankTransfer", provider: "Manual", reference: "TX-100", status: "PendingReview", proofUrl: "/proof.png", initiatedAtUtc: "2026-11-03T09:00:00Z", confirmedAtUtc: null }] : [], page: 1, pageSize: 20, total: pending ? 1 : 0, totalPages: 1 } });
    if (path.endsWith("/confirm")) { pending = false; return route.fulfill({ json: {} }); }
    return route.fulfill({ status: 404, json: { message: `Unmocked ${path}` } });
  });
  await page.goto("/admin/payments");
  await expect(page.getByRole("heading", { name: "Payments inbox" })).toBeVisible();
  await expect(page.getByRole("img", { name: "Bank transfer proof" })).toBeVisible();
  await page.getByRole("button", { name: "Confirm" }).click();
  await expect(page.getByText("No bank transfers awaiting review")).toBeVisible();
});
