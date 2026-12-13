import { expect, test, type Page } from "@playwright/test";

const api = process.env.DEMO_API_BASE_URL ?? "http://127.0.0.1:5080";
const internalKey = process.env.INTERNAL_API_KEY ?? "CakeShop_Local_Internal_Api_Key_2026_ChangeMe!";
const branchA = "d1111111-1111-4111-8111-111111111111";
const branchB = "d2222222-2222-4222-8222-222222222222";
const ingredientId = "d3333333-3333-4333-8333-333333333333";
const supplierId = "d4444444-4444-4444-8444-444444444444";
const orderId = "d5555555-5555-4555-8555-555555555555";
const transferId = "d6666666-6666-4666-8666-666666666666";

async function signIn(page: Page, baseURL: string | undefined, email = "storekeeper@xyz.test") {
  const response = await page.request.post(`${api}/api/v1/auth/staff/login`, {
    headers: { "X-Tenant-Host": "xyz.localhost", "X-Internal-Api-Key": internalKey },
    data: { email, password: "Test@12345!" },
  });
  expect(response.status(), "Store Keeper seed login should succeed").toBe(200);
  const session = await response.json() as { accessToken: string; refreshToken: string };
  const url = baseURL ?? "http://127.0.0.1:3000";
  await page.context().addCookies([
    { name: "staff_access_token", value: session.accessToken, url, httpOnly: true, sameSite: "Lax" },
    { name: "staff_refresh_token", value: session.refreshToken, url, httpOnly: true, sameSite: "Lax" },
  ]);
}

async function mockInventoryApi(page: Page) {
  let orders: { id: string; branchId: string; supplierId: string; number: string; status: string; orderedDate: string; lines: { id: string; ingredientId: string; quantityOrdered: number; quantityReceived: number; unitCost: number }[] }[] = [];
  let transfers: { id: string; fromBranchId: string; toBranchId: string; status: string; createdAtUtc: string; discrepancyNote: string | null; lines: { id: string; ingredientId: string; quantitySent: number; quantityReceived: number | null }[] }[] = [];
  await page.route("**/api/auth/admin/**", async route => {
    const req = route.request(); const path = new URL(req.url()).pathname; const method = req.method();
    const json = (data: unknown, status = 200) => route.fulfill({ status, json: data });
    if (path.endsWith("/session")) return json({ permissions: ["inventory.view", "inventory.manage", "reports.view-stock"] });
    if (path.includes("/v1/admin/branches")) return json({ items: [{ id: branchA, name: "Central" }, { id: branchB, name: "East" }], page: 1, pageSize: 100, total: 2, totalPages: 1 });
    if (path.endsWith("/inventory/ingredients")) return json([{ id: ingredientId, name: "Cake flour", unit: "kg", reorderLevel: 5, costPerUnit: 850, currency: "NGN", isActive: true }]);
    if (path.endsWith("/inventory/suppliers")) return json([{ id: supplierId, name: "Flour Mill", contactName: "Ada", email: "orders@example.test", phone: "08000000000", address: "Lagos", isActive: true }]);
    if (path.endsWith("/inventory/stock/low")) return json([]);
    if (path.endsWith("/inventory/stock")) return json([{ branchId: branchA, ingredientId, ingredientName: "Cake flour", unit: "kg", quantity: 20, reorderLevel: 5, costValue: 17000 }]);
    if (path.endsWith("/inventory/movements")) return json([]);
    if (path.endsWith("/inventory/purchase-orders") && method === "GET") return json(orders);
    if (path.endsWith("/inventory/purchase-orders") && method === "POST") {
      const body = req.postDataJSON() as { branchId: string; supplierId: string; lines: { ingredientId: string; quantity: number; unitCost: number }[] };
      const item = { id: orderId, branchId: body.branchId, supplierId: body.supplierId, number: "PO-TEST-001", status: "Ordered", orderedDate: "2026-11-29", lines: body.lines.map((line, i) => ({ id: `line-${i}`, ingredientId: line.ingredientId, quantityOrdered: line.quantity, quantityReceived: 0, unitCost: line.unitCost })) };
      orders = [item, ...orders]; return json(item, 201);
    }
    if (path.endsWith(`/inventory/purchase-orders/${orderId}/receive`)) {
      const received = req.postDataJSON() as { lines: { lineId: string; quantity: number }[] };
      orders = orders.map(x => x.id === orderId ? { ...x, status: x.lines.every(l => l.quantityReceived + (received.lines.find(r => r.lineId === l.id)?.quantity ?? 0) >= l.quantityOrdered) ? "Received" : "PartiallyReceived", lines: x.lines.map(l => ({ ...l, quantityReceived: l.quantityReceived + (received.lines.find(r => r.lineId === l.id)?.quantity ?? 0) })) } : x);
      return json(orders[0]);
    }
    if (path.endsWith("/inventory/transfers") && method === "GET") return json(transfers);
    if (path.endsWith("/inventory/transfers") && method === "POST") {
      const body = req.postDataJSON() as { fromBranchId: string; toBranchId: string; lines: { ingredientId: string; quantity: number }[] };
      const item = { id: transferId, fromBranchId: body.fromBranchId, toBranchId: body.toBranchId, status: "Draft", createdAtUtc: new Date().toISOString(), discrepancyNote: null, lines: body.lines.map((line, i) => ({ id: `transfer-line-${i}`, ingredientId: line.ingredientId, quantitySent: line.quantity, quantityReceived: null })) };
      transfers = [item, ...transfers]; return json(item);
    }
    if (path.endsWith(`/inventory/transfers/${transferId}/send`)) { transfers = transfers.map(x => ({ ...x, status: "InTransit" })); return json(transfers[0]); }
    if (path.endsWith(`/inventory/transfers/${transferId}/receive`)) {
      const body = req.postDataJSON() as { lines: { lineId: string; quantityReceived: number }[]; discrepancyNote: string };
      transfers = transfers.map(x => ({ ...x, status: "Discrepancy", discrepancyNote: body.discrepancyNote, lines: x.lines.map(l => ({ ...l, quantityReceived: body.lines.find(r => r.lineId === l.id)?.quantityReceived ?? null })) })); return json(transfers[0]);
    }
    if (path.endsWith("/inventory/wastage") || path.endsWith("/inventory/counts") || path.endsWith("/inventory/recipes") || path.endsWith("/inventory/product-costs")) return json([]);
    if (path.endsWith("/products")) return json({ items: [], page: 1, pageSize: 100, total: 0, totalPages: 0 });
    return json({ message: `Unmocked ${method} ${path}` }, 404);
  });
}

test("Store Keeper creates and receives a partial-capable purchase order", async ({ page, baseURL }) => {
  await signIn(page, baseURL);
  await mockInventoryApi(page);
  await page.goto("/admin/inventory/purchase-orders");
  await expect(page.locator("h1", { hasText: "Purchase orders" })).toBeVisible();
  await page.getByRole("button", { name: "Create purchase order" }).click();
  await page.getByLabel("Supplier").selectOption(supplierId);
  await page.getByLabel("Ingredient").selectOption(ingredientId);
  await page.getByLabel("Quantity").fill("8");
  await page.getByLabel("Unit cost").fill("900");
  await page.getByRole("button", { name: "Save changes" }).click();
  await expect(page.getByText("Purchase order sent to the supplier.")).toBeVisible();
  await expect(page.getByText("PO-TEST-001")).toBeVisible();
  await page.getByRole("button", { name: "Receive" }).click();
  await page.getByLabel("Received now").fill("5");
  await page.getByRole("button", { name: "Record receipt" }).click();
  await expect(page.getByText("Purchase order receipt recorded.")).toBeVisible();
  await expect(page.getByText("PartiallyReceived")).toBeVisible();
});

test("Store Keeper confirms both ends of a stock transfer and records a discrepancy", async ({ page, baseURL }) => {
  await signIn(page, baseURL);
  await mockInventoryApi(page);
  await page.goto("/admin/inventory/transfers");
  await expect(page.locator("h1", { hasText: "Stock transfers" })).toBeVisible();
  await page.getByRole("button", { name: "Prepare transfer" }).click();
  await page.getByLabel("From branch").selectOption(branchA);
  await page.getByLabel("To branch").selectOption(branchB);
  await page.getByLabel("Ingredient").selectOption(ingredientId);
  await page.getByLabel("Quantity").fill("6");
  await page.getByRole("button", { name: "Save changes" }).click();
  await expect(page.getByText("Transfer prepared for sender confirmation.")).toBeVisible();
  await page.getByRole("button", { name: "Confirm sent" }).click();
  await expect(page.getByText("InTransit")).toBeVisible();
  await page.getByRole("button", { name: "Confirm received" }).click();
  await page.getByLabel(/Cake flour sent/).fill("5");
  await page.getByLabel("Discrepancy note (required when quantities differ)").fill("One kilogram missing on arrival");
  await page.getByRole("button", { name: "Confirm receipt" }).click();
  await expect(page.getByText("Receiving confirmation recorded.")).toBeVisible();
  await expect(page.getByRole("cell", { name: "Discrepancy", exact: true })).toBeVisible();
  await expect(page.getByText("One kilogram missing on arrival")).toBeVisible();
});

test("inventory reports offer valuation, usage, wastage and reorder views", async ({ page, baseURL }) => {
  await signIn(page, baseURL, "owner@xyz.test");
  await mockInventoryApi(page);
  await page.route("**/api/auth/admin/v1/admin/reports/inventory**", route => route.fulfill({ json: { reportType: "inventory", from: "2026-11-01", to: "2026-11-29", summary: { value: 17000, count: 20, average: 17000 }, items: [{ key: ingredientId, label: "Cake flour", value: 17000, count: 20, detail: "kg" }], page: 1, pageSize: 100, totalCount: 1 } }));
  await page.goto("/admin/inventory/reports");
  await expect(page.locator("h1", { hasText: "Inventory reports" })).toBeVisible();
  await expect(page.getByText("Cake flour")).toBeVisible();
  const report = page.getByLabel("Report");
  for (const metric of ["valuation", "usage", "wastage", "reorder-list"]) {
    await report.selectOption(metric);
    await expect(page.getByText("Cake flour")).toBeVisible();
  }
  await expect(page.getByRole("button", { name: "Export CSV" })).toBeVisible();
  await expect(page.getByRole("button", { name: "Export XLSX" })).toBeVisible();
  await expect(page.getByRole("button", { name: "Export PDF" })).toBeVisible();
});

test("INV-01/INV-04/INV-05: Store Keeper reviews ingredients, recipes, counts, wastage and low-stock alerts", async ({ page, baseURL }) => {
  await signIn(page, baseURL);
  await mockInventoryApi(page);
  for (const [section, heading] of [["ingredients", "Ingredients"], ["recipes", "Recipes"], ["wastage", "Wastage"], ["counts", "Stock counts and adjustments"], ["alerts", "Low-stock alerts"]] as const) {
    await page.goto(`/admin/inventory/${section}`);
    await expect(page.getByText(heading, { exact: false }).first()).toBeVisible();
  }
});
