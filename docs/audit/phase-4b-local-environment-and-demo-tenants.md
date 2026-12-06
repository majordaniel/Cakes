# Phase 4b audit — Local Environment, Master Tenant & Demo Tenants

Audit date: 2026-11-28  
Scope: the full checklist in [phase-4b-local-environment-and-demo-tenants.md](../phases/phase-4b-local-environment-and-demo-tenants.md), including its A5/A5b/A10, API, frontend, user-story, nonfunctional and Definition of Done requirements. Audit only: no application code was changed.

## Summary

**Phase 4b is Partial, with a failed required frontend test gate.** A clean Compose reset and the real dev-up script started SQL Server, applied EF migrations to a fresh database, started the API and web app, and produced a healthy API and working Swagger. The required settings, configuration guide, credentials and startup scripts exist. All 36 documented logins passed. Both tenant storefronts rendered their own themed 24-product catalogs with local generated assets, and the live platform dashboard displayed tenant and database status.

The full browser run was not clean: 61 of 62 tests passed. The shared-customer isolation test failed twice at its 120-second timeout while closing browser contexts. Its data assertions were reached in the targeted rerun, and an independent live API check found 26 XYZ orders and 26 ABC orders for the shared customer with no order-number overlap. The automated gate is still recorded as failed. The browser coverage register inaccurately says all 62 tests passed. The unauthenticated localhost login also renders the platform navigation, Phase 6 menu and a Sign out button alongside the login form, despite the requirement that the root landing page show the login only.

## Verified run results

| Check | Result and evidence |
| --- | --- |
| Clean Compose startup | Passed. Ran docker compose down -v and scripts/dev-up.ps1. SQL Server 2022 service db became healthy; the recreated CakeShop database accepted the EF migrations; API, Mailpit and Azurite started. |
| API and Swagger | Passed. API /health returned HTTP 200; /swagger and /swagger/v1/swagger.json returned HTTP 200. Swagger UI loaded 279 operations in the browser. |
| Web hosts | Master localhost and tenant XYZ/ABC home pages each returned HTTP 200. XYZ and ABC rendered their own business name, theme and product names. |
| Seeded catalog | Live API returned 24 products for each tenant. XYZ and ABC sample products differed. Storefront browser run confirmed category and price filtering; seed tests assert six categories, three branches, local image files and distinct catalogs. |
| Demo seed order coverage | Live XYZ admin API returned 55 orders across 13 statuses and both delivery and pickup. This confirms extensive seeded state, but the audit did not verify every requested supporting record and every status/fulfilment combination from SQL; see Partial below. |
| Credentials | scripts/verify-credentials.ps1 passed 36 of 36 rows in TESTCREDENTIALS.md: two master users and 17 accounts on each demo tenant. |
| Master staff boundary | XYZ owner login attempted on localhost was refused with HTTP 401. The platform dashboard API and web /platform route requested on xyz.localhost returned HTTP 404. |
| Shared customer isolation | Direct live API login and orders query passed: 26 order numbers on each tenant, zero shared order numbers. The targeted Playwright journey reached its data assertions but failed at context teardown. |
| Screenshots | Captured and visually inspected Swagger, master login, Super Admin dashboard, XYZ storefront and ABC storefront in docs/screenshots/. Tenant storefront screenshots show tenant-specific colors, branding and generated cake images. |
| Dotnet build -warnaserror | Passed: 0 warnings, 0 errors. |
| Dotnet test | Passed: 35 unit tests and 180 integration tests; 0 failed, 0 skipped. |
| npm run lint | Passed with exit code 0 and no diagnostics. |
| npm test | **Failed:** 61 passed, 1 failed, 0 skipped, 62 total. The shared-customer order-list test exceeded 120 seconds while closing a browser context. A targeted rerun failed at the same 120-second limit during teardown. |
| Git/merge checklist item | Missing. The current branch is main and git log reports that the branch has no commits. No commit or merge evidence exists. |

## Requirement checklist

Status definitions: Done requires a passing test or verified run. Partial means some behavior is evidenced but the complete requirement is not. Missing means no implementation/evidence was found. Broken means an observed failure contradicts the requirement.

| Phase checklist item | Status | Evidence |
| --- | --- | --- |
| 1. Docker Compose SQL Server 2022, service db, port 1433, named persistence, health check, CakeShop DB; API connects; fresh migrations apply | **Done** | docker-compose.yml plus the clean docker compose down -v and scripts/dev-up.ps1 run. SQL health was healthy and the fresh migration output created CakeShop and applied the migration chain. |
| 2. Visible base and Development settings, required values, development-only values, .env.example and configuration guide | **Partial** | src/CakeShop.Api/appsettings.json and appsettings.Development.json contain all 13 required settings sections; the inspected Development values include Swagger/fake gateway enabled, seeding enabled and ResetOnStart false. CONFIGURATION.md documents the keys. An exhaustive comparison of every configuration read/fallback in code against these files was not completed, so the no-hidden-defaults rule is not marked Done. |
| 3. Master and tenant hosts, host normalization, master-only platform routing, host-only cookies, CORS and forwarding | **Done** | Live hosts resolved and returned correct pages. Tenant /platform and platform API requests on XYZ returned 404; tenant staff login on master returned 401. Passing tests include tenant host normalization in DemoTenantSeederTests, platform host routing and host-only cookie checks in web/tests/host-routing.spec.ts. |
| 4. Master-host login-only landing, authenticated dashboard, tenant/domain operations and Phase 6 labels | **Partial** | Super Admin login and the live dashboard worked; dashboard showed 2 active tenants, 0 suspended and database Connected. Master tenant lifecycle Playwright test created a tenant, loaded its storefront and soft-deleted it. Phase 6 labels are present. However, the unauthenticated root showed platform navigation, Phase 6 links and Sign out alongside the login form (docs/screenshots/master-login.png); this violates the login-only landing requirement. Domain list/attach/verify was not separately verified end to end. |
| 5. Separate XYZ and ABC storefronts with their own categories, all products, price/category filters and branding | **Done** | Live API returned 24 items for each tenant with different names. web/tests/demo-storefronts.spec.ts passed and checks tenant-specific names, filters and products. screenshots show each storefront after generated images loaded. |
| 6. Development-only idempotent seed, required branch/catalog/option data, all order states and supporting finance/customer records, locally generated assets | **Partial** | Passing tests DemoTenantSeederTests.SeedsMasterAndTwoDemoTenantsWithNormalizedDomainsIdempotently and DemoCatalogsAreCompleteDifferentAndSeederRefusesProduction verify idempotency, Production refusal, 3 branches, 6 categories, 24 products per tenant, distinct catalogs, three option groups, add-ons, branch overrides, local files, and category/price filters. Live API verified 55 orders in 13 statuses and both fulfilment types. The full list of required supporting records (including every requested review, issue, cancellation, wallet, refund, notification, expense and cash-up fixture) was not independently checked from the fresh SQL database. |
| 7. All role users, TESTCREDENTIALS.md and verify-credentials | **Done** | Credential verifier passed all 36 entries. The document has host, role, email, password, landing page and notes for master, XYZ and ABC. |
| 8. Per-role walkthroughs, permission-aware menus, primary stories, tenant checks and honest coverage register | **Partial** | All 36 seeded-role Playwright walkthroughs passed their login, landing, permission-menu and primary-module route checks. Focused journeys passed assisted order, staff handoff, finance, master tenant creation, and two cross-tenant authorization checks. The full run failed one shared-customer journey in teardown; live API data separation independently passed. The role walkthroughs navigate to a primary module but do not perform a primary action for each role. docs/USER_STORY_COVERAGE.md has story rows but falsely reports 62/62 Playwright tests passing and overstates broad story coverage. |
| 9. dev-up startup, browser pages and five required screenshots | **Done** | Clean startup succeeded. Browser visits returned 200 for master login, XYZ and ABC storefronts; Swagger UI loaded. Screenshots are saved in docs/screenshots/. The master login screenshot also documents the extra unauthenticated platform shell noted above. |
| 10. README, AGENTS, PHASES, configuration, credentials and coverage documentation | **Partial** | README.md, AGENTS.md, docs/PHASES.md, docs/CONFIGURATION.md and TESTCREDENTIALS.md contain local environment guidance and current URLs. docs/USER_STORY_COVERAGE.md is stale relative to the real 61/62 browser result, so documentation is not fully accurate. |
| Phase checklist: branch/commit/merge evidence | **Missing** | git branch --show-current returned main; git log -1 reports no commits on this branch. |
| Mandatory A5 tenant isolation and query filter test | **Done** | dotnet test passed. TenantIsolationTests.EveryTenantEntityHasAGlobalQueryFilter and cross-tenant read/write, stamping and host/claim mismatch tests are present and passed in the suite. |
| Mandatory A5b customer identity, ownership and hub isolation tests | **Done** | dotnet test passed. CustomerIdentityTests covers token tenant binding, authenticated-account memberships, SSO replay/expiry/binding, verified linking and the non-tenant allow-list. Customer ownership tests passed. |
| Definition of Done build/test gates | **Broken** | Build, .NET tests and lint passed, but npm test returned failure (61/62). One failing required browser test means the full phase gate is not clean. |

## Architecture rules

- **No DbContext in API controllers:** the source scan of src/CakeShop.Api/Controllers for DbContext or AppDbContext returned no matches.
- **Tenant filters:** AppDbContext applies tenant filters; EveryTenantEntityHasAGlobalQueryFilter passed in the .NET integration suite.
- **Customer identity:** service/controller patterns derive tenant and customer identity from the authenticated session. Customer identity and ownership tests passed; the independent live shared-customer API query confirmed separate orders.
- **DTO-only API surface:** controller inspection showed request/response DTOs in the touched endpoints, but no general automated architecture test was identified; recorded as a verification limitation.
- **Development-only seeding:** Program.cs rejects Seeding:Enabled outside Development. DemoTenantSeederTests also verifies idempotency and refusal in Production.

## Prioritised gaps

1. **P1 — Fix the master login presentation.** An unauthenticated GET of localhost:3000 currently renders platform navigation, Phase 6 labels and Sign out next to Super Admin sign-in. Capture a test asserting those authenticated shell controls are absent.
2. **P1 — Stabilize the shared-customer Playwright case.** It repeatedly reaches the data assertions but times out during browser-context teardown. Fix the test/runtime cleanup, then run the full suite until it exits 0; keep the live API order-separation check as supplementary evidence.
3. **P1 — Correct the coverage record.** Update docs/USER_STORY_COVERAGE.md to report the actual 61-pass/1-fail run and map each story only to evidence that exercises it.
4. **P2 — Complete the master domains walkthrough.** Exercise domain listing, attach and verification against the live API/UI, including permission behavior.
5. **P2 — Verify every requested fresh-seed scenario.** Check the required status/fulfilment combinations and review, issue, cancellation, refund, expense, cash-up, ledger, notification and store-credit fixtures against the new database.
6. **P2 — Exercise a primary action for each Phase 0–4 role.** Existing role walkthroughs prove login, landing, menus and module access; they do not each perform their role's primary action.
7. **P2 — Satisfy the repository handoff checkbox.** The current main branch has no commits; there is no evidence of a phase branch or merge.

## Audit file inventory

docs/audit/ currently contains this Phase 4b report and SUMMARY.md only. The summary records that earlier phase audit files do not exist; aggregate regression results do not certify Phases 0–4. The requested condition that every audit file ends with no Missing, Partial or Broken findings is not satisfied: this report contains unresolved Partial, Missing and Broken items, and no audit reports exist for Phases 0, 1, 2, 3, 3b or 4.

