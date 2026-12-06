import { expect, test } from "@playwright/test";

test("visitor adds a product, registers inline, pays with the fake gateway, and sees success", async ({ page, baseURL }) => {
  test.setTimeout(120_000);
  page.on("pageerror", error => console.error("checkout page error:", error));
  const branchId = "20000000-0000-0000-0000-000000000002";
  const productId = "10000000-0000-0000-0000-000000000001";
  const date = new Date(Date.now() + 7 * 86_400_000).toISOString().slice(0, 10);
  let cart: Record<string, unknown> | null = null;
  let lifecycleStatus = "PendingPayment";
  let cancellationRecorded = false;
  const orderId = "20000000-0000-0000-0000-000000000006";
  const transaction = (type: string, id: string, amount: number) => ({ id, type, status: "Confirmed", reference: `e2e-${id}`,
    amount, currency: "NGN", atUtc: new Date().toISOString(), orderId, orderNumber: "E2E-ORDER", description: type === "refund" ? "Cancellation refund" : "Card payment" });

  await page.route("**/api/store/**", async route => {
    const url = new URL(route.request().url());
    const method = route.request().method();
    const path = url.pathname.replace(/^\/api\/store/, "");
    if (path === "/products/__e2e__/price-quote" && method === "POST")
      return route.fulfill({ json: { productId, branchId, basePrice: 25000, optionsTotal: 0, addOnsTotal: 0, total: 25000, productionUnits: 1 } });
    if (path === "/branches/options" && method === "GET")
      return route.fulfill({ json: [{ id: branchId, name: "Test Pickup Branch", address: "1 Test Street", phone: null, mapUrl: null, openingHours: [], nextAvailableDate: date }] });
    if (path === "/cart" && method === "GET") {
      return cart ? route.fulfill({ json: cart }) : route.fulfill({ status: 404, json: { code: "CART_NOT_FOUND", message: "No cart exists." } });
    }
    if (path === "/cart" && method === "POST") {
      const body = route.request().postDataJSON() as { branchId: string; fulfilmentType: string; productId: string; optionValueIds: string[]; addOnIds: string[]; messageOnCake: string | null; quantity: number };
      cart = { id: "20000000-0000-0000-0000-000000000003", branchId: body.branchId, fulfilmentType: body.fulfilmentType,
        deliveryZoneId: null, deliveryAddress: null, subtotal: 25000, notices: [], items: [{ id: "20000000-0000-0000-0000-000000000004",
          productId: body.productId, name: "Playwright Celebration Cake", slug: "__e2e__", optionValueIds: body.optionValueIds,
          addOnIds: body.addOnIds, messageOnCake: body.messageOnCake, referenceImageUrl: null, quantity: body.quantity,
          unitPrice: 25000, lineTotal: 25000 * body.quantity, isAvailable: true }] };
      return route.fulfill({ json: cart, headers: { "set-cookie": "cart_token=e2e-visitor; Path=/api/store; HttpOnly; SameSite=Lax" } });
    }
    if (path === "/cart/merge" && method === "POST") return route.fulfill({ json: cart });
    if (path === "/availability" && method === "GET") return route.fulfill({ json: { branchId, fromDate: date, throughDate: date, dates: [{ date, timeSlots: [{ id: "20000000-0000-0000-0000-000000000005", startsAt: "10:00:00", endsAt: "11:00:00", remainingOrders: 4, remainingProductionUnits: 10 }] }] } });
    if (path === "/checkout" && method === "POST") return route.fulfill({ json: { id: "20000000-0000-0000-0000-000000000006", orderNumber: "E2E-ORDER",
      status: "PendingPayment", paymentStatus: "Unpaid", branchId, fulfilmentType: "pickup", deliveryZoneId: null, requestedDate: date,
      timeSlotId: "20000000-0000-0000-0000-000000000005", subtotal: 25000, discountTotal: 0, deliveryFee: 0, taxTotal: 0,
      grandTotal: 25000, minimumDepositAmount: 5000, amountPaid: 0, balanceDue: 25000 } });
    if (path === "/payments/initiate" && method === "POST")
      { lifecycleStatus = "Confirmed"; return route.fulfill({ json: { paymentId: "20000000-0000-0000-0000-000000000007", reference: "e2e-fake-payment", provider: "fake",
        amount: 25000, currency: "NGN", status: "Pending", paymentUrl: `https://fake-gateway.test/pay?orderId=20000000-0000-0000-0000-000000000006` } });
      }
    if (path === "/me/dashboard" && method === "GET") return route.fulfill({ json: { customerName: "Playwright Customer", activeOrders: cancellationRecorded ? 0 : 1,
      upcomingOrders: 1, outstandingBalance: 0, recentOrders: [{ id: orderId, orderNumber: "E2E-ORDER", createdAtUtc: new Date().toISOString(),
        status: lifecycleStatus, statusLabel: lifecycleStatus, fulfilmentType: "pickup", branchName: "Test Pickup Branch", requestedDate: date,
        grandTotal: 25000, balanceDue: 0, paymentStatus: "Paid", itemCount: 1, availableActions: lifecycleStatus === "Confirmed" ? ["cancel"] : ["downloadInvoice"] }] } });
    if (path === "/me/orders" && method === "GET") return route.fulfill({ json: { items: [{ id: orderId, orderNumber: "E2E-ORDER", createdAtUtc: new Date().toISOString(),
      status: lifecycleStatus, statusLabel: lifecycleStatus, fulfilmentType: "pickup", branchName: "Test Pickup Branch", requestedDate: date,
      grandTotal: 25000, balanceDue: 0, paymentStatus: "Paid", itemCount: 1, availableActions: lifecycleStatus === "Confirmed" ? ["cancel"] : ["downloadInvoice"] }], page: 1, pageSize: 20, totalCount: 1, totalPages: 1 } });
    if (path === `/me/orders/${orderId}` && method === "GET") return route.fulfill({ json: { id: orderId, orderNumber: "E2E-ORDER", createdAtUtc: new Date().toISOString(),
      status: lifecycleStatus, statusLabel: lifecycleStatus, paymentStatus: "Paid", fulfilmentType: "pickup", branchName: "Test Pickup Branch", branchAddress: "1 Test Street",
      requestedDate: date, slotStartsAt: "10:00", slotEndsAt: "11:00", subtotal: 25000, discountTotal: 0, deliveryFee: 0, taxTotal: 0, grandTotal: 25000,
      amountPaid: 25000, balanceDue: 0, items: [{ id: "e2e-item", name: "Playwright Celebration Cake", quantity: 1, unitPrice: 25000, lineTotal: 25000, options: ["Chocolate"], addOns: [], attachments: [] }],
      timeline: [{ status: lifecycleStatus, label: lifecycleStatus, atUtc: new Date().toISOString() }], payments: [], availableActions: lifecycleStatus === "Confirmed" ? ["cancel"] : ["downloadInvoice"] } });
    if (path === `/me/orders/${orderId}/cancellation-quote` && method === "GET") return route.fulfill({ json: { orderId, orderNumber: "E2E-ORDER", amountPaid: 25000, refundAmount: 25000, feeAmount: 0, destination: "OriginalPaymentMethod", policy: "Full" } });
    if (path === `/me/orders/${orderId}/cancel` && method === "POST") { lifecycleStatus = "Cancelled"; cancellationRecorded = true; return route.fulfill({ json: { orderId, orderNumber: "E2E-ORDER", status: lifecycleStatus, refundAmount: 25000 } }); }
    if (path.startsWith("/me/transactions") && method === "GET") return route.fulfill({ json: { items: [transaction("payment", "payment-e2e", 25000), ...(cancellationRecorded ? [transaction("refund", "refund-e2e", 25000)] : [])], page: 1, pageSize: 20, totalCount: cancellationRecorded ? 2 : 1, totalPages: 1 } });
    if (path === `/payments/orders/${orderId}/documents` && method === "GET") return route.fulfill({ json: { invoice: null, receipts: [] } });
    if (path === "/me/wallet" && method === "GET") return route.fulfill({ json: { customerId: "e2e", balance: 0, currency: "NGN", enabled: false } });
    return route.fulfill({ status: 404, json: { code: "TEST_ROUTE_NOT_MOCKED", message: path } });
  });
  await page.route("**/api/auth/customer/session", route => route.fulfill({ json: { authenticated: false } }));
  await page.route("**/api/auth/customer/register", route => route.fulfill({ status: 200, json: { authenticated: true },
    headers: { "set-cookie": "customer_access_token=e2e-customer; Path=/; HttpOnly; SameSite=Lax" } }));
  await page.route("https://fake-gateway.test/**", async route => {
    const orderId = new URL(route.request().url()).searchParams.get("orderId") ?? "";
    await route.fulfill({ status: 200, contentType: "text/html", body: `<!doctype html><html><body style="font:16px sans-serif;padding:3rem"><h1>Fake payment provider</h1><p>Test card: 4242 4242 4242 4242</p><button id="pay">Complete fake payment</button><script>document.querySelector('#pay').addEventListener('click',()=>location.href='${baseURL}/checkout/success?orderId=${orderId}&orderNumber=E2E-ORDER')</script></body></html>` });
  });

  await page.goto("/product/__e2e__");
  await page.getByRole("button", { name: "Chocolate", exact: true }).click();
  await page.getByRole("button", { name: "Pickup", exact: true }).click();
  await expect(page.locator("input[name=branch]").first()).toBeVisible({ timeout: 15_000 });
  await page.locator("input[name=branch]").first().check();
  await page.getByRole("button", { name: /Add to cart/ }).click();
  await expect(page.getByRole("link", { name: /Cart, 1 items/ })).toBeVisible();
  await page.goto("/cart");
  await expect(page).toHaveURL(/\/cart$/);
  await page.goto("/checkout");
  await expect(page).toHaveURL(/\/checkout$/);
  await expect(page.getByRole("heading", { name: /Sign in or create an account/ })).toBeVisible();
  await page.getByRole("button", { name: "Create account", exact: true }).click();
  await page.getByLabel("Full name").fill("Playwright Customer");
  await page.getByLabel("Email").fill(`checkout-${Date.now()}@example.test`);
  await page.getByLabel("Password").fill("Playwright-Cake-2026!");
  await page.getByRole("button", { name: "Create account and continue" }).click();

  await expect(page.getByRole("button", { name: "Continue to payment" })).toBeEnabled({ timeout: 20_000 });
  await page.getByRole("button", { name: "Continue to payment" }).click();
  await expect(page.getByRole("heading", { name: "Choose how to pay" })).toBeVisible({ timeout: 20_000 });
  await page.getByRole("button", { name: /Pay .* by card/ }).click();
  await expect(page.getByRole("heading", { name: "Fake payment provider" })).toBeVisible();
  await page.getByRole("button", { name: "Complete fake payment" }).click();
  await expect(page.getByRole("heading", { name: "Thank you for your order" })).toBeVisible();
  await expect(page.getByRole("link", { name: "View in your dashboard" })).toBeVisible();
  await page.goto("/account");
  await expect(page.getByRole("heading", { name: "Welcome, Playwright Customer" })).toBeVisible();
  await expect(page.getByText("E2E-ORDER").first()).toBeVisible();
  await page.goto(`/account/orders/${orderId}`);
  await expect(page.getByText("Confirmed", { exact: true }).first()).toBeVisible();
  await page.getByRole("button", { name: "Cancel", exact: true }).click();
  await expect(page.getByRole("heading", { name: "Cancellation quote" })).toBeVisible();
  await page.getByLabel("Reason").fill("Plans changed");
  await page.getByRole("button", { name: "Confirm cancellation" }).click();
  await expect(page.getByText("Cancelled", { exact: true }).first()).toBeVisible();
  expect(cancellationRecorded).toBe(true);
  await page.goto("/account/transactions");
  await expect(page.getByText("Cancellation refund")).toBeVisible();
});
