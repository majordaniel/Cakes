import { expect, test, type APIRequestContext, type Page } from "@playwright/test";

const branchId = "c1111111-1111-4111-8111-111111111111";
const orderId = "c2222222-2222-4222-8222-222222222222";
const ticketId = "c3333333-3333-4333-8333-333333333333";
const deliveryId = "c4444444-4444-4444-8444-444444444444";
const riderId = "c5555555-5555-4555-8555-555555555555";

const api = process.env.DEMO_API_BASE_URL ?? "http://127.0.0.1:5080";
const internalKey = process.env.INTERNAL_API_KEY ?? "CakeShop_Local_Internal_Api_Key_2026_ChangeMe!";

async function signInRole(page: Page, request: APIRequestContext, baseURL: string | undefined, host: string, email: string) {
  const response = await request.post(`${api}/api/v1/auth/staff/login`, {
    headers: { "X-Tenant-Host": host, "X-Internal-Api-Key": internalKey },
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

for (const host of ["xyz.localhost", "abc.localhost"]) {
test(`${host} seeded production, collection, logistics and rider roles complete a paid order handoff`, async ({ page, baseURL, request }) => {
  test.setTimeout(120_000);
  await page.addInitScript(() => { window.print = () => undefined; });
  await page.context().setExtraHTTPHeaders({ "x-forwarded-host": host });
  const tenant = host.startsWith("xyz") ? "xyz" : "abc";
  const email = (role: string) => `${role}@${tenant}.test`;
  await signInRole(page, request, baseURL, host, email("prodmanager"));

  let ticketStatus = "Queued"; let orderStatus = "Confirmed"; let signedOut = false; let checkPassed = false;
  let currentDeliveryStatus: string | null = null; let riderUserId: string | null = null; const flow = ["payment confirmed: paid order begins Confirmed"];
  const apiBase = "/api/auth/admin/v1/admin";
  await page.route("**/api/auth/admin/**", async route => {
    const request = route.request(); const method = request.method(); const url = new URL(request.url());
    const path = url.pathname.startsWith(apiBase) ? url.pathname.slice(apiBase.length) : `/rider${url.pathname.split("/api/auth/admin/v1/rider")[1] ?? ""}`;
    const json = (body: unknown, status = 200) => route.fulfill({ status, json: body });
    if (path === "/branches") return json({ items: [{ id: branchId, name: "Central Kitchen" }], page: 1, pageSize: 100, total: 1, totalPages: 1 });
    if (path === "/production/assignees") return json([{ id: riderId, fullName: "Baker Pat", email: "pat@example.test" }]);
    if (path === "/production/tickets" && method === "GET") return json({ items: [{ id: ticketId, orderId, orderNumber: "FLOW-001", orderItemId: "c6666666-6666-4666-8666-666666666666", productId: "c7777777-7777-4777-8777-777777777777", productName: "Vanilla celebration cake", quantity: 1, branchId, assignedBakerUserId: null, assignedDecoratorUserId: null, dueDate: "2026-11-04", dueTime: "14:00:00", status: ticketStatus, priority: "Normal", isUrgent: false, options: [{ group: "Size", value: "8 inch", kind: "Size", priceAdjustment: 0 }], messageOnCake: "Happy birthday", designNotes: "Gold piping", allergens: "Contains dairy", referenceImages: [], history: [] }], page: 1, pageSize: 100, totalCount: 1 });
    if (path === "/production/sheet") return json([{ productId: "c7777777-7777-4777-8777-777777777777", productName: "Vanilla celebration cake", size: "8 inch", variety: "Vanilla", ticketCount: 1, totalQuantity: 1, hasUrgentTicket: false }]);
    if (path === "/production/capacity") return json({ branchId, date: "2026-11-04", capacityUnits: 20, bookedUnits: 1, availableUnits: 19 });
    if (path === `/production/tickets/${ticketId}/assignment`) return json({});
    if (path === `/production/tickets/${ticketId}/status` && method === "PUT") { ticketStatus = (request.postDataJSON() as { status: string }).status; if (ticketStatus === "Baking") { orderStatus = "InProduction"; flow.push("production started"); } if (ticketStatus === "Ready") { orderStatus = "QualityCheck"; flow.push("all tickets Ready"); } return json({}); }
    if (path === `/production/tickets/${ticketId}/urgency`) return json({});
    if (path === "/collection/queue") return json({ items: orderStatus === "QualityCheck" && !signedOut ? [{ orderId, orderNumber: "FLOW-001", customerName: "Sam Customer", customerPhone: "+2348000000123", branchId, branchName: "Central Kitchen", fulfilmentType: "delivery", requestedDate: "2026-11-04", dueTime: "14:00:00", itemCount: 1, balanceDue: 0, createdAt: "2026-11-03T10:00:00Z" }] : [], page: 1, pageSize: 100, totalCount: orderStatus === "QualityCheck" && !signedOut ? 1 : 0 });
    if (path === `/collection/orders/${orderId}/checklist`) return json({ orderId, orderNumber: "FLOW-001", customerName: "Sam Customer", items: [{ key: "cake:size", category: "Size", label: "Cake size", expectedValue: "8 inch", isChecked: false, canPass: true }, { key: "order:balance", category: "Payment", label: "Order balance", expectedValue: "Cleared", isChecked: false, canPass: true }], balanceDue: 0, balanceCleared: true });
    if (path === `/collection/orders/${orderId}/check` && method === "POST") { checkPassed = (request.postDataJSON() as { passed: boolean }).passed; if (checkPassed) flow.push("collection checklist passed"); return json({}); }
    if (path === `/collection/orders/${orderId}/slip/print`) return json({ printLogId: "c8888888-8888-4888-8888-888888888888", orderNumber: "FLOW-001", customerName: "Sam Customer", customerPhone: "+2348000000123", items: [{ productName: "Vanilla celebration cake", quantity: 1, size: "8 inch", variety: "Vanilla", colour: "White", messageOnCake: "Happy birthday", designNotes: "Gold piping", allergens: "Contains dairy", addOns: [] }], fulfilmentLine: "DELIVERY to 1 Sample Street from Central Kitchen", qrBarcodeValue: "cakeshop-order:FLOW-001", grandTotal: 42000, amountPaid: 42000, balanceDue: 0, printedAtUtc: "2026-11-03T12:00:00Z" });
    if (path === `/collection/orders/${orderId}/sign-out` && method === "POST") { signedOut = true; orderStatus = "ReadyForCollection"; flow.push("collection signed out"); return json({ orderId, orderNumber: "FLOW-001", pickupCode: "123456", signedOutByUserId: riderId, signedOutAtUtc: "2026-11-03T12:30:00Z", status: orderStatus }); }
    if (path === "/logistics/orders") return json({ items: signedOut ? [{ orderId, orderNumber: "FLOW-001", deliveryId: currentDeliveryStatus ? deliveryId : null, branchId, branchName: "Central Kitchen", fulfilmentType: "delivery", requestedDate: "2026-11-04", orderStatus, deliveryStatus: currentDeliveryStatus, riderUserId, customerName: "Sam Customer", customerPhone: "+2348000000123", deliveryAddress: "1 Sample Street", etaAtUtc: "2026-11-04T14:00:00Z", balanceDue: 0 }] : [], page: 1, pageSize: 100, totalCount: signedOut ? 1 : 0 });
    if (path === "/logistics/riders") return json([{ id: riderId, fullName: "Rider Jo", phone: "+2348000000456", email: "jo@example.test" }]);
    if (path === "/branches" || path.includes("/delivery-zones")) return json({ items: [], page: 1, pageSize: 100, total: 0, totalPages: 0 });
    if (path === "/logistics/deliveries/assign" && method === "POST") { riderUserId = (request.postDataJSON() as { riderUserId: string }).riderUserId; currentDeliveryStatus = "Assigned"; flow.push("rider assigned"); return json({ deliveryId, orderId, riderUserId, deliveryStatus: currentDeliveryStatus, orderStatus, scheduledAtUtc: "2026-11-04T14:00:00Z", etaAtUtc: "2026-11-04T14:30:00Z" }); }
    if (path === "/rider/deliveries" && method === "GET") return json({ items: currentDeliveryStatus === "Delivered" || !currentDeliveryStatus ? [] : [{ deliveryId, orderId, orderNumber: "FLOW-001", branchId, branchName: "Central Kitchen", zoneName: "Island", deliveryStatus: currentDeliveryStatus, orderStatus, scheduledAtUtc: "2026-11-04T14:00:00Z", etaAtUtc: "2026-11-04T14:30:00Z", customerName: "Sam Customer", customerPhone: "+2348000000123", deliveryAddress: "1 Sample Street", notes: "Call on arrival", items: ["Vanilla celebration cake"] }], page: 1, pageSize: 100, totalCount: currentDeliveryStatus === "Delivered" || !currentDeliveryStatus ? 0 : 1 });
    if (path === `/rider/deliveries/${deliveryId}/out` && method === "POST") { currentDeliveryStatus = "OutForDelivery"; orderStatus = "OutForDelivery"; flow.push("rider started route"); return json({ deliveryId, orderId, deliveryStatus: currentDeliveryStatus, orderStatus }); }
    if (path === `/rider/deliveries/${deliveryId}/delivered` && method === "POST") { expect((request.postDataJSON() as { otp: string }).otp).toBe("123456"); currentDeliveryStatus = "Delivered"; orderStatus = "Delivered"; flow.push("delivery proved and completed"); return json({ deliveryId, orderId, deliveryStatus: currentDeliveryStatus, orderStatus }); }
    return json({ message: `Unmocked ${method} ${path}` }, 404);
  });

  await page.goto("/admin/production");
  await expect(page.getByRole("heading", { name: "Production board" })).toBeVisible();
  await expect(page.getByText("Vanilla celebration cake", { exact: true }).first()).toBeVisible();
  await page.getByLabel("Baker assignment").selectOption(riderId);
  await page.getByRole("button", { name: "Save assignment" }).click();
  await signInRole(page, request, baseURL, host, email("baker"));
  await page.goto("/admin/production");
  await expect(page.getByRole("heading", { name: "Production board" })).toBeVisible();
  await page.getByRole("button", { name: "Start baking" }).click();
  await page.getByRole("button", { name: "Move to Cooling" }).click();
  await signInRole(page, request, baseURL, host, email("decorator"));
  await page.goto("/admin/production");
  await expect(page.getByRole("heading", { name: "Production board" })).toBeVisible();
  await page.getByRole("button", { name: "Move to Decorating" }).click();
  await page.getByRole("button", { name: "Move to Ready" }).click();

  await signInRole(page, request, baseURL, host, email("collection"));
  await page.goto("/admin/collection");
  await expect(page.getByRole("heading", { name: "Collection checks", exact: true })).toBeVisible();
  await page.getByRole("button", { name: /FLOW-001/ }).click();
  await page.getByRole("checkbox", { name: "Cake size Expected: 8 inch" }).check({ force: true });
  await page.getByRole("checkbox", { name: "Order balance Expected: Cleared" }).check({ force: true });
  await page.getByRole("button", { name: "Pass quality checklist" }).click();
  await page.getByRole("button", { name: "Log print and print slip" }).click();
  await expect(page.getByText(/QR \/ barcode: cakeshop-order/)).toHaveText("QR / barcode: cakeshop-order:FLOW-001");
  await page.getByRole("button", { name: "Sign cake out" }).click();

  await signInRole(page, request, baseURL, host, email("logistics"));
  await page.goto("/admin/logistics");
  await expect(page.getByRole("heading", { name: "Dispatch board" })).toBeVisible();
  await expect(page.getByText("1 Sample Street")).toBeVisible();
  await page.getByRole("combobox", { name: "Rider for FLOW-001" }).selectOption(riderId);
  await page.getByRole("button", { name: "Assign / reassign rider" }).click();

  await signInRole(page, request, baseURL, host, email("rider1"));
  await page.goto("/admin/rider");
  await expect(page.getByRole("heading", { name: "My deliveries" })).toBeVisible();
  await expect(page.getByText("1 Sample Street")).toBeVisible();
  await page.getByRole("button", { name: /Start route/ }).click();
  await page.getByLabel("Customer OTP").fill("123456");
  await page.getByRole("button", { name: "Mark delivered" }).click();
  await expect(page.getByText("No deliveries assigned for this date")).toBeVisible();
  expect(orderStatus).toBe("Delivered");
  expect(flow).toEqual(["payment confirmed: paid order begins Confirmed", "production started", "all tickets Ready", "collection checklist passed", "collection signed out", "rider assigned", "rider started route", "delivery proved and completed"]);
});
}


