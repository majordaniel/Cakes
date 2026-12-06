import { expect, test } from "@playwright/test";

test("an order placed at checkout appears on the customer dashboard immediately", async ({ page, baseURL }) => {
  const order = {
    id: "20000000-0000-0000-0000-000000000006", orderNumber: "CAKE-2026-0042", createdAtUtc: new Date().toISOString(),
    status: "PendingPayment", statusLabel: "Awaiting payment", fulfilmentType: "pickup", branchName: "Ikeja Central",
    requestedDate: new Date(Date.now() + 7 * 86_400_000).toISOString().slice(0, 10), grandTotal: 27500, balanceDue: 27500,
    paymentStatus: "Unpaid", itemCount: 1, thumbnailUrl: null,
  };
  let checkoutPlaced = false;
  await page.context().addCookies([{ name: "customer_access_token", value: "e2e-customer-session", url: baseURL! }]);
  await page.route("**/api/store/**", async route => {
    const url = new URL(route.request().url()); const path = url.pathname.replace(/^\/api\/store/, "");
    if (path === "/checkout" && route.request().method() === "POST") {
      checkoutPlaced = true;
      return route.fulfill({ status: 201, json: { id: order.id, orderNumber: order.orderNumber, status: order.status } });
    }
    if (path === "/me/dashboard" && route.request().method() === "GET")
      return route.fulfill({ json: { customerName: "Dashboard Customer", activeOrders: checkoutPlaced ? 1 : 0,
        upcomingOrders: checkoutPlaced ? 1 : 0, outstandingBalance: checkoutPlaced ? 27500 : 0,
        recentOrders: checkoutPlaced ? [order] : [] } });
    return route.fulfill({ status: 404, json: { code: "NOT_FOUND" } });
  });

  await page.goto("/");
  const response = await page.evaluate(async () => fetch("/api/store/checkout", {
    method: "POST", headers: { "content-type": "application/json", "Idempotency-Key": "dashboard-e2e-checkout" },
    body: JSON.stringify({ requestedDate: "2030-01-01", timeSlotId: "20000000-0000-0000-0000-000000000005" }),
  }).then(result => result.status));
  expect(response).toBe(201);

  await page.goto("/account");
  await expect(page.getByRole("heading", { name: "Welcome, Dashboard Customer" })).toBeVisible();
  await expect(page.getByText("CAKE-2026-0042")).toBeVisible();
  await expect(page.getByText("Awaiting payment")).toBeVisible();
});
