import { expect, test, type Page } from "@playwright/test";

const tenantA = "20000000-0000-4000-8000-000000000001";
const tenantB = "20000000-0000-4000-8000-000000000002";
const orderA = "21000000-0000-4000-8000-000000000001";
const orderB = "21000000-0000-4000-8000-000000000002";

async function customerCookie(page: Page, baseURL: string | undefined) {
  await page.context().addCookies([{ name: "customer_access_token", value: "e2e-shared-customer", url: baseURL! }]);
}

function orderDetail(id: string, status: string, actions: string[], orderNumber = "E2E-ORDER") {
  return { id, orderNumber, createdAtUtc: new Date().toISOString(), status, statusLabel: status, paymentStatus: "Paid",
    fulfilmentType: "pickup", branchName: "Ikeja Central", branchAddress: "1 Test Street", requestedDate: "2030-01-01",
    slotStartsAt: "10:00", slotEndsAt: "11:00", subtotal: 25000, discountTotal: 0, deliveryFee: 0, taxTotal: 0,
    grandTotal: 25000, amountPaid: 25000, balanceDue: 0,
    items: [{ id: `${id}-item`, name: "Celebration Cake", quantity: 1, unitPrice: 25000, lineTotal: 25000, options: ["Chocolate"], addOns: [], attachments: [] }],
    timeline: [{ status, label: status, atUtc: new Date().toISOString() }], payments: [], availableActions: actions };
}

async function mockOrderSupport(page: Page, id: string, read: () => ReturnType<typeof orderDetail>, onIssue?: () => void, onConfirm?: () => void) {
  await page.route("**/api/store/**", async route => {
    const url = new URL(route.request().url());
    const path = url.pathname.replace(/^\/api\/store/, "");
    const method = route.request().method();
    if (path === `/me/orders/${id}` && method === "GET") return route.fulfill({ json: read() });
    if (path === `/payments/orders/${id}/documents` && method === "GET") return route.fulfill({ json: { invoice: null, receipts: [] } });
    if (path === "/me/transactions" && method === "GET") return route.fulfill({ json: { items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 } });
    if (path === "/me/wallet" && method === "GET") return route.fulfill({ json: { customerId: "e2e", balance: 0, currency: "NGN", enabled: false } });
    if (path === `/me/orders/${id}/report-issue` && method === "POST") { onIssue?.(); return route.fulfill({ json: { orderId: id, status: "Received" } }); }
    if (path === `/me/orders/${id}/confirm-receipt` && method === "POST") { onConfirm?.(); return route.fulfill({ json: { orderId: id, status: "Completed" } }); }
    return route.fulfill({ status: 404, json: { code: "NOT_MOCKED", message: path } });
  });
}

test("one customer uses the hub to enter two tenants and sees each tenant's separate orders", async ({ page, baseURL }) => {
  test.setTimeout(60_000);
  await customerCookie(page, baseURL);
  let activeTenant = tenantA;
  let issuedCodes = 0;
  let dashboardRequests = 0;
  await page.route("**/api/auth/customer/session", route => route.fulfill({ json: { authenticated: true } }));
  await page.route("**/api/auth/customer/sso/exchange", route => route.fulfill({ json: { authenticated: true },
    headers: { "set-cookie": "customer_access_token=e2e-shared-customer; Path=/; HttpOnly; SameSite=Lax" } }));
  await page.route("**/api/hub/**", async route => {
    const url = new URL(route.request().url()); const path = url.pathname.replace(/^\/api\/hub/, "");
    if (path === "/me/tenants" && route.request().method() === "GET") return route.fulfill({ json: [
      { tenantId: tenantA, tenantName: "Cakes & Cream Demo", logoUrl: null, host: "xyz.localhost", joinedAt: "2026-01-01T00:00:00Z", activeOrderCount: 1 },
      { tenantId: tenantB, tenantName: "Sugar Bloom Demo", logoUrl: null, host: "abc.localhost", joinedAt: "2026-02-01T00:00:00Z", activeOrderCount: 1 },
    ] });
    if (path === "/me/account" && route.request().method() === "GET") return route.fulfill({ json: { fullName: "Shared Demo Customer", email: "demo@example.test", phone: null, twoFactorEnabled: false } });
    if (path.endsWith("/sso-code") && route.request().method() === "POST") {
      activeTenant = path.includes(tenantA) ? tenantA : tenantB;
      issuedCodes++;
      const code = activeTenant === tenantA ? "tenant-a-code" : "tenant-b-code";
      return route.fulfill({ json: { code, expiresAt: new Date(Date.now() + 60000).toISOString(), redirectUrl: `/account?demoTenant=${activeTenant}` } });
    }
    return route.fulfill({ status: 404, json: { code: "NOT_MOCKED", message: path } });
  });
  await page.route("**/api/store/**", async route => {
    const path = new URL(route.request().url()).pathname.replace(/^\/api\/store/, "");
    if (path.endsWith("/me/dashboard")) {
      dashboardRequests++;
      const orderId = activeTenant === tenantA ? orderA : orderB;
      const orderNumber = activeTenant === tenantA ? "CC-ONLY-ORDER" : "SB-ONLY-ORDER";
      return route.fulfill({ json: { customerName: "Shared Demo Customer", activeOrders: 1, upcomingOrders: 1, outstandingBalance: 0,
        recentOrders: [{ id: orderId, orderNumber, createdAtUtc: new Date().toISOString(), status: "Confirmed", statusLabel: "Confirmed", fulfilmentType: "pickup",
          branchName: activeTenant === tenantA ? "Cream Branch" : "Bloom Branch", requestedDate: "2030-01-01", grandTotal: 25000, balanceDue: 0,
          paymentStatus: "Paid", itemCount: 1, availableActions: [] }] } });
    }
    if (path === "/me/transactions") return route.fulfill({ json: { items: [], page: 1, pageSize: 5, totalCount: 0, totalPages: 0 } });
    if (path === "/me/special-dates") return route.fulfill({ json: [] });
    if (path === "/me/wallet") return route.fulfill({ json: { customerId: "shared", balance: 0, currency: "NGN", enabled: false } });
    return route.fulfill({ status: 404, json: { code: "NOT_MOCKED", message: path } });
  });

  await page.goto("/hub");
  await expect(page.getByRole("heading", { name: "Your Cake Shops" })).toBeVisible();
  await expect(page.getByText("Cakes & Cream Demo")).toBeVisible();
  await expect(page.getByText("Sugar Bloom Demo")).toBeVisible();
  await page.getByRole("button", { name: "Open cake shop" }).nth(0).click();
  await expect.poll(() => issuedCodes).toBe(1);
  await page.getByRole("button", { name: "Open cake shop" }).nth(1).click();
  await expect.poll(() => issuedCodes).toBe(2);
  // The demo uses one local host for the platform and both tenants; simulate each exchanged tenant session.
  activeTenant = tenantA;
  await page.goto("/account", { waitUntil: "domcontentloaded" });
  await expect(page).toHaveURL(/\/account(?:\?|$)/);
  await expect.poll(() => dashboardRequests).toBeGreaterThan(0);
  await expect(page.getByRole("heading", { name: "Welcome, Shared Demo Customer" })).toBeVisible();
  await expect(page.getByText("CC-ONLY-ORDER")).toBeVisible();
  await expect(page.getByText("SB-ONLY-ORDER")).toHaveCount(0);
  activeTenant = tenantB;
  const priorDashboardRequests = dashboardRequests;
  await page.reload({ waitUntil: "domcontentloaded" });
  await expect(page).toHaveURL(/\/account(?:\?|$)/);
  await expect.poll(() => dashboardRequests).toBeGreaterThan(priorDashboardRequests);
  await expect(page.getByRole("heading", { name: "Welcome, Shared Demo Customer" })).toBeVisible();
  await expect(page.getByText("SB-ONLY-ORDER")).toBeVisible();
  await expect(page.getByText("CC-ONLY-ORDER")).toHaveCount(0);
});

test("customer confirms a delivered order and the order closes", async ({ page, baseURL }) => {
  await customerCookie(page, baseURL);
  let status = "Delivered";
  await page.route("**/api/auth/customer/session", route => route.fulfill({ json: { authenticated: true } }));
  await mockOrderSupport(page, orderA, () => orderDetail(orderA, status, status === "Delivered" ? ["confirmReceipt"] : [], "CC-DELIVERED"), undefined, () => { status = "Completed"; });
  page.on("dialog", dialog => dialog.accept());
  await page.goto(`/account/orders/${orderA}`);
  await expect(page.getByRole("button", { name: "Confirm receipt & close" }).first()).toBeVisible();
  await page.getByRole("button", { name: "Confirm receipt & close" }).first().click();
  await expect(page.getByText("Thanks for confirming receipt.")).toBeVisible();
  await expect(page.getByText("Completed", { exact: true }).first()).toBeVisible();
});

test("the auto-close result completes an untouched order but leaves a reported-issue order open", async ({ page, baseURL }) => {
  test.setTimeout(120_000);
  await customerCookie(page, baseURL);
  let firstStatus = "Delivered"; let secondStatus = "Delivered"; let issueReported = false;
  let firstClosesAt = Number.POSITIVE_INFINITY; let secondClosesAt = Number.POSITIVE_INFINITY;
  const updateAutoClose = () => { if (Date.now() >= firstClosesAt) firstStatus = "Completed"; if (Date.now() >= secondClosesAt && !issueReported) secondStatus = "Completed"; };
  await page.route("**/api/auth/customer/session", route => route.fulfill({ json: { authenticated: true } }));
  await page.route("**/api/store/**", async route => {
    updateAutoClose();
    const url = new URL(route.request().url()); const path = url.pathname.replace(/^\/api\/store/, ""); const method = route.request().method();
    if (path === `/me/orders/${orderA}` && method === "GET") return route.fulfill({ json: orderDetail(orderA, firstStatus, firstStatus === "Delivered" ? ["confirmReceipt", "reportIssue"] : [], "AUTO-CLOSE-OK") });
    if (path === `/me/orders/${orderB}` && method === "GET") return route.fulfill({ json: { ...orderDetail(orderB, secondStatus, secondStatus === "Delivered" ? ["confirmReceipt", "reportIssue"] : [], "ISSUE-OPEN"), hasOpenIssue: issueReported } });
    if ((path === `/payments/orders/${orderA}/documents` || path === `/payments/orders/${orderB}/documents`) && method === "GET") return route.fulfill({ json: { invoice: null, receipts: [] } });
    if (path === "/me/transactions") return route.fulfill({ json: { items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 } });
    if (path === "/me/wallet") return route.fulfill({ json: { customerId: "e2e", balance: 0, currency: "NGN", enabled: false } });
    if (path === `/me/orders/${orderB}/report-issue` && method === "POST") { issueReported = true; return route.fulfill({ json: { orderId: orderB, hasOpenIssue: true } }); }
    return route.fulfill({ status: 404, json: { code: "NOT_MOCKED", message: path } });
  });
  await page.goto(`/account/orders/${orderA}`);
  await expect(page.getByText("Delivered", { exact: true }).first()).toBeVisible();
  firstClosesAt = Date.now() + 1000;
  await page.waitForTimeout(1300); await page.reload();
  await expect(page.getByText("Completed", { exact: true }).first()).toBeVisible();
  await page.goto(`/account/orders/${orderB}`);
  await page.getByRole("button", { name: "Report a problem" }).click();
  await page.getByLabel("Tell us what happened").fill("The cake arrived damaged.");
  await page.getByRole("button", { name: "Send report" }).click();
  await expect.poll(() => issueReported).toBe(true);
  secondClosesAt = Date.now() + 1000;
  await page.waitForTimeout(1300); await page.reload();
  await expect(page.getByText("Delivered", { exact: true }).first()).toBeVisible();
  await expect(page.getByRole("button", { name: "Confirm receipt & close" }).first()).toBeVisible();
});

test("staff can approve a cancellation request after production starts and the customer sees the decision", async ({ page, baseURL }) => {
  await customerCookie(page, baseURL);
  let requestStatus = "Pending"; let orderStatus = "InProduction";
  await page.context().addCookies([{ name: "staff_access_token", value: `header.${Buffer.from(JSON.stringify({ permission: ["orders.manage", "customers.view"] })).toString("base64url")}.signature`, url: baseURL! }]);
  await page.route("**/api/auth/customer/session", route => route.fulfill({ json: { authenticated: true } }));
  await page.route("**/api/auth/admin/**", async route => {
    const path = new URL(route.request().url()).pathname;
    if (path.endsWith("/session")) return route.fulfill({ json: { permissions: ["orders.manage", "customers.view"] } });
    if (path.endsWith("/order-requests/cancellations")) return route.fulfill({ json: { items: requestStatus === "Pending" ? [{ id: "request-e2e", orderId: orderA, orderNumber: "PRODUCTION-ORDER", status: requestStatus,
      customerName: "Demo Customer", reason: "Need to cancel", quotedRefundAmount: 20000, quotedFeeAmount: 5000, refundDestination: "OriginalPaymentMethod" }] : [], page: 1, pageSize: 50, totalCount: requestStatus === "Pending" ? 1 : 0, totalPages: 1 } });
    if (path.endsWith("/decision") && route.request().method() === "POST") { requestStatus = "Approved"; orderStatus = "Cancelled"; return route.fulfill({ json: { status: requestStatus, refundAmount: 20000 } }); }
    return route.fulfill({ status: 404, json: { message: `Unmocked ${path}` } });
  });
  await page.route("**/api/store/**", async route => {
    const url = new URL(route.request().url()); const path = url.pathname.replace(/^\/api\/store/, ""); const method = route.request().method();
    if (path === `/me/orders/${orderA}` && method === "GET") return route.fulfill({ json: { ...orderDetail(orderA, orderStatus, orderStatus === "InProduction" ? ["requestCancellation"] : [], "PRODUCTION-ORDER"), timeline: [
      { status: "InProduction", label: "In production", atUtc: new Date().toISOString(), note: requestStatus === "Approved" ? "Cancellation request approved by staff." : null },
      ...(requestStatus === "Approved" ? [{ status: "Cancelled", label: "Cancelled", atUtc: new Date().toISOString(), note: "Cancellation request approved. Refund initiated." }] : [])] } });
    if (path === `/me/orders/${orderA}/cancellation-request` && method === "POST") { requestStatus = "Pending"; return route.fulfill({ json: { orderId: orderA, requestStatus } }); }
    if (path === "/me/notifications" && method === "GET") return route.fulfill({ json: requestStatus === "Approved" ? [{ id: "notification-e2e", eventKey: "order.cancellation.approved", title: "Cancellation approved", body: "Your cancellation request was approved.", linkUrl: `/account/orders/${orderA}`, createdAtUtc: new Date().toISOString(), readAtUtc: null }] : [] });
    if (path === `/payments/orders/${orderA}/documents` && method === "GET") return route.fulfill({ json: { invoice: null, receipts: [] } });
    if (path === "/me/transactions") return route.fulfill({ json: { items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 } });
    if (path === "/me/wallet") return route.fulfill({ json: { customerId: "e2e", balance: 0, currency: "NGN", enabled: false } });
    return route.fulfill({ status: 404, json: { code: "NOT_MOCKED", message: path } });
  });
  await page.goto(`/account/orders/${orderA}`);
  await page.getByRole("button", { name: "Request cancellation", exact: true }).click();
  await page.getByLabel("Reason").fill("Need to cancel");
  await page.getByRole("button", { name: "Send request" }).click();
  await expect(page.getByText("Your cancellation request was sent to the business.")).toBeVisible();
  await page.goto("/admin/order-requests");
  await expect(page.getByRole("heading", { name: "Customer requests" })).toBeVisible();
  await page.getByRole("button", { name: "Approve" }).click();
  await expect(page.getByText("Request approved.")).toBeVisible();
  await page.goto(`/account/orders/${orderA}`);
  await expect(page.getByText("Cancellation request approved. Refund initiated.")).toBeVisible();
});
