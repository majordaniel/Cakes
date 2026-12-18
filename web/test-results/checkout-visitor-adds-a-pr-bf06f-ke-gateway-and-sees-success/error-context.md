# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: checkout.spec.ts >> visitor adds a product, registers inline, pays with the fake gateway, and sees success
- Location: tests\checkout.spec.ts:3:5

# Error details

```
Test timeout of 120000ms exceeded.
```

```
Error: expect(locator).toBeVisible() failed

Locator: getByText('Cancelled', { exact: true }).first()
Expected: visible
Error: element(s) not found

Call log:
  - Expect "toBeVisible" getByText('Cancelled', { exact: true }).first() with timeout 15000ms
  - waiting for getByText('Cancelled', { exact: true }).first()
  - Test timeout of 120000ms exceeded.

```

```yaml
- banner:
  - link "XYZ Cakes & Pastries home":
    - /url: /
    - img "XYZ Cakes & Pastries"
    - text: XYZ Cakes & Pastries
  - navigation "Storefront":
    - link "Shop all":
      - /url: /shop
    - link "My orders":
      - /url: /account
    - link "Cart, 1 items":
      - /url: /cart
      - text: Cart 1
    - link "Sign in":
      - /url: /login
  - text: Made to order, finished with care Pickup and local delivery available
- main:
  - link "← Back to orders":
    - /url: /account/orders
  - paragraph: Order placed 12/18/2026, 8:12:52 AM
  - heading "E2E-ORDER" [level=1]
  - text: Confirmed
  - heading "Order progress" [level=2]
  - paragraph: Updated automatically every 30 seconds while open.
  - list:
    - listitem:
      - strong: Confirmed
      - time: 12/18/2026, 8:12:52 AM
  - article:
    - heading "Pickup details" [level=2]
    - paragraph: PICKUP at Test Pickup Branch
    - paragraph: 1 Test Street
    - paragraph: Dec 25, 2026 · 10:00–11:00
  - article:
    - heading "Payment" [level=2]
    - text: Order total ₦25,000.00 Paid ₦25,000.00 Balance due ₦0.00
    - paragraph: "Payment status: Paid"
  - heading "Items" [level=2]
  - article:
    - heading "1 × Playwright Celebration Cake" [level=3]
    - paragraph: Chocolate
    - strong: ₦25,000.00
  - heading "Payment attempts" [level=2]
  - paragraph: No payment attempts yet.
  - heading "Receipts and transaction records" [level=2]
  - list:
    - listitem:
      - strong: Card payment
      - text: e2e-payment-e2e · 12/18/2026
      - button "Download receipt" [disabled]
  - heading "Available actions" [level=2]
  - paragraph: Actions shown here are based on your order's current status and store policy.
  - button "Cancel" [disabled]
  - heading "Cancellation quote" [level=3]
  - text: Paid ₦25,000.00 Refund ₦25,000.00 Fee ₦0.00
  - paragraph: "Destination: Original payment method"
  - paragraph: "Policy: Full"
  - text: Reason
  - textbox "Reason": Plans changed
  - button "Confirm cancellation" [disabled]
  - button "Keep order"
- contentinfo:
  - paragraph: XYZ Cakes & Pastries
  - paragraph: Freshly made cakes and pastries for your celebrations.
  - link "hello@xyz.test":
    - /url: mailto:hello@xyz.test
  - link "+2348000000100":
    - /url: tel:+2348000000100
  - navigation "Store information":
    - link "Shop":
      - /url: /shop
    - link "Track an order":
      - /url: /track-order
    - link "FAQs":
      - /url: /faq
    - link "Contact":
      - /url: /contact
    - link "My account":
      - /url: /account
  - navigation "Social media":
    - link "Instagram":
      - /url: https://instagram.com/demo
- alert
```

# Test source

```ts
  8   |   const date = new Date(Date.now() + 7 * 86_400_000).toISOString().slice(0, 10);
  9   |   let cart: Record<string, unknown> | null = null;
  10  |   let lifecycleStatus = "PendingPayment";
  11  |   let cancellationRecorded = false;
  12  |   const orderId = "20000000-0000-0000-0000-000000000006";
  13  |   const transaction = (type: string, id: string, amount: number) => ({ id, type, status: "Confirmed", reference: `e2e-${id}`,
  14  |     amount, currency: "NGN", atUtc: new Date().toISOString(), orderId, orderNumber: "E2E-ORDER", description: type === "refund" ? "Cancellation refund" : "Card payment" });
  15  | 
  16  |   await page.route("**/api/store/**", async route => {
  17  |     const url = new URL(route.request().url());
  18  |     const method = route.request().method();
  19  |     const path = url.pathname.replace(/^\/api\/store/, "");
  20  |     if (path === "/products/__e2e__/price-quote" && method === "POST")
  21  |       return route.fulfill({ json: { productId, branchId, basePrice: 25000, optionsTotal: 0, addOnsTotal: 0, total: 25000, productionUnits: 1 } });
  22  |     if (path === "/branches/options" && method === "GET")
  23  |       return route.fulfill({ json: [{ id: branchId, name: "Test Pickup Branch", address: "1 Test Street", phone: null, mapUrl: null, openingHours: [], nextAvailableDate: date }] });
  24  |     if (path === "/cart" && method === "GET") {
  25  |       return cart ? route.fulfill({ json: cart }) : route.fulfill({ status: 404, json: { code: "CART_NOT_FOUND", message: "No cart exists." } });
  26  |     }
  27  |     if (path === "/cart" && method === "POST") {
  28  |       const body = route.request().postDataJSON() as { branchId: string; fulfilmentType: string; productId: string; optionValueIds: string[]; addOnIds: string[]; messageOnCake: string | null; quantity: number };
  29  |       cart = { id: "20000000-0000-0000-0000-000000000003", branchId: body.branchId, fulfilmentType: body.fulfilmentType,
  30  |         deliveryZoneId: null, deliveryAddress: null, subtotal: 25000, notices: [], items: [{ id: "20000000-0000-0000-0000-000000000004",
  31  |           productId: body.productId, name: "Playwright Celebration Cake", slug: "__e2e__", optionValueIds: body.optionValueIds,
  32  |           addOnIds: body.addOnIds, messageOnCake: body.messageOnCake, referenceImageUrl: null, quantity: body.quantity,
  33  |           unitPrice: 25000, lineTotal: 25000 * body.quantity, isAvailable: true }] };
  34  |       return route.fulfill({ json: cart, headers: { "set-cookie": "cart_token=e2e-visitor; Path=/api/store; HttpOnly; SameSite=Lax" } });
  35  |     }
  36  |     if (path === "/cart/merge" && method === "POST") return route.fulfill({ json: cart });
  37  |     if (path === "/availability" && method === "GET") return route.fulfill({ json: { branchId, fromDate: date, throughDate: date, dates: [{ date, timeSlots: [{ id: "20000000-0000-0000-0000-000000000005", startsAt: "10:00:00", endsAt: "11:00:00", remainingOrders: 4, remainingProductionUnits: 10 }] }] } });
  38  |     if (path === "/checkout" && method === "POST") return route.fulfill({ json: { id: "20000000-0000-0000-0000-000000000006", orderNumber: "E2E-ORDER",
  39  |       status: "PendingPayment", paymentStatus: "Unpaid", branchId, fulfilmentType: "pickup", deliveryZoneId: null, requestedDate: date,
  40  |       timeSlotId: "20000000-0000-0000-0000-000000000005", subtotal: 25000, discountTotal: 0, deliveryFee: 0, taxTotal: 0,
  41  |       grandTotal: 25000, minimumDepositAmount: 5000, amountPaid: 0, balanceDue: 25000 } });
  42  |     if (path === "/payments/initiate" && method === "POST")
  43  |       { lifecycleStatus = "Confirmed"; return route.fulfill({ json: { paymentId: "20000000-0000-0000-0000-000000000007", reference: "e2e-fake-payment", provider: "fake",
  44  |         amount: 25000, currency: "NGN", status: "Pending", paymentUrl: `https://fake-gateway.test/pay?orderId=20000000-0000-0000-0000-000000000006` } });
  45  |       }
  46  |     if (path === "/me/dashboard" && method === "GET") return route.fulfill({ json: { customerName: "Playwright Customer", activeOrders: cancellationRecorded ? 0 : 1,
  47  |       upcomingOrders: 1, outstandingBalance: 0, recentOrders: [{ id: orderId, orderNumber: "E2E-ORDER", createdAtUtc: new Date().toISOString(),
  48  |         status: lifecycleStatus, statusLabel: lifecycleStatus, fulfilmentType: "pickup", branchName: "Test Pickup Branch", requestedDate: date,
  49  |         grandTotal: 25000, balanceDue: 0, paymentStatus: "Paid", itemCount: 1, availableActions: lifecycleStatus === "Confirmed" ? ["cancel"] : ["downloadInvoice"] }] } });
  50  |     if (path === "/me/orders" && method === "GET") return route.fulfill({ json: { items: [{ id: orderId, orderNumber: "E2E-ORDER", createdAtUtc: new Date().toISOString(),
  51  |       status: lifecycleStatus, statusLabel: lifecycleStatus, fulfilmentType: "pickup", branchName: "Test Pickup Branch", requestedDate: date,
  52  |       grandTotal: 25000, balanceDue: 0, paymentStatus: "Paid", itemCount: 1, availableActions: lifecycleStatus === "Confirmed" ? ["cancel"] : ["downloadInvoice"] }], page: 1, pageSize: 20, totalCount: 1, totalPages: 1 } });
  53  |     if (path === `/me/orders/${orderId}` && method === "GET") return route.fulfill({ json: { id: orderId, orderNumber: "E2E-ORDER", createdAtUtc: new Date().toISOString(),
  54  |       status: lifecycleStatus, statusLabel: lifecycleStatus, paymentStatus: "Paid", fulfilmentType: "pickup", branchName: "Test Pickup Branch", branchAddress: "1 Test Street",
  55  |       requestedDate: date, slotStartsAt: "10:00", slotEndsAt: "11:00", subtotal: 25000, discountTotal: 0, deliveryFee: 0, taxTotal: 0, grandTotal: 25000,
  56  |       amountPaid: 25000, balanceDue: 0, items: [{ id: "e2e-item", name: "Playwright Celebration Cake", quantity: 1, unitPrice: 25000, lineTotal: 25000, options: ["Chocolate"], addOns: [], attachments: [] }],
  57  |       timeline: [{ status: lifecycleStatus, label: lifecycleStatus, atUtc: new Date().toISOString() }], payments: [], availableActions: lifecycleStatus === "Confirmed" ? ["cancel"] : ["downloadInvoice"] } });
  58  |     if (path === `/me/orders/${orderId}/cancellation-quote` && method === "GET") return route.fulfill({ json: { orderId, orderNumber: "E2E-ORDER", amountPaid: 25000, refundAmount: 25000, feeAmount: 0, destination: "OriginalPaymentMethod", policy: "Full" } });
  59  |     if (path === `/me/orders/${orderId}/cancel` && method === "POST") { lifecycleStatus = "Cancelled"; cancellationRecorded = true; return route.fulfill({ json: { orderId, orderNumber: "E2E-ORDER", status: lifecycleStatus, refundAmount: 25000 } }); }
  60  |     if (path.startsWith("/me/transactions") && method === "GET") return route.fulfill({ json: { items: [transaction("payment", "payment-e2e", 25000), ...(cancellationRecorded ? [transaction("refund", "refund-e2e", 25000)] : [])], page: 1, pageSize: 20, totalCount: cancellationRecorded ? 2 : 1, totalPages: 1 } });
  61  |     if (path === `/payments/orders/${orderId}/documents` && method === "GET") return route.fulfill({ json: { invoice: null, receipts: [] } });
  62  |     if (path === "/me/wallet" && method === "GET") return route.fulfill({ json: { customerId: "e2e", balance: 0, currency: "NGN", enabled: false } });
  63  |     return route.fulfill({ status: 404, json: { code: "TEST_ROUTE_NOT_MOCKED", message: path } });
  64  |   });
  65  |   await page.route("**/api/auth/customer/session", route => route.fulfill({ json: { authenticated: false } }));
  66  |   await page.route("**/api/auth/customer/register", route => route.fulfill({ status: 200, json: { authenticated: true },
  67  |     headers: { "set-cookie": "customer_access_token=e2e-customer; Path=/; HttpOnly; SameSite=Lax" } }));
  68  |   await page.route("https://fake-gateway.test/**", async route => {
  69  |     const orderId = new URL(route.request().url()).searchParams.get("orderId") ?? "";
  70  |     await route.fulfill({ status: 200, contentType: "text/html", body: `<!doctype html><html><body style="font:16px sans-serif;padding:3rem"><h1>Fake payment provider</h1><p>Test card: 4242 4242 4242 4242</p><button id="pay">Complete fake payment</button><script>document.querySelector('#pay').addEventListener('click',()=>location.href='${baseURL}/checkout/success?orderId=${orderId}&orderNumber=E2E-ORDER')</script></body></html>` });
  71  |   });
  72  | 
  73  |   await page.goto("/product/__e2e__");
  74  |   await page.getByRole("button", { name: "Chocolate", exact: true }).click();
  75  |   await page.getByRole("button", { name: "Pickup", exact: true }).click();
  76  |   await expect(page.locator("input[name=branch]").first()).toBeVisible({ timeout: 15_000 });
  77  |   await page.locator("input[name=branch]").first().check();
  78  |   await page.getByRole("button", { name: /Add to cart/ }).click();
  79  |   await expect(page.getByRole("link", { name: /Cart, 1 items/ })).toBeVisible();
  80  |   await page.goto("/cart");
  81  |   await expect(page).toHaveURL(/\/cart$/);
  82  |   await page.goto("/checkout");
  83  |   await expect(page).toHaveURL(/\/checkout$/);
  84  |   await expect(page.getByRole("heading", { name: /Sign in or create an account/ })).toBeVisible();
  85  |   await page.getByRole("button", { name: "Create account", exact: true }).click();
  86  |   await page.getByLabel("Full name").fill("Playwright Customer");
  87  |   await page.getByLabel("Email").fill(`checkout-${Date.now()}@example.test`);
  88  |   await page.getByLabel("Password").fill("Playwright-Cake-2026!");
  89  |   await page.getByRole("button", { name: "Create account and continue" }).click();
  90  | 
  91  |   await expect(page.getByRole("button", { name: "Continue to payment" })).toBeEnabled({ timeout: 20_000 });
  92  |   await page.getByRole("button", { name: "Continue to payment" }).click();
  93  |   await expect(page.getByRole("heading", { name: "Choose how to pay" })).toBeVisible({ timeout: 20_000 });
  94  |   await page.getByRole("button", { name: /Pay .* by card/ }).click();
  95  |   await expect(page.getByRole("heading", { name: "Fake payment provider" })).toBeVisible();
  96  |   await page.getByRole("button", { name: "Complete fake payment" }).click();
  97  |   await expect(page.getByRole("heading", { name: "Thank you for your order" })).toBeVisible();
  98  |   await expect(page.getByRole("link", { name: "View in your dashboard" })).toBeVisible();
  99  |   await page.goto("/account");
  100 |   await expect(page.getByRole("heading", { name: "Welcome, Playwright Customer" })).toBeVisible();
  101 |   await expect(page.getByText("E2E-ORDER").first()).toBeVisible();
  102 |   await page.goto(`/account/orders/${orderId}`);
  103 |   await expect(page.getByText("Confirmed", { exact: true }).first()).toBeVisible();
  104 |   await page.getByRole("button", { name: "Cancel", exact: true }).click();
  105 |   await expect(page.getByRole("heading", { name: "Cancellation quote" })).toBeVisible();
  106 |   await page.getByLabel("Reason").fill("Plans changed");
  107 |   await page.getByRole("button", { name: "Confirm cancellation" }).click();
> 108 |   await expect(page.getByText("Cancelled", { exact: true }).first()).toBeVisible();
      |                                                                      ^ Error: expect(locator).toBeVisible() failed
  109 |   expect(cancellationRecorded).toBe(true);
  110 |   await page.goto("/account/transactions");
  111 |   await expect(page.getByText("Cancellation refund")).toBeVisible();
  112 | });
  113 | 
```