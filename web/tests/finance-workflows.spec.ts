import { expect, test } from "@playwright/test";

const branchId = "d1111111-1111-4111-8111-111111111111";
const periodId = "d2222222-2222-4222-8222-222222222222";
const api = process.env.DEMO_API_BASE_URL ?? "http://127.0.0.1:5080";
const internalKey = process.env.INTERNAL_API_KEY ?? "CakeShop_Local_Internal_Api_Key_2026_ChangeMe!";

test("owner reviews tax by branch and closes then reopens a period with an audit reason", async ({ page, baseURL, request }) => {
  const login = await request.post(`${api}/api/v1/auth/staff/login`, { headers: { "X-Tenant-Host": "xyz.localhost", "X-Internal-Api-Key": internalKey }, data: { email: "owner@xyz.test", password: "Test@12345!" } });
  expect(login.status()).toBe(200);
  const session = await login.json() as { accessToken: string; refreshToken: string };
  const url = baseURL ?? "http://127.0.0.1:3000";
  await page.context().addCookies([
    { name: "staff_access_token", value: session.accessToken, url, httpOnly: true, sameSite: "Lax" },
    { name: "staff_refresh_token", value: session.refreshToken, url, httpOnly: true, sameSite: "Lax" },
  ]);
  let periods: { id: string; startDate: string; endDate: string; isLocked: boolean; closedByUserId: string; closedAtUtc: string; reopenedByUserId?: string; reopenedAtUtc?: string; reopenReason?: string }[] = [];
  await page.route("**/api/auth/admin/**", async route => {
    const request = route.request(); const path = new URL(request.url()).pathname; const json = (body: unknown, status = 200) => route.fulfill({ status, json: body });
    if (path.endsWith("/branches")) return json({ items: [{ id: branchId, name: "Central" }], page: 1, pageSize: 100, total: 1, totalPages: 1 });
    if (path.endsWith("/reports/finance/tax")) return json({ from: "2026-11-01", to: "2026-11-16", taxEnabled: true, configuredRate: 0.075, pricesIncludeTax: true, taxCollected: 7500, currency: "NGN", branches: [{ branchId, taxCollected: 7500, currency: "NGN" }] });
    if (path.endsWith("/finance-periods") && request.method() === "GET") return json(periods);
    if (path.endsWith("/finance-periods/close") && request.method() === "POST") { periods = [{ id: periodId, startDate: "2026-11-01", endDate: "2026-11-15", isLocked: true, closedByUserId: "finance-user", closedAtUtc: new Date().toISOString() }]; return json(periods[0]); }
    if (path.endsWith(`/finance-periods/${periodId}/reopen`) && request.method() === "POST") { const body = request.postDataJSON() as { reason: string }; periods = [{ ...periods[0], isLocked: false, reopenedByUserId: "owner-user", reopenedAtUtc: new Date().toISOString(), reopenReason: body.reason }]; return json(periods[0]); }
    return json({ message: `Unmocked ${request.method()} ${path}` }, 404);
  });

  await page.goto("/admin/tax");
  await expect(page.getByRole("heading", { name: "Tax summary", exact: true })).toBeVisible();
  await expect(page.getByText(/7,500\.00/).first()).toBeVisible();
  await expect(page.getByRole("cell", { name: "Central" })).toBeVisible();

  await page.goto("/admin/periods");
  await page.getByRole("button", { name: "Close and lock period" }).click();
  await expect(page.getByText("Locked", { exact: true })).toBeVisible();
  page.once("dialog", dialog => dialog.accept("Approved correction after review"));
  await page.getByRole("button", { name: "Reopen" }).click();
  await expect(page.getByText("Approved correction after review")).toBeVisible();
  await expect(page.getByText("Open", { exact: true })).toBeVisible();
});
