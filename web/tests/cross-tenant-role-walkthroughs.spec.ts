import { expect, test, type Browser } from "@playwright/test";

const api = process.env.DEMO_API_BASE_URL ?? "http://127.0.0.1:5080";
const password = "Test@12345!";
const internalKey = process.env.INTERNAL_API_KEY ?? "CakeShop_Local_Internal_Api_Key_2026_ChangeMe!";
const tenantHeaders = (host: string, token: string) => ({
  Authorization: "Bearer " + token,
  "X-Tenant-Host": host,
  "X-Internal-Api-Key": internalKey,
});

async function loginStaff(browser: Browser, host: string, email: string) {
  const origin = `http://${host}:3000`;
  const context = await browser.newContext({ baseURL: origin, extraHTTPHeaders: { "x-forwarded-host": host } });
  const page = await context.newPage();
  await page.goto("/admin/login");
  await page.getByLabel("Work email").fill(email);
  await page.getByLabel("Password").fill(password);
  await page.getByRole("button", { name: "Sign in" }).click();
  await expect(page).toHaveURL(/\/admin$/, { timeout: 30_000 });
  const token = (await context.cookies()).find(cookie => cookie.name === "staff_access_token")?.value;
  expect(token).toBeTruthy();
  return { context, token: token! };
}

async function loginCustomer(browser: Browser, host: string, email: string) {
  const origin = `http://${host}:3000`;
  const context = await browser.newContext({ baseURL: origin, extraHTTPHeaders: { "x-forwarded-host": host } });
  const page = await context.newPage();
  await page.goto("/login");
  await page.getByLabel("Email or phone").fill(email);
  await page.getByLabel("Password").fill(password);
  const login = page.waitForResponse(response => response.url().includes("/api/auth/customer/login") && response.request().method() === "POST", { timeout: 20_000 });
  await page.getByRole("button", { name: "Sign in" }).click({ timeout: 15_000 });
  const loginResponse = await login;
  expect(loginResponse.ok()).toBe(true);
  await expect.poll(async () => (await context.cookies()).some(cookie => cookie.name === "customer_access_token")).toBe(true);
  await expect(page).toHaveURL(/\/account$/, { timeout: 30_000 });
  const token = (await context.cookies()).find(cookie => cookie.name === "customer_access_token")?.value;
  expect(token).toBeTruthy();
  return { context, token: token! };
}

test("XYZ staff token reads XYZ orders and is rejected on ABC", async ({ browser, request }) => {
  const { context, token } = await loginStaff(browser, "xyz.localhost", "cs@xyz.test");
  const allowed = await request.get(api + "/api/v1/admin/orders?page=1&pageSize=20", {
    headers: tenantHeaders("xyz.localhost", token),
  });
  expect(allowed.status()).toBe(200);
  const denied = await request.get(api + "/api/v1/admin/orders?page=1&pageSize=20", {
    headers: tenantHeaders("abc.localhost", token),
  });
  expect(denied.status()).toBe(403);
  await context.close();
});

test("XYZ customer token cannot read ABC customer orders", async ({ browser, request }) => {
  const { context, token } = await loginCustomer(browser, "xyz.localhost", "customer1@xyz.test");
  const allowed = await request.get(api + "/api/v1/store/me/orders?page=1&pageSize=20", {
    headers: tenantHeaders("xyz.localhost", token),
  });
  expect(allowed.status()).toBe(200);
  const denied = await request.get(api + "/api/v1/store/me/orders?page=1&pageSize=20", {
    headers: tenantHeaders("abc.localhost", token),
  });
  expect(denied.status()).toBe(403);
  await context.close();
});

test("shared customer's order lists remain tenant-specific", async ({ browser, request }) => {
  const xyz = await loginCustomer(browser, "xyz.localhost", "shared.customer@example.test");
  const abc = await loginCustomer(browser, "abc.localhost", "shared.customer@example.test");
  const [xyzResponse, abcResponse] = await Promise.all([
    request.get(api + "/api/v1/store/me/orders?page=1&pageSize=100", { headers: tenantHeaders("xyz.localhost", xyz.token) }),
    request.get(api + "/api/v1/store/me/orders?page=1&pageSize=100", { headers: tenantHeaders("abc.localhost", abc.token) }),
  ]);
  expect(xyzResponse.status()).toBe(200);
  expect(abcResponse.status()).toBe(200);
  const [xyzOrders, abcOrders] = await Promise.all([xyzResponse.json(), abcResponse.json()]) as [
    { items: { orderNumber: string }[] }, { items: { orderNumber: string }[] }
  ];
  const xyzNumbers = new Set(xyzOrders.items.map(order => order.orderNumber));
  const abcNumbers = new Set(abcOrders.items.map(order => order.orderNumber));
  expect(xyzNumbers.size).toBeGreaterThan(0);
  expect(abcNumbers.size).toBeGreaterThan(0);
  expect([...xyzNumbers].some(number => abcNumbers.has(number))).toBe(false);
  await xyz.context.close();
  await abc.context.close();
});
