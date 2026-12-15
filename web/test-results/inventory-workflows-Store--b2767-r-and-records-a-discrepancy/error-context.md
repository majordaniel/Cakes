# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: inventory-workflows.spec.ts >> Store Keeper confirms both ends of a stock transfer and records a discrepancy
- Location: tests\inventory-workflows.spec.ts:87:5

# Error details

```
Test timeout of 120000ms exceeded.
```

```
Error: locator.selectOption: Test timeout of 120000ms exceeded.
Call log:
  - waiting for getByLabel('From branch')

```

# Page snapshot

```yaml
- generic [ref=e2]:
  - complementary [ref=e3]:
    - link "C CakeShop Workspace" [ref=e5] [cursor=pointer]:
      - /url: /admin
      - generic [ref=e6]: C
      - generic [ref=e7]: CakeShop Workspace
    - navigation "Admin navigation" [ref=e8]:
      - link "Reports" [ref=e9] [cursor=pointer]:
        - /url: /admin/reports
      - link "Production" [ref=e10] [cursor=pointer]:
        - /url: /admin/production
      - link "Products" [ref=e11] [cursor=pointer]:
        - /url: /admin/products
      - link "Inventory" [ref=e12] [cursor=pointer]:
        - /url: /admin/inventory
      - link "Notifications" [ref=e13] [cursor=pointer]:
        - /url: /admin/notifications
    - paragraph [ref=e14]: Your workspace is tailored to your role and assigned permissions.
  - generic [ref=e15]:
    - banner [ref=e16]:
      - generic [ref=e17]: Business workspace
      - link "View shop" [ref=e18] [cursor=pointer]:
        - /url: /
    - main [ref=e19]:
      - generic [ref=e20]:
        - generic [ref=e21]:
          - generic [ref=e22]:
            - paragraph [ref=e23]: Stock control
            - heading "Stock transfers" [level=1] [ref=e24]
            - paragraph [ref=e25]: Maintain branch stock, record every movement and keep production supplied.
          - generic [ref=e26]:
            - text: Branch
            - combobox "Branch" [ref=e27]:
              - option "All branches" [selected]
        - navigation "Inventory sections" [ref=e28]:
          - link "Ingredients" [ref=e29] [cursor=pointer]:
            - /url: /admin/inventory
          - link "Stock by branch" [ref=e30] [cursor=pointer]:
            - /url: /admin/inventory/stock
          - link "Suppliers" [ref=e31] [cursor=pointer]:
            - /url: /admin/inventory/suppliers
          - link "Purchase orders" [ref=e32] [cursor=pointer]:
            - /url: /admin/inventory/purchase-orders
          - link "Stock transfers" [ref=e33] [cursor=pointer]:
            - /url: /admin/inventory/transfers
          - link "Wastage" [ref=e34] [cursor=pointer]:
            - /url: /admin/inventory/wastage
          - link "Stock counts" [ref=e35] [cursor=pointer]:
            - /url: /admin/inventory/counts
          - link "Recipes & costs" [ref=e36] [cursor=pointer]:
            - /url: /admin/inventory/recipes
          - link "Low-stock alerts" [ref=e37] [cursor=pointer]:
            - /url: /admin/inventory/alerts
          - link "Inventory reports" [ref=e38] [cursor=pointer]:
            - /url: /admin/inventory/reports
        - generic [ref=e40]:
          - generic [ref=e41]:
            - generic [ref=e42]:
              - heading "Stock transfers" [level=2] [ref=e43]
              - paragraph [ref=e44]: The sending branch confirms dispatch; the receiving branch confirms quantities and records discrepancies.
            - button "Prepare transfer" [active] [ref=e45]
          - status [ref=e46]: Loading…
```

# Test source

```ts
  1   | import { expect, test, type Page } from "@playwright/test";
  2   | 
  3   | const api = process.env.DEMO_API_BASE_URL ?? "http://127.0.0.1:5080";
  4   | const internalKey = process.env.INTERNAL_API_KEY ?? "CakeShop_Local_Internal_Api_Key_2026_ChangeMe!";
  5   | const branchA = "d1111111-1111-4111-8111-111111111111";
  6   | const branchB = "d2222222-2222-4222-8222-222222222222";
  7   | const ingredientId = "d3333333-3333-4333-8333-333333333333";
  8   | const supplierId = "d4444444-4444-4444-8444-444444444444";
  9   | const orderId = "d5555555-5555-4555-8555-555555555555";
  10  | const transferId = "d6666666-6666-4666-8666-666666666666";
  11  | 
  12  | async function signIn(page: Page, baseURL: string | undefined, email = "storekeeper@xyz.test") {
  13  |   const response = await page.request.post(`${api}/api/v1/auth/staff/login`, {
  14  |     headers: { "X-Tenant-Host": "xyz.localhost", "X-Internal-Api-Key": internalKey },
  15  |     data: { email, password: "Test@12345!" },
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
> 93  |   await page.getByLabel("From branch").selectOption(branchA);
      |                                        ^ Error: locator.selectOption: Test timeout of 120000ms exceeded.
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
  116 |   await expect(page.getByText("Cake flour")).toBeVisible();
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