import { readFileSync } from "node:fs";
import { expect, test, type Page } from "@playwright/test";

type Credential = { host: string; type: string; role: string; email: string; password: string; landing: string };
const credentials = readFileSync("../TESTCREDENTIALS.md", "utf8")
  .split(/\r?\n/)
  .filter(line => line.startsWith("| \x60"))
  .map(line => {
    const cells = line.split("|").slice(1, -1).map(cell => cell.trim().replace(/^\x60|\x60$/g, ""));
    return { host: cells[0], type: cells[1], role: cells[2], email: cells[3], password: cells[4], landing: cells[5] };
  }) as Credential[];

const adminMenu: { label: string; permission?: string; any?: string[] }[] = [
  { label: "Overview", permission: "orders.view" }, { label: "Orders", permission: "orders.view" },
  { label: "Assisted Order Entry", permission: "orders.create" }, { label: "Payments", permission: "payments.view" },
  { label: "Refunds", any: ["refunds.request", "refunds.approve"] },
  { label: "Expenses", any: ["expenses.view", "expenses.manage", "expenses.approve", "finance.view", "finance.view-branch"] },
  { label: "Cash-up", any: ["cash-ups.view", "cash-ups.close", "cash-ups.approve", "finance.view", "finance.view-branch"] },
  { label: "Ledger", any: ["ledger.view", "finance.view", "finance.view-branch"] },
  { label: "Reconciliation", any: ["reconciliation.view", "reconciliation.manage", "finance.view"] },
  { label: "Tax summary", any: ["finance.reports", "finance.view", "finance.view-branch"] },
  { label: "Outstanding balances", any: ["finance.reports", "finance.view", "finance.view-branch"] },
  { label: "Period close", any: ["finance.period.close", "finance.period.reopen", "finance.view"] },
  { label: "Reports", any: ["reports.view", "reports.view-branch", "reports.view-limited", "reports.view-production", "reports.view-delivery", "reports.view-stock", "reports.view-marketing", "finance.reports"] },
  { label: "Customer requests", permission: "orders.manage" },
  { label: "Production", any: ["production.view", "production.manage", "production.update-own"] },
  { label: "Collection", any: ["collection.view", "collection.manage", "collection.sign-out"] },
  { label: "Logistics", any: ["delivery.view", "delivery.manage"] },
  { label: "My Rider Route", permission: "delivery.update-own" }, { label: "Branches", permission: "branches.manage" },
  { label: "Categories", permission: "catalog.manage" }, { label: "Products", permission: "catalog.view" },
  { label: "Coupons", permission: "promotions.manage" }, { label: "Storefront content", permission: "cms.manage" },
  { label: "Inventory", any: ["inventory.view", "inventory.manage"] },
  { label: "Customers", permission: "customers.view" }, { label: "Customer care", permission: "customers.view" },
  { label: "Reviews", permission: "reviews.view" },
  { label: "Notifications", any: ["notifications.view", "notifications.manage", "notifications.preferences"] },
  { label: "Team & roles", permission: "staff.manage" },
  { label: "Settings", permission: "tenant.settings.view" },
];
const expectedMenuByRole: Record<string, string[]> = {
  "Business Owner": adminMenu.map(item => item.label),
  "Finance Manager": ["Overview", "Orders", "Payments", "Refunds", "Expenses", "Cash-up", "Ledger", "Reconciliation", "Tax summary", "Outstanding balances", "Period close", "Reports", "Products", "Inventory", "Customers", "Customer care", "Notifications"],
  "Branch Manager 1 (branch 1)": ["Overview", "Orders", "Assisted Order Entry", "Payments", "Refunds", "Expenses", "Cash-up", "Ledger", "Tax summary", "Outstanding balances", "Reports", "Customer requests", "Production", "Collection", "Logistics", "Products", "Customers", "Team & roles"],
  "Branch Manager 2 (branch 2)": ["Overview", "Orders", "Assisted Order Entry", "Payments", "Refunds", "Expenses", "Cash-up", "Ledger", "Tax summary", "Outstanding balances", "Reports", "Customer requests", "Production", "Collection", "Logistics", "Products", "Customers", "Team & roles"],
  "Customer Service": ["Overview", "Orders", "Assisted Order Entry", "Payments", "Refunds", "Reports", "Customer requests", "Production", "Collection", "Logistics", "Products", "Customers"],
  "Production Manager": ["Overview", "Orders", "Reports", "Production", "Collection", "Products"],
  Baker: ["Production", "Products"], Decorator: ["Production", "Products"],
  "Collection Officer": ["Overview", "Orders", "Production", "Collection", "Logistics", "Products"],
  "Logistics Officer": ["Overview", "Orders", "Reports", "Collection", "Logistics", "Products", "Customers"],
  "Rider 1": ["My Rider Route"], "Rider 2": ["My Rider Route"],
  "Store Keeper": ["Reports", "Production", "Products", "Inventory"], Marketing: ["Reports", "Categories", "Products", "Coupons", "Storefront content", "Reviews", "Notifications", "Settings"],
};

async function signIn(page: Page, row: Credential) {
  await page.context().setExtraHTTPHeaders({ "x-forwarded-host": row.host });
  const origin = `http://${row.host}:3000`;
  if (row.type === "customer") {
    await page.goto(`${origin}/login`, { waitUntil: "domcontentloaded" });
    await page.getByLabel("Email or phone").fill(row.email);
    await page.getByLabel("Password").fill(row.password);
    const login = page.waitForResponse(response => response.url().includes("/api/auth/customer/login") && response.request().method() === "POST", { timeout: 20_000 });
    await page.getByRole("button", { name: "Sign in" }).click({ timeout: 15_000 });
    const loginResponse = await login;
    expect(loginResponse.ok()).toBe(true);
    await expect.poll(async () => (await page.context().cookies()).some(cookie => cookie.name === "customer_access_token")).toBe(true);
    await expect(page).toHaveURL(/\/account(?:$|\?)/, { timeout: 30_000 });
    await expect(page.getByRole("heading", { name: /Welcome,/ })).toBeVisible({ timeout: 45_000 });
    return;
  }
  const master = row.host === "localhost";
  await page.goto(master ? `${origin}/` : `${origin}/admin/login`, { waitUntil: "domcontentloaded" });
  await expect(page.getByRole("heading", { name: master ? "Super Admin sign in" : "Staff sign in" })).toBeVisible();
  await page.getByLabel("Work email").fill(row.email);
  await page.getByLabel("Password").fill(row.password);
  await page.getByRole("button", { name: "Sign in" }).click();
  await expect(page).toHaveURL(master ? /\/platform$/ : /\/admin$/, { timeout: 90_000 });
}

test.describe("seeded role walkthroughs", () => {
  test.setTimeout(15 * 60_000);
  for (const row of credentials) {
    test(row.host + " · " + row.role + " · " + row.email, async ({ page }) => {
      await signIn(page, row);
      if (row.type === "customer") {
        await expect(page.getByRole("heading", { name: /Welcome,/ })).toBeVisible({ timeout: 45_000 });
        await expect(page.getByRole("link", { name: "View all orders" })).toBeVisible();
        await page.getByRole("button", { name: /My account/i }).click();
        await expect(page.getByRole("navigation", { name: "Customer menu" }).getByRole("button", { name: "Sign out" })).toBeVisible();
        return;
      }
      if (row.host === "localhost") {
        await expect(page.getByRole("button", { name: "Sign out" })).toBeVisible();
        const nav = page.getByRole("navigation", { name: "Platform navigation" });
        await expect(nav.getByRole("link", { name: "Dashboard" })).toBeVisible();
        await expect(nav.getByRole("link", { name: "Tenants" })).toBeVisible();
        await expect(nav.getByRole("link", { name: "Domains" })).toBeVisible();
        await expect(page.getByText("Coming in Phase 6").first()).toBeVisible();
        if (row.role === "Platform Support") await expect(page.getByRole("button", { name: "Create tenant" })).toHaveCount(0);
        return;
      }
      await expect(page.getByRole("button", { name: "Sign out" })).toBeVisible();
      const session = await page.evaluate(async () => fetch("/api/auth/admin/session").then(response => response.json() as Promise<{ permissions: string[] }>));
      const nav = page.getByRole("navigation", { name: "Admin navigation" });
      const actual = (await nav.getByRole("link").allTextContents()).map(label => label.trim());
      const expected = expectedMenuByRole[row.role];
      expect(expected, "A6 menu definition for " + row.role).toBeDefined();
      const calculated = adminMenu.filter(item => item.permission
        ? session.permissions.includes(item.permission)
        : item.any!.some(permission => session.permissions.includes(permission))).map(item => item.label);
      expect(actual).toEqual(calculated);
      expect(actual).toEqual(expected);
      await expect(page.getByRole("main").getByRole("heading", { name: /dashboard|workspace/i }).first()).toBeVisible();
      const primaryPath: Record<string, string> = {
        "Business Owner": "/admin/reports", "Finance Manager": "/admin/refunds",
        "Branch Manager 1 (branch 1)": "/admin/orders", "Branch Manager 2 (branch 2)": "/admin/orders",
        "Customer Service": "/admin/orders/new", "Production Manager": "/admin/production",
        Baker: "/admin/production", Decorator: "/admin/production", "Collection Officer": "/admin/collection",
        "Logistics Officer": "/admin/logistics", "Rider 1": "/admin/rider", "Rider 2": "/admin/rider",
        "Store Keeper": "/admin/inventory/ingredients", Marketing: "/admin/cms",
      };
      if (primaryPath[row.role]) {
        await page.goto(`http://${row.host}:3000${primaryPath[row.role]}`);
        await expect(page.getByRole("heading").first()).toBeVisible();
        await expect(page.getByRole("alert").filter({ hasText: /\S/ })).toHaveCount(0);
      }
    });
  }
});

test("unauthenticated entry screens do not show sign out", async ({ page }) => {
  await page.goto("http://localhost:3000/", { waitUntil: "domcontentloaded" });
  await expect(page.getByRole("button", { name: "Sign out" })).toHaveCount(0);

  await page.goto("http://xyz.localhost:3000/admin/login", { waitUntil: "domcontentloaded" });
  await expect(page.getByRole("button", { name: "Sign out" })).toHaveCount(0);

  await page.goto("http://xyz.localhost:3000/login", { waitUntil: "domcontentloaded" });
  await expect(page.getByRole("button", { name: "Sign out" })).toHaveCount(0);
});
