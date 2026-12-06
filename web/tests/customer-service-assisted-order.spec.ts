import { expect, test } from "@playwright/test";

const password = "Test@12345!";
const branchId = "8a111111-1111-4111-8111-111111111111";
const productId = "8a222222-2222-4222-8222-222222222222";
const slotId = "8a333333-3333-4333-8333-333333333333";

for (const host of ["xyz.localhost", "abc.localhost"]) {
  test(`${host} Customer Service creates an assisted order from the staff form`, async ({ page }) => {
    test.setTimeout(90_000);
    await page.context().setExtraHTTPHeaders({ "x-forwarded-host": host });
    await page.goto(`http://${host}:3000/admin/login`);
    await page.getByLabel("Work email").fill(`cs@${host.startsWith("xyz") ? "xyz" : "abc"}.test`);
    await page.getByLabel("Password").fill(password);
    await page.getByRole("button", { name: "Sign in" }).click();
    await expect(page).toHaveURL(/\/admin$/, { timeout: 30_000 });

    const requestedDate = new Date(Date.now() + 3 * 24 * 60 * 60 * 1000).toISOString().slice(0, 10);
    let submitted: Record<string, unknown> | null = null;
    await page.route("**/api/auth/admin/**", async route => {
      const request = route.request();
      const path = new URL(request.url()).pathname;
      const json = (body: unknown, status = 200) => route.fulfill({ status, json: body });
      if (path.endsWith("/v1/admin/branches")) return json({ items: [{ id: branchId, name: `${host} Central`, isActive: true, acceptsPickup: true, acceptsDelivery: true }], page: 1, pageSize: 100, total: 1, totalPages: 1 });
      if (path.endsWith("/v1/admin/products")) return json({ items: [{ id: productId, name: "Celebration cake", slug: "celebration-cake", basePrice: 25000, isActive: true, allowCustomMessage: true, maxMessageLength: 80, images: [], categoryIds: [] }], page: 1, pageSize: 100, total: 1, totalPages: 1 });
      if (path.endsWith("/v1/admin/delivery-zones")) return json({ items: [], page: 1, pageSize: 100, total: 0, totalPages: 0 });
      if (path.endsWith(`/v1/admin/products/${productId}/option-groups`)) return json([]);
      if (path.endsWith(`/v1/admin/products/${productId}/add-ons`)) return json([]);
      if (path.endsWith("/v1/admin/orders/assisted") && request.method() === "POST") {
        submitted = request.postDataJSON() as Record<string, unknown>;
        return json({ order: { id: "8a444444-4444-4444-8444-444444444444", orderNumber: "ASSISTED-0001" }, paymentUrl: null }, 201);
      }
      return json({ message: `Unexpected request: ${request.method()} ${path}` }, 404);
    });
    await page.route("**/api/store/availability**", route => route.fulfill({ json: { branchId, productIds: [productId], dates: [{ date: requestedDate, available: true, timeSlots: [{ id: slotId, startsAt: "10:00", endsAt: "11:00", remainingProductionUnits: 6 }] }] } }));

    await page.goto(`http://${host}:3000/admin/orders/new`);
    await expect(page.getByRole("heading", { name: "Assisted order entry" })).toBeVisible();
    await page.getByLabel("Customer name").fill("Walk-in test customer");
    await page.getByRole("textbox", { name: "Phone" }).fill("+2348012345678");
    await page.getByLabel("Product").selectOption(productId);
    await page.getByLabel("Requested date").fill(requestedDate);
    await expect(page.getByRole("option", { name: /10:00.*11:00/ })).toBeAttached({ timeout: 15_000 });
    await page.getByLabel("Available slot").selectOption(slotId);
    await page.getByRole("button", { name: "Create order" }).click();

    await expect(page.getByText("ASSISTED-0001 is ready.")).toBeVisible();
    expect(submitted).not.toBeNull();
    expect(submitted).toMatchObject({
      branchId,
      channel: "Phone",
      customer: { name: "Walk-in test customer", phone: "+2348012345678" },
      requestedDate,
      timeSlotId: slotId,
      items: [{ productId, quantity: 1 }],
    });
  });
}
