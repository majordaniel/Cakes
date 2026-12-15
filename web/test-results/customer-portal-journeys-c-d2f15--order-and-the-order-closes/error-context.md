# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: customer-portal-journeys.spec.ts >> customer confirms a delivered order and the order closes
- Location: tests\customer-portal-journeys.spec.ts:103:5

# Error details

```
Error: expect(locator).toBeVisible() failed

Locator: getByRole('button', { name: 'Confirm receipt & close' }).first()
Expected: visible
Timeout: 15000ms
Error: element(s) not found

Call log:
  - Expect "toBeVisible" getByRole('button', { name: 'Confirm receipt & close' }).first() with timeout 15000ms
  - waiting for getByRole('button', { name: 'Confirm receipt & close' }).first()

```

```yaml
- banner:
  - link "CakeShop":
    - /url: /
  - navigation:
    - link "Shop":
      - /url: /shop
    - link "Cart, 0 items":
      - /url: /cart
      - text: Cart 0
    - link "Sign in":
      - /url: /login
- status: Preparing your storefront…
```

# Test source

```ts
  10  | }
  11  | 
  12  | function orderDetail(id: string, status: string, actions: string[], orderNumber = "E2E-ORDER") {
  13  |   return { id, orderNumber, createdAtUtc: new Date().toISOString(), status, statusLabel: status, paymentStatus: "Paid",
  14  |     fulfilmentType: "pickup", branchName: "Ikeja Central", branchAddress: "1 Test Street", requestedDate: "2030-01-01",
  15  |     slotStartsAt: "10:00", slotEndsAt: "11:00", subtotal: 25000, discountTotal: 0, deliveryFee: 0, taxTotal: 0,
  16  |     grandTotal: 25000, amountPaid: 25000, balanceDue: 0,
  17  |     items: [{ id: `${id}-item`, name: "Celebration Cake", quantity: 1, unitPrice: 25000, lineTotal: 25000, options: ["Chocolate"], addOns: [], attachments: [] }],
  18  |     timeline: [{ status, label: status, atUtc: new Date().toISOString() }], payments: [], availableActions: actions };
  19  | }
  20  | 
  21  | async function mockOrderSupport(page: Page, id: string, read: () => ReturnType<typeof orderDetail>, onIssue?: () => void, onConfirm?: () => void) {
  22  |   await page.route("**/api/store/**", async route => {
  23  |     const url = new URL(route.request().url());
  24  |     const path = url.pathname.replace(/^\/api\/store/, "");
  25  |     const method = route.request().method();
  26  |     if (path === `/me/orders/${id}` && method === "GET") return route.fulfill({ json: read() });
  27  |     if (path === `/payments/orders/${id}/documents` && method === "GET") return route.fulfill({ json: { invoice: null, receipts: [] } });
  28  |     if (path === "/me/transactions" && method === "GET") return route.fulfill({ json: { items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 } });
  29  |     if (path === "/me/wallet" && method === "GET") return route.fulfill({ json: { customerId: "e2e", balance: 0, currency: "NGN", enabled: false } });
  30  |     if (path === `/me/orders/${id}/report-issue` && method === "POST") { onIssue?.(); return route.fulfill({ json: { orderId: id, status: "Received" } }); }
  31  |     if (path === `/me/orders/${id}/confirm-receipt` && method === "POST") { onConfirm?.(); return route.fulfill({ json: { orderId: id, status: "Completed" } }); }
  32  |     return route.fulfill({ status: 404, json: { code: "NOT_MOCKED", message: path } });
  33  |   });
  34  | }
  35  | 
  36  | test("one customer uses the hub to enter two tenants and sees each tenant's separate orders", async ({ page, baseURL }) => {
  37  |   test.setTimeout(60_000);
  38  |   await customerCookie(page, baseURL);
  39  |   let activeTenant = tenantA;
  40  |   let issuedCodes = 0;
  41  |   let dashboardRequests = 0;
  42  |   await page.route("**/api/auth/customer/session", route => route.fulfill({ json: { authenticated: true } }));
  43  |   await page.route("**/api/auth/customer/sso/exchange", route => route.fulfill({ json: { authenticated: true },
  44  |     headers: { "set-cookie": "customer_access_token=e2e-shared-customer; Path=/; HttpOnly; SameSite=Lax" } }));
  45  |   await page.route("**/api/hub/**", async route => {
  46  |     const url = new URL(route.request().url()); const path = url.pathname.replace(/^\/api\/hub/, "");
  47  |     if (path === "/me/tenants" && route.request().method() === "GET") return route.fulfill({ json: [
  48  |       { tenantId: tenantA, tenantName: "Cakes & Cream Demo", logoUrl: null, host: "xyz.localhost", joinedAt: "2026-01-01T00:00:00Z", activeOrderCount: 1 },
  49  |       { tenantId: tenantB, tenantName: "Sugar Bloom Demo", logoUrl: null, host: "abc.localhost", joinedAt: "2026-02-01T00:00:00Z", activeOrderCount: 1 },
  50  |     ] });
  51  |     if (path === "/me/account" && route.request().method() === "GET") return route.fulfill({ json: { fullName: "Shared Demo Customer", email: "demo@example.test", phone: null, twoFactorEnabled: false } });
  52  |     if (path.endsWith("/sso-code") && route.request().method() === "POST") {
  53  |       activeTenant = path.includes(tenantA) ? tenantA : tenantB;
  54  |       issuedCodes++;
  55  |       const code = activeTenant === tenantA ? "tenant-a-code" : "tenant-b-code";
  56  |       return route.fulfill({ json: { code, expiresAt: new Date(Date.now() + 60000).toISOString(), redirectUrl: `/account?demoTenant=${activeTenant}` } });
  57  |     }
  58  |     return route.fulfill({ status: 404, json: { code: "NOT_MOCKED", message: path } });
  59  |   });
  60  |   await page.route("**/api/store/**", async route => {
  61  |     const path = new URL(route.request().url()).pathname.replace(/^\/api\/store/, "");
  62  |     if (path.endsWith("/me/dashboard")) {
  63  |       dashboardRequests++;
  64  |       const orderId = activeTenant === tenantA ? orderA : orderB;
  65  |       const orderNumber = activeTenant === tenantA ? "CC-ONLY-ORDER" : "SB-ONLY-ORDER";
  66  |       return route.fulfill({ json: { customerName: "Shared Demo Customer", activeOrders: 1, upcomingOrders: 1, outstandingBalance: 0,
  67  |         recentOrders: [{ id: orderId, orderNumber, createdAtUtc: new Date().toISOString(), status: "Confirmed", statusLabel: "Confirmed", fulfilmentType: "pickup",
  68  |           branchName: activeTenant === tenantA ? "Cream Branch" : "Bloom Branch", requestedDate: "2030-01-01", grandTotal: 25000, balanceDue: 0,
  69  |           paymentStatus: "Paid", itemCount: 1, availableActions: [] }] } });
  70  |     }
  71  |     if (path === "/me/transactions") return route.fulfill({ json: { items: [], page: 1, pageSize: 5, totalCount: 0, totalPages: 0 } });
  72  |     if (path === "/me/special-dates") return route.fulfill({ json: [] });
  73  |     if (path === "/me/wallet") return route.fulfill({ json: { customerId: "shared", balance: 0, currency: "NGN", enabled: false } });
  74  |     return route.fulfill({ status: 404, json: { code: "NOT_MOCKED", message: path } });
  75  |   });
  76  | 
  77  |   await page.goto("/hub");
  78  |   await expect(page.getByRole("heading", { name: "Your Cake Shops" })).toBeVisible();
  79  |   await expect(page.getByText("Cakes & Cream Demo")).toBeVisible();
  80  |   await expect(page.getByText("Sugar Bloom Demo")).toBeVisible();
  81  |   await page.getByRole("button", { name: "Open cake shop" }).nth(0).click();
  82  |   await expect.poll(() => issuedCodes).toBe(1);
  83  |   await page.getByRole("button", { name: "Open cake shop" }).nth(1).click();
  84  |   await expect.poll(() => issuedCodes).toBe(2);
  85  |   // The demo uses one local host for the platform and both tenants; simulate each exchanged tenant session.
  86  |   activeTenant = tenantA;
  87  |   await page.goto("/account", { waitUntil: "domcontentloaded" });
  88  |   await expect(page).toHaveURL(/\/account(?:\?|$)/);
  89  |   await expect.poll(() => dashboardRequests).toBeGreaterThan(0);
  90  |   await expect(page.getByRole("heading", { name: "Welcome, Shared Demo Customer" })).toBeVisible();
  91  |   await expect(page.getByText("CC-ONLY-ORDER")).toBeVisible();
  92  |   await expect(page.getByText("SB-ONLY-ORDER")).toHaveCount(0);
  93  |   activeTenant = tenantB;
  94  |   const priorDashboardRequests = dashboardRequests;
  95  |   await page.reload({ waitUntil: "domcontentloaded" });
  96  |   await expect(page).toHaveURL(/\/account(?:\?|$)/);
  97  |   await expect.poll(() => dashboardRequests).toBeGreaterThan(priorDashboardRequests);
  98  |   await expect(page.getByRole("heading", { name: "Welcome, Shared Demo Customer" })).toBeVisible();
  99  |   await expect(page.getByText("SB-ONLY-ORDER")).toBeVisible();
  100 |   await expect(page.getByText("CC-ONLY-ORDER")).toHaveCount(0);
  101 | });
  102 | 
  103 | test("customer confirms a delivered order and the order closes", async ({ page, baseURL }) => {
  104 |   await customerCookie(page, baseURL);
  105 |   let status = "Delivered";
  106 |   await page.route("**/api/auth/customer/session", route => route.fulfill({ json: { authenticated: true } }));
  107 |   await mockOrderSupport(page, orderA, () => orderDetail(orderA, status, status === "Delivered" ? ["confirmReceipt"] : [], "CC-DELIVERED"), undefined, () => { status = "Completed"; });
  108 |   page.on("dialog", dialog => dialog.accept());
  109 |   await page.goto(`/account/orders/${orderA}`);
> 110 |   await expect(page.getByRole("button", { name: "Confirm receipt & close" }).first()).toBeVisible();
      |                                                                                       ^ Error: expect(locator).toBeVisible() failed
  111 |   await page.getByRole("button", { name: "Confirm receipt & close" }).first().click();
  112 |   await expect(page.getByText("Thanks for confirming receipt.")).toBeVisible();
  113 |   await expect(page.getByText("Completed", { exact: true }).first()).toBeVisible();
  114 | });
  115 | 
  116 | test("the auto-close result completes an untouched order but leaves a reported-issue order open", async ({ page, baseURL }) => {
  117 |   test.setTimeout(120_000);
  118 |   await customerCookie(page, baseURL);
  119 |   let firstStatus = "Delivered"; let secondStatus = "Delivered"; let issueReported = false;
  120 |   let firstClosesAt = Number.POSITIVE_INFINITY; let secondClosesAt = Number.POSITIVE_INFINITY;
  121 |   const updateAutoClose = () => { if (Date.now() >= firstClosesAt) firstStatus = "Completed"; if (Date.now() >= secondClosesAt && !issueReported) secondStatus = "Completed"; };
  122 |   await page.route("**/api/auth/customer/session", route => route.fulfill({ json: { authenticated: true } }));
  123 |   await page.route("**/api/store/**", async route => {
  124 |     updateAutoClose();
  125 |     const url = new URL(route.request().url()); const path = url.pathname.replace(/^\/api\/store/, ""); const method = route.request().method();
  126 |     if (path === `/me/orders/${orderA}` && method === "GET") return route.fulfill({ json: orderDetail(orderA, firstStatus, firstStatus === "Delivered" ? ["confirmReceipt", "reportIssue"] : [], "AUTO-CLOSE-OK") });
  127 |     if (path === `/me/orders/${orderB}` && method === "GET") return route.fulfill({ json: { ...orderDetail(orderB, secondStatus, secondStatus === "Delivered" ? ["confirmReceipt", "reportIssue"] : [], "ISSUE-OPEN"), hasOpenIssue: issueReported } });
  128 |     if ((path === `/payments/orders/${orderA}/documents` || path === `/payments/orders/${orderB}/documents`) && method === "GET") return route.fulfill({ json: { invoice: null, receipts: [] } });
  129 |     if (path === "/me/transactions") return route.fulfill({ json: { items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 } });
  130 |     if (path === "/me/wallet") return route.fulfill({ json: { customerId: "e2e", balance: 0, currency: "NGN", enabled: false } });
  131 |     if (path === `/me/orders/${orderB}/report-issue` && method === "POST") { issueReported = true; return route.fulfill({ json: { orderId: orderB, hasOpenIssue: true } }); }
  132 |     return route.fulfill({ status: 404, json: { code: "NOT_MOCKED", message: path } });
  133 |   });
  134 |   await page.goto(`/account/orders/${orderA}`);
  135 |   await expect(page.getByText("Delivered", { exact: true }).first()).toBeVisible();
  136 |   firstClosesAt = Date.now() + 1000;
  137 |   await page.waitForTimeout(1300); await page.reload();
  138 |   await expect(page.getByText("Completed", { exact: true }).first()).toBeVisible();
  139 |   await page.goto(`/account/orders/${orderB}`);
  140 |   await page.getByRole("button", { name: "Report a problem" }).click();
  141 |   await page.getByLabel("Tell us what happened").fill("The cake arrived damaged.");
  142 |   await page.getByRole("button", { name: "Send report" }).click();
  143 |   await expect.poll(() => issueReported).toBe(true);
  144 |   secondClosesAt = Date.now() + 1000;
  145 |   await page.waitForTimeout(1300); await page.reload();
  146 |   await expect(page.getByText("Delivered", { exact: true }).first()).toBeVisible();
  147 |   await expect(page.getByRole("button", { name: "Confirm receipt & close" }).first()).toBeVisible();
  148 | });
  149 | 
  150 | test("staff can approve a cancellation request after production starts and the customer sees the decision", async ({ page, baseURL }) => {
  151 |   await customerCookie(page, baseURL);
  152 |   let requestStatus = "Pending"; let orderStatus = "InProduction";
  153 |   await page.context().addCookies([{ name: "staff_access_token", value: `header.${Buffer.from(JSON.stringify({ permission: ["orders.manage", "customers.view"] })).toString("base64url")}.signature`, url: baseURL! }]);
  154 |   await page.route("**/api/auth/customer/session", route => route.fulfill({ json: { authenticated: true } }));
  155 |   await page.route("**/api/auth/admin/**", async route => {
  156 |     const path = new URL(route.request().url()).pathname;
  157 |     if (path.endsWith("/session")) return route.fulfill({ json: { permissions: ["orders.manage", "customers.view"] } });
  158 |     if (path.endsWith("/order-requests/cancellations")) return route.fulfill({ json: { items: requestStatus === "Pending" ? [{ id: "request-e2e", orderId: orderA, orderNumber: "PRODUCTION-ORDER", status: requestStatus,
  159 |       customerName: "Demo Customer", reason: "Need to cancel", quotedRefundAmount: 20000, quotedFeeAmount: 5000, refundDestination: "OriginalPaymentMethod" }] : [], page: 1, pageSize: 50, totalCount: requestStatus === "Pending" ? 1 : 0, totalPages: 1 } });
  160 |     if (path.endsWith("/decision") && route.request().method() === "POST") { requestStatus = "Approved"; orderStatus = "Cancelled"; return route.fulfill({ json: { status: requestStatus, refundAmount: 20000 } }); }
  161 |     return route.fulfill({ status: 404, json: { message: `Unmocked ${path}` } });
  162 |   });
  163 |   await page.route("**/api/store/**", async route => {
  164 |     const url = new URL(route.request().url()); const path = url.pathname.replace(/^\/api\/store/, ""); const method = route.request().method();
  165 |     if (path === `/me/orders/${orderA}` && method === "GET") return route.fulfill({ json: { ...orderDetail(orderA, orderStatus, orderStatus === "InProduction" ? ["requestCancellation"] : [], "PRODUCTION-ORDER"), timeline: [
  166 |       { status: "InProduction", label: "In production", atUtc: new Date().toISOString(), note: requestStatus === "Approved" ? "Cancellation request approved by staff." : null },
  167 |       ...(requestStatus === "Approved" ? [{ status: "Cancelled", label: "Cancelled", atUtc: new Date().toISOString(), note: "Cancellation request approved. Refund initiated." }] : [])] } });
  168 |     if (path === `/me/orders/${orderA}/cancellation-request` && method === "POST") { requestStatus = "Pending"; return route.fulfill({ json: { orderId: orderA, requestStatus } }); }
  169 |     if (path === "/me/notifications" && method === "GET") return route.fulfill({ json: requestStatus === "Approved" ? [{ id: "notification-e2e", eventKey: "order.cancellation.approved", title: "Cancellation approved", body: "Your cancellation request was approved.", linkUrl: `/account/orders/${orderA}`, createdAtUtc: new Date().toISOString(), readAtUtc: null }] : [] });
  170 |     if (path === `/payments/orders/${orderA}/documents` && method === "GET") return route.fulfill({ json: { invoice: null, receipts: [] } });
  171 |     if (path === "/me/transactions") return route.fulfill({ json: { items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 } });
  172 |     if (path === "/me/wallet") return route.fulfill({ json: { customerId: "e2e", balance: 0, currency: "NGN", enabled: false } });
  173 |     return route.fulfill({ status: 404, json: { code: "NOT_MOCKED", message: path } });
  174 |   });
  175 |   await page.goto(`/account/orders/${orderA}`);
  176 |   await page.getByRole("button", { name: "Request cancellation", exact: true }).click();
  177 |   await page.getByLabel("Reason").fill("Need to cancel");
  178 |   await page.getByRole("button", { name: "Send request" }).click();
  179 |   await expect(page.getByText("Your cancellation request was sent to the business.")).toBeVisible();
  180 |   await page.goto("/admin/order-requests");
  181 |   await expect(page.getByRole("heading", { name: "Customer requests" })).toBeVisible();
  182 |   await page.getByRole("button", { name: "Approve" }).click();
  183 |   await expect(page.getByText("Request approved.")).toBeVisible();
  184 |   await page.goto(`/account/orders/${orderA}`);
  185 |   await expect(page.getByText("Cancellation request approved. Refund initiated.")).toBeVisible();
  186 | });
  187 | 
```