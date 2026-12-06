import type { FullConfig } from "@playwright/test";

export default async function globalSetup(config: FullConfig) {
  const baseURL = process.env.PLAYWRIGHT_BASE_URL ?? config.projects[0]?.use.baseURL ?? "http://127.0.0.1:3000";
  const routes = [
    "/",
    "/shop",
    "/category/playwright-warmup",
    "/api/store/assets/uploads/tenants/e5b702758d074416824ee08fa04990fe/theme/logo.svg",
  ];

  await Promise.all(routes.map(async (route) => {
    try {
      await fetch(new URL(route, baseURL), {
        headers: {
          "x-forwarded-host": "xyz.localhost",
        },
        signal: AbortSignal.timeout(20_000),
      });
    } catch {
      // Route compilation is the goal; warm-up requests may fail when their data is absent.
    }
  }));
}
