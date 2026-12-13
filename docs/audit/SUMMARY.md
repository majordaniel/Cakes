# Regression and Phase 4b audit summary

Run date: 2026-12-09

## Phase 5 final verification attempt

The requested clean-state run began with `docker compose down -v`. The first `scripts/dev-up.ps1` attempt was blocked by an unrelated `elibrary-azurite` container holding host port 10000; that container was stopped. A retry left SQL Server, Mailpit and Azurite running, but the API image/container was not created by the Docker build/start command, and `http://localhost:5080/health` remained unreachable.

| Command or check | Result |
| --- | --- |
| docker compose down -v | Passed: CakeShop containers, network and volumes removed. |
| scripts/dev-up.ps1 | Blocked: dependency containers started, but API did not become available after the API build/start step. |
| scripts/verify-credentials.ps1 | Blocked: first login failed with unable to connect to localhost:5080; no credential result is claimed. |
| dotnet test | Not run in this clean-stack attempt because the API stack was unavailable. |
| npm test / Playwright journeys | Not run in this clean-stack attempt because the API stack was unavailable. |
| Live role, tenant-isolation, coupon and transfer checks | Not verified in this attempt. |

The Phase 5 coverage table remains explicit about pending local-stack execution. Prior passing results below are historical Phase 4b evidence and are not being reused as Phase 5 evidence.

## Phase 4b clean-state results

The clean reset and scripts/dev-up.ps1 run succeeded. SQL Server 2022 became healthy, EF migrations applied to a newly created CakeShop database, the API returned healthy, the web app started, Swagger UI and OpenAPI returned HTTP 200, and screenshots were captured for the Swagger page, master login, Super Admin dashboard, and both storefronts.

| Command or check | Result |
| --- | --- |
| scripts/verify-credentials.ps1 | Passed: 36 of 36 credential rows. |
| dotnet build -warnaserror | Passed: 0 warnings, 0 errors. |
| dotnet test | Passed: 35 unit and 180 integration tests; 0 failed, 0 skipped. |
| npm run lint | Passed. |
| npm test | Failed: 61 passed, 1 failed, 0 skipped, 62 total. The shared-customer tenant-separated orders journey exceeded 120 seconds while closing a browser context. A targeted rerun failed at the same teardown timeout. |
| Live tenant separation | Passed independently: shared customer had 26 orders on each host and the order-number sets did not overlap. |
| Storefronts and credentials | Passed live checks: 24 different catalog products per tenant, local generated images loaded, and all documented logins succeeded. |
| Master host restrictions | Passed live checks: tenant staff login on localhost was refused with HTTP 401; tenant-host /platform returned HTTP 404. |
| Master login presentation | Gap: unauthenticated localhost shows platform navigation, Phase 6 menu items and a Sign out button alongside the Super Admin form. |
| Docs/audit clear condition | Not satisfied. Phase 4b audit still has Partial, Missing and Broken findings. |

## Audit files

docs/audit/ contains only the Phase 4b report and this summary. There are no audit reports for Phases 0, 1, 2, 3, 3b or 4. Earlier aggregate regression results do not prove each phase has no gaps. See [phase-4b-local-environment-and-demo-tenants.md](./phase-4b-local-environment-and-demo-tenants.md) for per-checklist evidence and prioritised gaps.

## Deferred items

No deferrals are recorded as explicitly accepted by the user. The unfinished items listed in the Phase 4b report remain open audit findings, not accepted deferrals. Phase 5 and Phase 6 work remains outside this audit.
