# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: customer-portal-journeys.spec.ts >> staff can approve a cancellation request after production starts and the customer sees the decision
- Location: tests\customer-portal-journeys.spec.ts:150:5

# Error details

```
Test timeout of 120000ms exceeded.
```

```
Error: locator.click: Test timeout of 120000ms exceeded.
Call log:
  - waiting for getByRole('button', { name: 'Request cancellation', exact: true })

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
  110 |   await expect(page.getByRole("button", { name: "Confirm receipt & close" }).first()).toBeVisible();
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
> 176 |   await page.getByRole("button", { name: "Request cancellation", exact: true }).click();
      |                                                                                 ^ Error: locator.click: Test timeout of 120000ms exceeded.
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