# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: inventory-workflows.spec.ts >> inventory reports offer valuation, usage, wastage and reorder views
- Location: tests\inventory-workflows.spec.ts:110:5

# Error details

```
Error: expect(locator).toBeVisible() failed

Locator: getByText('Cake flour')
Expected: visible
Timeout: 15000ms
Error: element(s) not found

Call log:
  - Expect "toBeVisible" getByText('Cake flour') with timeout 15000ms
  - waiting for getByText('Cake flour')

```

```yaml
- complementary:
  - link "C CakeShop Workspace":
    - /url: /admin
  - navigation "Admin navigation":
    - link "Overview":
      - /url: /admin
    - link "Orders":
      - /url: /admin/orders
    - link "Assisted Order Entry":
      - /url: /admin/orders/new
    - link "Payments":
      - /url: /admin/payments
    - link "Refunds":
      - /url: /admin/refunds
    - link "Expenses":
      - /url: /admin/expenses
    - link "Cash-up":
      - /url: /admin/cash-ups
    - link "Ledger":
      - /url: /admin/ledger
    - link "Reconciliation":
      - /url: /admin/reconciliation
    - link "Tax summary":
      - /url: /admin/tax
    - link "Outstanding balances":
      - /url: /admin/outstanding
    - link "Period close":
      - /url: /admin/periods
    - link "Reports":
      - /url: /admin/reports
    - link "Customer requests":
      - /url: /admin/order-requests
    - link "Production":
      - /url: /admin/production
    - link "Collection":
      - /url: /admin/collection
    - link "Logistics":
      - /url: /admin/logistics
    - link "My Rider Route":
      - /url: /admin/rider
    - link "Branches":
      - /url: /admin/branches
    - link "Categories":
      - /url: /admin/categories
    - link "Products":
      - /url: /admin/products
    - link "Coupons":
      - /url: /admin/coupons
    - link "Storefront content":
      - /url: /admin/cms
    - link "Inventory":
      - /url: /admin/inventory
    - link "Customers":
      - /url: /admin/customers
    - link "Customer care":
      - /url: /admin/customer-care
    - link "Reviews":
      - /url: /admin/reviews
    - link "Notifications":
      - /url: /admin/notifications
    - link "Team & roles":
      - /url: /admin/users
    - link "Settings":
      - /url: /admin/settings
  - paragraph: Your workspace is tailored to your role and assigned permissions.
- banner:
  - text: Business workspace
  - link "View shop":
    - /url: /
- main:
  - paragraph: Stock control
  - heading "Inventory reports" [level=1]
  - paragraph: Maintain branch stock, record every movement and keep production supplied.
  - navigation "Inventory sections":
    - link "Ingredients":
      - /url: /admin/inventory
    - link "Stock by branch":
      - /url: /admin/inventory/stock
    - link "Suppliers":
      - /url: /admin/inventory/suppliers
    - link "Purchase orders":
      - /url: /admin/inventory/purchase-orders
    - link "Stock transfers":
      - /url: /admin/inventory/transfers
    - link "Wastage":
      - /url: /admin/inventory/wastage
    - link "Stock counts":
      - /url: /admin/inventory/counts
    - link "Recipes & costs":
      - /url: /admin/inventory/recipes
    - link "Low-stock alerts":
      - /url: /admin/inventory/alerts
    - link "Inventory reports":
      - /url: /admin/inventory/reports
  - heading "Inventory reports" [level=2]
  - paragraph: Review stock valuation, production usage, wastage and reorder needs.
  - button "Export CSV"
  - button "Export XLSX"
  - button "Export PDF"
  - text: Report
  - combobox "Report":
    - option "Select report"
    - option "Stock valuation" [selected]
    - option "Production usage"
    - option "Wastage"
    - option "Reorder list"
  - text: From
  - textbox "From": 2026-11-30
  - text: To
  - textbox "To": 2026-12-15
  - text: Branch
  - combobox "Branch":
    - option "Select branch" [selected]
  - status: Loading…
  - paragraph: Report branch access and date filters are enforced by the API.
```

# Test source

```ts
  16  |   });
  17  |   expect(response.status(), "Store Keeper seed login should succeed").toBe(200);
  18  |   const session = await response.json() as { accessToken: string; refreshToken: string };
  19  |   const url = baseURL ?? "http://127.0.0.1:3000";
  20  |   await page.context().addCookies([
  21  |     { name: "staff_access_token", value: session.accessToken, url, httpOnly: true, sameSite: "Lax" },
  22  |     { name: "staff_refresh_token", value: session.refreshToken, url, httpOnly: true, sameSite: "Lax" },
  23  |   ]);
  24  | }
  25  | 
  26  | async function mockInventoryApi(page: Page) {
  27  |   let orders: { id: string; branchId: string; supplierId: string; number: string; status: string; orderedDate: string; lines: { id: string; ingredientId: string; quantityOrdered: number; quantityReceived: number; unitCost: number }[] }[] = [];
  28  |   let transfers: { id: string; fromBranchId: string; toBranchId: string; status: string; createdAtUtc: string; discrepancyNote: string | null; lines: { id: string; ingredientId: string; quantitySent: number; quantityReceived: number | null }[] }[] = [];
  29  |   await page.route("**/api/auth/admin/**", async route => {
  30  |     const req = route.request(); const path = new URL(req.url()).pathname; const method = req.method();
  31  |     const json = (data: unknown, status = 200) => route.fulfill({ status, json: data });
  32  |     if (path.endsWith("/session")) return json({ permissions: ["inventory.view", "inventory.manage", "reports.view-stock"] });
  33  |     if (path.includes("/v1/admin/branches")) return json({ items: [{ id: branchA, name: "Central" }, { id: branchB, name: "East" }], page: 1, pageSize: 100, total: 2, totalPages: 1 });
  34  |     if (path.endsWith("/inventory/ingredients")) return json([{ id: ingredientId, name: "Cake flour", unit: "kg", reorderLevel: 5, costPerUnit: 850, currency: "NGN", isActive: true }]);
  35  |     if (path.endsWith("/inventory/suppliers")) return json([{ id: supplierId, name: "Flour Mill", contactName: "Ada", email: "orders@example.test", phone: "08000000000", address: "Lagos", isActive: true }]);
  36  |     if (path.endsWith("/inventory/stock/low")) return json([]);
  37  |     if (path.endsWith("/inventory/stock")) return json([{ branchId: branchA, ingredientId, ingredientName: "Cake flour", unit: "kg", quantity: 20, reorderLevel: 5, costValue: 17000 }]);
  38  |     if (path.endsWith("/inventory/movements")) return json([]);
  39  |     if (path.endsWith("/inventory/purchase-orders") && method === "GET") return json(orders);
  40  |     if (path.endsWith("/inventory/purchase-orders") && method === "POST") {
  41  |       const body = req.postDataJSON() as { branchId: string; supplierId: string; lines: { ingredientId: string; quantity: number; unitCost: number }[] };
  42  |       const item = { id: orderId, branchId: body.branchId, supplierId: body.supplierId, number: "PO-TEST-001", status: "Ordered", orderedDate: "2026-11-29", lines: body.lines.map((line, i) => ({ id: `line-${i}`, ingredientId: line.ingredientId, quantityOrdered: line.quantity, quantityReceived: 0, unitCost: line.unitCost })) };
  43  |       orders = [item, ...orders]; return json(item, 201);
  44  |     }
  45  |     if (path.endsWith(`/inventory/purchase-orders/${orderId}/receive`)) {
  46  |       const received = req.postDataJSON() as { lines: { lineId: string; quantity: number }[] };
  47  |       orders = orders.map(x => x.id === orderId ? { ...x, status: x.lines.every(l => l.quantityReceived + (received.lines.find(r => r.lineId === l.id)?.quantity ?? 0) >= l.quantityOrdered) ? "Received" : "PartiallyReceived", lines: x.lines.map(l => ({ ...l, quantityReceived: l.quantityReceived + (received.lines.find(r => r.lineId === l.id)?.quantity ?? 0) })) } : x);
  48  |       return json(orders[0]);
  49  |     }
  50  |     if (path.endsWith("/inventory/transfers") && method === "GET") return json(transfers);
  51  |     if (path.endsWith("/inventory/transfers") && method === "POST") {
  52  |       const body = req.postDataJSON() as { fromBranchId: string; toBranchId: string; lines: { ingredientId: string; quantity: number }[] };
  53  |       const item = { id: transferId, fromBranchId: body.fromBranchId, toBranchId: body.toBranchId, status: "Draft", createdAtUtc: new Date().toISOString(), discrepancyNote: null, lines: body.lines.map((line, i) => ({ id: `transfer-line-${i}`, ingredientId: line.ingredientId, quantitySent: line.quantity, quantityReceived: null })) };
  54  |       transfers = [item, ...transfers]; return json(item);
  55  |     }
  56  |     if (path.endsWith(`/inventory/transfers/${transferId}/send`)) { transfers = transfers.map(x => ({ ...x, status: "InTransit" })); return json(transfers[0]); }
  57  |     if (path.endsWith(`/inventory/transfers/${transferId}/receive`)) {
  58  |       const body = req.postDataJSON() as { lines: { lineId: string; quantityReceived: number }[]; discrepancyNote: string };
  59  |       transfers = transfers.map(x => ({ ...x, status: "Discrepancy", discrepancyNote: body.discrepancyNote, lines: x.lines.map(l => ({ ...l, quantityReceived: body.lines.find(r => r.lineId === l.id)?.quantityReceived ?? null })) })); return json(transfers[0]);
  60  |     }
  61  |     if (path.endsWith("/inventory/wastage") || path.endsWith("/inventory/counts") || path.endsWith("/inventory/recipes") || path.endsWith("/inventory/product-costs")) return json([]);
  62  |     if (path.endsWith("/products")) return json({ items: [], page: 1, pageSize: 100, total: 0, totalPages: 0 });
  63  |     return json({ message: `Unmocked ${method} ${path}` }, 404);
  64  |   });
  65  | }
  66  | 
  67  | test("Store Keeper creates and receives a partial-capable purchase order", async ({ page, baseURL }) => {
  68  |   await signIn(page, baseURL);
  69  |   await mockInventoryApi(page);
  70  |   await page.goto("/admin/inventory/purchase-orders");
  71  |   await expect(page.locator("h1", { hasText: "Purchase orders" })).toBeVisible();
  72  |   await page.getByRole("button", { name: "Create purchase order" }).click();
  73  |   await page.getByLabel("Supplier").selectOption(supplierId);
  74  |   await page.getByLabel("Ingredient").selectOption(ingredientId);
  75  |   await page.getByLabel("Quantity").fill("8");
  76  |   await page.getByLabel("Unit cost").fill("900");
  77  |   await page.getByRole("button", { name: "Save changes" }).click();
  78  |   await expect(page.getByText("Purchase order sent to the supplier.")).toBeVisible();
  79  |   await expect(page.getByText("PO-TEST-001")).toBeVisible();
  80  |   await page.getByRole("button", { name: "Receive" }).click();
  81  |   await page.getByLabel("Received now").fill("5");
  82  |   await page.getByRole("button", { name: "Record receipt" }).click();
  83  |   await expect(page.getByText("Purchase order receipt recorded.")).toBeVisible();
  84  |   await expect(page.getByText("PartiallyReceived")).toBeVisible();
  85  | });
  86  | 
  87  | test("Store Keeper confirms both ends of a stock transfer and records a discrepancy", async ({ page, baseURL }) => {
  88  |   await signIn(page, baseURL);
  89  |   await mockInventoryApi(page);
  90  |   await page.goto("/admin/inventory/transfers");
  91  |   await expect(page.locator("h1", { hasText: "Stock transfers" })).toBeVisible();
  92  |   await page.getByRole("button", { name: "Prepare transfer" }).click();
  93  |   await page.getByLabel("From branch").selectOption(branchA);
  94  |   await page.getByLabel("To branch").selectOption(branchB);
  95  |   await page.getByLabel("Ingredient").selectOption(ingredientId);
  96  |   await page.getByLabel("Quantity").fill("6");
  97  |   await page.getByRole("button", { name: "Save changes" }).click();
  98  |   await expect(page.getByText("Transfer prepared for sender confirmation.")).toBeVisible();
  99  |   await page.getByRole("button", { name: "Confirm sent" }).click();
  100 |   await expect(page.getByText("InTransit")).toBeVisible();
  101 |   await page.getByRole("button", { name: "Confirm received" }).click();
  102 |   await page.getByLabel(/Cake flour sent/).fill("5");
  103 |   await page.getByLabel("Discrepancy note (required when quantities differ)").fill("One kilogram missing on arrival");
  104 |   await page.getByRole("button", { name: "Confirm receipt" }).click();
  105 |   await expect(page.getByText("Receiving confirmation recorded.")).toBeVisible();
  106 |   await expect(page.getByRole("cell", { name: "Discrepancy", exact: true })).toBeVisible();
  107 |   await expect(page.getByText("One kilogram missing on arrival")).toBeVisible();
  108 | });
  109 | 
  110 | test("inventory reports offer valuation, usage, wastage and reorder views", async ({ page, baseURL }) => {
  111 |   await signIn(page, baseURL, "owner@xyz.test");
  112 |   await mockInventoryApi(page);
  113 |   await page.route("**/api/auth/admin/v1/admin/reports/inventory**", route => route.fulfill({ json: { reportType: "inventory", from: "2026-11-01", to: "2026-11-29", summary: { value: 17000, count: 20, average: 17000 }, items: [{ key: ingredientId, label: "Cake flour", value: 17000, count: 20, detail: "kg" }], page: 1, pageSize: 100, totalCount: 1 } }));
  114 |   await page.goto("/admin/inventory/reports");
  115 |   await expect(page.locator("h1", { hasText: "Inventory reports" })).toBeVisible();
> 116 |   await expect(page.getByText("Cake flour")).toBeVisible();
      |                                              ^ Error: expect(locator).toBeVisible() failed
  117 |   const report = page.getByLabel("Report");
  118 |   for (const metric of ["valuation", "usage", "wastage", "reorder-list"]) {
  119 |     await report.selectOption(metric);
  120 |     await expect(page.getByText("Cake flour")).toBeVisible();
  121 |   }
  122 |   await expect(page.getByRole("button", { name: "Export CSV" })).toBeVisible();
  123 |   await expect(page.getByRole("button", { name: "Export XLSX" })).toBeVisible();
  124 |   await expect(page.getByRole("button", { name: "Export PDF" })).toBeVisible();
  125 | });
  126 | 
  127 | test("INV-01/INV-04/INV-05: Store Keeper reviews ingredients, recipes, counts, wastage and low-stock alerts", async ({ page, baseURL }) => {
  128 |   await signIn(page, baseURL);
  129 |   await mockInventoryApi(page);
  130 |   for (const [section, heading] of [["ingredients", "Ingredients"], ["recipes", "Recipes"], ["wastage", "Wastage"], ["counts", "Stock counts and adjustments"], ["alerts", "Low-stock alerts"]] as const) {
  131 |     await page.goto(`/admin/inventory/${section}`);
  132 |     await expect(page.getByText(heading, { exact: false }).first()).toBeVisible();
  133 |   }
  134 | });
  135 | 
```