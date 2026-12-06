import { defineConfig, devices } from "@playwright/test";

const baseURL = process.env.PLAYWRIGHT_BASE_URL ?? "http://127.0.0.1:3000";
const developmentInternalApiKey = process.env.INTERNAL_API_KEY ??
  "CakeShop_Local_Internal_Api_Key_2026_ChangeMe!";
process.env.INTERNAL_API_KEY ??= developmentInternalApiKey;

export default defineConfig({
  testDir: "./tests",
  globalSetup: "./tests/global-setup.ts",
  fullyParallel: false,
  workers: 1,
  retries: process.env.CI ? 1 : 0,
  timeout: 120_000,
  expect: { timeout: 15_000 },
  reporter: "list",
  use: {
    baseURL,
    ...devices["Desktop Chrome"],
    extraHTTPHeaders: { "x-forwarded-host": process.env.E2E_TENANT_HOST ?? "xyz.localhost" },
    trace: "retain-on-failure",
  },
  webServer: {
    command: "npm run dev -- --hostname 127.0.0.1",
    url: baseURL,
    reuseExistingServer: !process.env.CI,
    timeout: 300_000,
    env: { INTERNAL_API_KEY: developmentInternalApiKey },
  },
});
