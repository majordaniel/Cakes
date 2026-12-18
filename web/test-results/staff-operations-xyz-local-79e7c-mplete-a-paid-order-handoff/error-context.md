# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: staff-operations.spec.ts >> xyz.localhost seeded production, collection, logistics and rider roles complete a paid order handoff
- Location: tests\staff-operations.spec.ts:27:5

# Error details

```
Test timeout of 120000ms exceeded.
```

```
Error: locator.click: Test timeout of 120000ms exceeded.
Call log:
  - waiting for getByRole('button', { name: /FLOW-001/ })

```

# Page snapshot

```yaml
- generic [active] [ref=f3e1]:
  - generic [ref=f3e2]:
    - complementary [ref=f3e3]:
      - link "C CakeShop Workspace" [ref=f3e5] [cursor=pointer]:
        - /url: /admin
        - generic [ref=f3e6]: C
        - generic [ref=f3e7]: CakeShop Workspace
      - navigation "Admin navigation" [ref=f3e8]:
        - link "Overview" [ref=f3e9] [cursor=pointer]:
          - /url: /admin
        - link "Orders" [ref=f3e10] [cursor=pointer]:
          - /url: /admin/orders
        - link "Production" [ref=f3e11] [cursor=pointer]:
          - /url: /admin/production
        - link "Collection" [ref=f3e12] [cursor=pointer]:
          - /url: /admin/collection
        - link "Logistics" [ref=f3e13] [cursor=pointer]:
          - /url: /admin/logistics
        - link "Products" [ref=f3e14] [cursor=pointer]:
          - /url: /admin/products
        - link "Notifications" [ref=f3e15] [cursor=pointer]:
          - /url: /admin/notifications
      - paragraph [ref=f3e17]: Your workspace is tailored to your role and assigned permissions.
    - generic [ref=f3e18]:
      - banner [ref=f3e19]:
        - generic [ref=f3e20]: Business workspace
        - link "View shop" [ref=f3e21] [cursor=pointer]:
          - /url: /
      - main [ref=f3e22]:
        - generic [ref=f3e23]:
          - generic [ref=f3e24]:
            - generic [ref=f3e25]:
              - paragraph [ref=f3e26]: Collection · branch queue
              - heading "Collection checks" [level=1] [ref=f3e27]
            - generic [ref=f3e28]:
              - combobox "Branch" [ref=f3e29]:
                - option "Choose branch" [selected]
              - textbox "Collection date" [ref=f3e30]: 2026-12-18
          - generic [ref=f3e31]:
            - generic [ref=f3e32]:
              - heading "Ready for quality check" [level=2] [ref=f3e33]
              - status [ref=f3e34]: Loading…
            - generic [ref=f3e35]: Select an order to verify its cake details.
  - button "Open Next.js Dev Tools" [ref=f3e42] [cursor=pointer]
  - alert [ref=f3e46]
```

# Test source

```ts
  1   | import { expect, test, type APIRequestContext, type Page } from "@playwright/test";
  2   | 
  3   | const branchId = "c1111111-1111-4111-8111-111111111111";
  4   | const orderId = "c2222222-2222-4222-8222-222222222222";
  5   | const ticketId = "c3333333-3333-4333-8333-333333333333";
  6   | const deliveryId = "c4444444-4444-4444-8444-444444444444";
  7   | const riderId = "c5555555-5555-4555-8555-555555555555";
  8   | 
  9   | const api = process.env.DEMO_API_BASE_URL ?? "http://127.0.0.1:5080";
  10  | const internalKey = process.env.INTERNAL_API_KEY ?? "CakeShop_Local_Internal_Api_Key_2026_ChangeMe!";
  11  | 
  12  | async function signInRole(page: Page, request: APIRequestContext, baseURL: string | undefined, host: string, email: string) {
  13  |   const response = await request.post(`${api}/api/v1/auth/staff/login`, {
  14  |     headers: { "X-Tenant-Host": host, "X-Internal-Api-Key": internalKey },
  15  |     data: { email, password: "Test@12345!" },
  16  |   });
  17  |   expect(response.status(), `seeded staff login for ${email}`).toBe(200);
  18  |   const session = await response.json() as { accessToken: string; refreshToken: string };
  19  |   const url = baseURL ?? "http://127.0.0.1:3000";
  20  |   await page.context().addCookies([
  21  |     { name: "staff_access_token", value: session.accessToken, url, httpOnly: true, sameSite: "Lax" },
  22  |     { name: "staff_refresh_token", value: session.refreshToken, url, httpOnly: true, sameSite: "Lax" },
  23  |   ]);
  24  | }
  25  | 
  26  | for (const host of ["xyz.localhost", "abc.localhost"]) {
  27  | test(`${host} seeded production, collection, logistics and rider roles complete a paid order handoff`, async ({ page, baseURL, request }) => {
  28  |   test.setTimeout(120_000);
  29  |   await page.addInitScript(() => { window.print = () => undefined; });
  30  |   await page.context().setExtraHTTPHeaders({ "x-forwarded-host": host });
  31  |   const tenant = host.startsWith("xyz") ? "xyz" : "abc";
  32  |   const email = (role: string) => `${role}@${tenant}.test`;
  33  |   await signInRole(page, request, baseURL, host, email("prodmanager"));
  34  | 
  35  |   let ticketStatus = "Queued"; let orderStatus = "Confirmed"; let signedOut = false; let checkPassed = false;
  36  |   let currentDeliveryStatus: string | null = null; let riderUserId: string | null = null; const flow = ["payment confirmed: paid order begins Confirmed"];
  37  |   const apiBase = "/api/auth/admin/v1/admin";
  38  |   await page.route("**/api/auth/admin/**", async route => {
  39  |     const request = route.request(); const method = request.method(); const url = new URL(request.url());
  40  |     const path = url.pathname.startsWith(apiBase) ? url.pathname.slice(apiBase.length) : `/rider${url.pathname.split("/api/auth/admin/v1/rider")[1] ?? ""}`;
  41  |     const json = (body: unknown, status = 200) => route.fulfill({ status, json: body });
  42  |     if (path === "/branches") return json({ items: [{ id: branchId, name: "Central Kitchen" }], page: 1, pageSize: 100, total: 1, totalPages: 1 });
  43  |     if (path === "/production/assignees") return json([{ id: riderId, fullName: "Baker Pat", email: "pat@example.test" }]);
  44  |     if (path === "/production/tickets" && method === "GET") return json({ items: [{ id: ticketId, orderId, orderNumber: "FLOW-001", orderItemId: "c6666666-6666-4666-8666-666666666666", productId: "c7777777-7777-4777-8777-777777777777", productName: "Vanilla celebration cake", quantity: 1, branchId, assignedBakerUserId: null, assignedDecoratorUserId: null, dueDate: "2026-11-04", dueTime: "14:00:00", status: ticketStatus, priority: "Normal", isUrgent: false, options: [{ group: "Size", value: "8 inch", kind: "Size", priceAdjustment: 0 }], messageOnCake: "Happy birthday", designNotes: "Gold piping", allergens: "Contains dairy", referenceImages: [], history: [] }], page: 1, pageSize: 100, totalCount: 1 });
  45  |     if (path === "/production/sheet") return json([{ productId: "c7777777-7777-4777-8777-777777777777", productName: "Vanilla celebration cake", size: "8 inch", variety: "Vanilla", ticketCount: 1, totalQuantity: 1, hasUrgentTicket: false }]);
  46  |     if (path === "/production/capacity") return json({ branchId, date: "2026-11-04", capacityUnits: 20, bookedUnits: 1, availableUnits: 19 });
  47  |     if (path === `/production/tickets/${ticketId}/assignment`) return json({});
  48  |     if (path === `/production/tickets/${ticketId}/status` && method === "PUT") { ticketStatus = (request.postDataJSON() as { status: string }).status; if (ticketStatus === "Baking") { orderStatus = "InProduction"; flow.push("production started"); } if (ticketStatus === "Ready") { orderStatus = "QualityCheck"; flow.push("all tickets Ready"); } return json({}); }
  49  |     if (path === `/production/tickets/${ticketId}/urgency`) return json({});
  50  |     if (path === "/collection/queue") return json({ items: orderStatus === "QualityCheck" && !signedOut ? [{ orderId, orderNumber: "FLOW-001", customerName: "Sam Customer", customerPhone: "+2348000000123", branchId, branchName: "Central Kitchen", fulfilmentType: "delivery", requestedDate: "2026-11-04", dueTime: "14:00:00", itemCount: 1, balanceDue: 0, createdAt: "2026-11-03T10:00:00Z" }] : [], page: 1, pageSize: 100, totalCount: orderStatus === "QualityCheck" && !signedOut ? 1 : 0 });
  51  |     if (path === `/collection/orders/${orderId}/checklist`) return json({ orderId, orderNumber: "FLOW-001", customerName: "Sam Customer", items: [{ key: "cake:size", category: "Size", label: "Cake size", expectedValue: "8 inch", isChecked: false, canPass: true }, { key: "order:balance", category: "Payment", label: "Order balance", expectedValue: "Cleared", isChecked: false, canPass: true }], balanceDue: 0, balanceCleared: true });
  52  |     if (path === `/collection/orders/${orderId}/check` && method === "POST") { checkPassed = (request.postDataJSON() as { passed: boolean }).passed; if (checkPassed) flow.push("collection checklist passed"); return json({}); }
  53  |     if (path === `/collection/orders/${orderId}/slip/print`) return json({ printLogId: "c8888888-8888-4888-8888-888888888888", orderNumber: "FLOW-001", customerName: "Sam Customer", customerPhone: "+2348000000123", items: [{ productName: "Vanilla celebration cake", quantity: 1, size: "8 inch", variety: "Vanilla", colour: "White", messageOnCake: "Happy birthday", designNotes: "Gold piping", allergens: "Contains dairy", addOns: [] }], fulfilmentLine: "DELIVERY to 1 Sample Street from Central Kitchen", qrBarcodeValue: "cakeshop-order:FLOW-001", grandTotal: 42000, amountPaid: 42000, balanceDue: 0, printedAtUtc: "2026-11-03T12:00:00Z" });
  54  |     if (path === `/collection/orders/${orderId}/sign-out` && method === "POST") { signedOut = true; orderStatus = "ReadyForCollection"; flow.push("collection signed out"); return json({ orderId, orderNumber: "FLOW-001", pickupCode: "123456", signedOutByUserId: riderId, signedOutAtUtc: "2026-11-03T12:30:00Z", status: orderStatus }); }
  55  |     if (path === "/logistics/orders") return json({ items: signedOut ? [{ orderId, orderNumber: "FLOW-001", deliveryId: currentDeliveryStatus ? deliveryId : null, branchId, branchName: "Central Kitchen", fulfilmentType: "delivery", requestedDate: "2026-11-04", orderStatus, deliveryStatus: currentDeliveryStatus, riderUserId, customerName: "Sam Customer", customerPhone: "+2348000000123", deliveryAddress: "1 Sample Street", etaAtUtc: "2026-11-04T14:00:00Z", balanceDue: 0 }] : [], page: 1, pageSize: 100, totalCount: signedOut ? 1 : 0 });
  56  |     if (path === "/logistics/riders") return json([{ id: riderId, fullName: "Rider Jo", phone: "+2348000000456", email: "jo@example.test" }]);
  57  |     if (path === "/branches" || path.includes("/delivery-zones")) return json({ items: [], page: 1, pageSize: 100, total: 0, totalPages: 0 });
  58  |     if (path === "/logistics/deliveries/assign" && method === "POST") { riderUserId = (request.postDataJSON() as { riderUserId: string }).riderUserId; currentDeliveryStatus = "Assigned"; flow.push("rider assigned"); return json({ deliveryId, orderId, riderUserId, deliveryStatus: currentDeliveryStatus, orderStatus, scheduledAtUtc: "2026-11-04T14:00:00Z", etaAtUtc: "2026-11-04T14:30:00Z" }); }
  59  |     if (path === "/rider/deliveries" && method === "GET") return json({ items: currentDeliveryStatus === "Delivered" || !currentDeliveryStatus ? [] : [{ deliveryId, orderId, orderNumber: "FLOW-001", branchId, branchName: "Central Kitchen", zoneName: "Island", deliveryStatus: currentDeliveryStatus, orderStatus, scheduledAtUtc: "2026-11-04T14:00:00Z", etaAtUtc: "2026-11-04T14:30:00Z", customerName: "Sam Customer", customerPhone: "+2348000000123", deliveryAddress: "1 Sample Street", notes: "Call on arrival", items: ["Vanilla celebration cake"] }], page: 1, pageSize: 100, totalCount: currentDeliveryStatus === "Delivered" || !currentDeliveryStatus ? 0 : 1 });
  60  |     if (path === `/rider/deliveries/${deliveryId}/out` && method === "POST") { currentDeliveryStatus = "OutForDelivery"; orderStatus = "OutForDelivery"; flow.push("rider started route"); return json({ deliveryId, orderId, deliveryStatus: currentDeliveryStatus, orderStatus }); }
  61  |     if (path === `/rider/deliveries/${deliveryId}/delivered` && method === "POST") { expect((request.postDataJSON() as { otp: string }).otp).toBe("123456"); currentDeliveryStatus = "Delivered"; orderStatus = "Delivered"; flow.push("delivery proved and completed"); return json({ deliveryId, orderId, deliveryStatus: currentDeliveryStatus, orderStatus }); }
  62  |     return json({ message: `Unmocked ${method} ${path}` }, 404);
  63  |   });
  64  | 
  65  |   await page.goto("/admin/production");
  66  |   await expect(page.getByRole("heading", { name: "Production board" })).toBeVisible();
  67  |   await expect(page.getByText("Vanilla celebration cake", { exact: true }).first()).toBeVisible();
  68  |   await page.getByLabel("Baker assignment").selectOption(riderId);
  69  |   await page.getByRole("button", { name: "Save assignment" }).click();
  70  |   await signInRole(page, request, baseURL, host, email("baker"));
  71  |   await page.goto("/admin/production");
  72  |   await expect(page.getByRole("heading", { name: "Production board" })).toBeVisible();
  73  |   await page.getByRole("button", { name: "Start baking" }).click();
  74  |   await page.getByRole("button", { name: "Move to Cooling" }).click();
  75  |   await signInRole(page, request, baseURL, host, email("decorator"));
  76  |   await page.goto("/admin/production");
  77  |   await expect(page.getByRole("heading", { name: "Production board" })).toBeVisible();
  78  |   await page.getByRole("button", { name: "Move to Decorating" }).click();
  79  |   await page.getByRole("button", { name: "Move to Ready" }).click();
  80  | 
  81  |   await signInRole(page, request, baseURL, host, email("collection"));
  82  |   await page.goto("/admin/collection");
  83  |   await expect(page.getByRole("heading", { name: "Collection checks", exact: true })).toBeVisible();
> 84  |   await page.getByRole("button", { name: /FLOW-001/ }).click();
      |                                                        ^ Error: locator.click: Test timeout of 120000ms exceeded.
  85  |   await page.getByRole("checkbox", { name: "Cake size Expected: 8 inch" }).check({ force: true });
  86  |   await page.getByRole("checkbox", { name: "Order balance Expected: Cleared" }).check({ force: true });
  87  |   await page.getByRole("button", { name: "Pass quality checklist" }).click();
  88  |   await page.getByRole("button", { name: "Log print and print slip" }).click();
  89  |   await expect(page.getByText(/QR \/ barcode: cakeshop-order/)).toHaveText("QR / barcode: cakeshop-order:FLOW-001");
  90  |   await page.getByRole("button", { name: "Sign cake out" }).click();
  91  | 
  92  |   await signInRole(page, request, baseURL, host, email("logistics"));
  93  |   await page.goto("/admin/logistics");
  94  |   await expect(page.getByRole("heading", { name: "Dispatch board" })).toBeVisible();
  95  |   await expect(page.getByText("1 Sample Street")).toBeVisible();
  96  |   await page.getByRole("combobox", { name: "Rider for FLOW-001" }).selectOption(riderId);
  97  |   await page.getByRole("button", { name: "Assign / reassign rider" }).click();
  98  | 
  99  |   await signInRole(page, request, baseURL, host, email("rider1"));
  100 |   await page.goto("/admin/rider");
  101 |   await expect(page.getByRole("heading", { name: "My deliveries" })).toBeVisible();
  102 |   await expect(page.getByText("1 Sample Street")).toBeVisible();
  103 |   await page.getByRole("button", { name: /Start route/ }).click();
  104 |   await page.getByLabel("Customer OTP").fill("123456");
  105 |   await page.getByRole("button", { name: "Mark delivered" }).click();
  106 |   await expect(page.getByText("No deliveries assigned for this date")).toBeVisible();
  107 |   expect(orderStatus).toBe("Delivered");
  108 |   expect(flow).toEqual(["payment confirmed: paid order begins Confirmed", "production started", "all tickets Ready", "collection checklist passed", "collection signed out", "rider assigned", "rider started route", "delivery proved and completed"]);
  109 | });
  110 | }
  111 | 
  112 | 
  113 | 
```