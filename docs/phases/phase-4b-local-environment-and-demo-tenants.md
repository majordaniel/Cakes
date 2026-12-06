# Phase 4b — Local Environment, Master Tenant & Demo Tenants

## Read first
- `AGENTS.md`
- `TESTCREDENTIALS.md` (if it already exists; if it exists under another letter case, e.g. `testcredentials.md`, update that file instead of creating a duplicate)
- `docs/spec/00-context.md` (A5, A5b, A6, A9, **A10 master tenant and local environment**)
- `docs/spec/01-database.md`
- `docs/spec/02-api.md` (C3, C4)
- `docs/spec/03-frontend.md` (D1, D2, D4)
- `docs/spec/05-user-stories.md`
- `docs/spec/06-nonfunctional.md`
- `docs/spec/07-definition-of-done.md`

## Where this phase fits
Runs **after Phase 4 (finance and reports) and before Phase 5 and Phase 6**.
- Already built: Phases 0 to 4 (foundation and tenancy, catalog and storefront, cart/checkout/payments, orders/production/collection/logistics, customer portal, finance and reports).
- Not built yet: Phase 5 (inventory, promotions, reviews and CMS, SMS and WhatsApp notifications) and Phase 6 (full platform console, hardening, deployment).
- This phase covers only what exists. Stories and data that belong to Phase 5 or Phase 6 are recorded as "Not yet built", and those phases extend the seed, credentials and coverage files when they are built.

## Goal
One short set of commands gives a developer a working local system:
- SQL Server running in Docker, the API (with the Swagger page) and the web app all running and connected.
- Three hosts: **`localhost`** (master tenant, Super Admin console), **`xyz.localhost`** and **`abc.localhost`** (two demo tenants with their own storefronts).
- Test users for **every role** in each tenant, plus realistic test data, so each role can log in to its modules and carry out the functionality in its user stories.

The domains are written `xyz.localhost` and `abc.localhost` (the request said "locahost"; this is read as a typo for `localhost`). Modern Chrome, Edge and Firefox resolve `*.localhost` to 127.0.0.1 automatically. If a browser or OS does not, add `127.0.0.1 xyz.localhost abc.localhost` to the hosts file.

## Scope

### 1. Local database on Docker
- Docker Compose service `db` using `mcr.microsoft.com/mssql/server:2022-latest`, port `1433`, a named volume for persistence, a healthcheck, and the SA password read from `.env` (a dev default is in `.env.example`). Database name `CakeShop`.
- The API connects to it. Two connection modes: API run on the host uses `Server=localhost,1433`; API run inside Compose uses `Server=db,1433`.
- Apply EF Core migrations automatically in Development at startup, and also provide `scripts/db-update` (`.sh` and `.ps1`) for running them manually.
- Hangfire uses the same server (its own schema).

### 2. `appsettings.json` with every value visible
Update `appsettings.json` and `appsettings.Development.json` so that **every setting and its dev value is visible** (no hidden defaults in code). Include at least:

| Section | Keys (dev values) |
|---|---|
| `ConnectionStrings` | `DefaultConnection` (host mode), `DockerConnection` (compose mode), `HangfireConnection` |
| `Jwt` | `Issuer`, `Audience`, `SigningKey` (dev only, 32+ chars), `AccessTokenMinutes`, `RefreshTokenDays` |
| `Tenancy` | `MasterDomain` = `localhost`, `DevDomainSuffix` = `.localhost`, `InternalApiKey` (dev only), `HostCacheSeconds` |
| `Cors` | allowed origins patterns for `http://localhost:3000`, `http://*.localhost:3000` |
| `Urls` | API `http://localhost:5080`, web `http://localhost:3000` |
| `Swagger` | `Enabled` = true in Development |
| `FileStorage` | `Provider` = Local, `LocalPath`, `PublicBaseUrl` |
| `Payments` | `UseFakeGateway` = true, Paystack and Flutterwave keys as placeholders |
| `Email` | SMTP host `localhost`, port `1025` (Mailpit), from address |
| `Hangfire` | `DashboardEnabled`, `WorkerCount` |
| `Serilog` | minimum levels and sinks |
| `Seeding` | `Enabled` = true in Development, `ResetOnStart` = false, `TestPassword` |
| `Features` | defaults for wallet, SMS, WhatsApp, guest checkout |

Rules: dev values only, no real secrets. Real secrets go through user-secrets, environment variables or a vault. `appsettings.json` for non-Development environments holds placeholders. `.env.example` mirrors the Docker values. Add `docs/CONFIGURATION.md` explaining every key.

### 3. Master tenant and sub-domain tenants
- Host matching ignores the port and is case-insensitive. `TenantDomains` rows: `localhost` → Master tenant, `xyz.localhost` → tenant XYZ, `abc.localhost` → tenant ABC.
- The **master tenant** (`IsMaster = true`) owns the platform console. The **Super Admin** role (and Platform Support) belong to it and manage tenants, domains, plans and feature flags. Only the master host can reach `/platform/**`; tenant hosts return 403 or 404 for those routes.
- Session cookies are host-only (no `Domain` attribute) so sessions on `localhost`, `xyz.localhost` and `abc.localhost` never share.
- CORS and the Next.js middleware accept `localhost` and `*.localhost` on the dev port; the Next.js server forwards `X-Tenant-Host` to the API.
- The two tenants look visibly different: **XYZ Cakes & Pastries** and **ABC Bakery & Confectionery**, each with its own logo, colours and catalog.

### 4. Master tenant UI (`http://localhost:3000`)
- The landing page is a **Super Admin login page** only (no storefront). After login the Super Admin lands on `/platform`, a dashboard with navigation menus.
- **Built in this phase (a minimal console):**
  - **Dashboard:** tenant counts (active and suspended) and basic system health (database reachable, API version).
  - **Tenants:** list, create (name, slug, owner email, domain, time zone, currency; seeds default roles, settings and the owner), edit, suspend and reactivate.
  - **Domains:** attach and verify domains per tenant.
- **Menu entries for later work** (Plans & feature flags, Platform users, Impersonation, Audit logs, detailed System health, Settings) are shown but marked **"Coming in Phase 6"** unless they already exist from an earlier phase. Phase 6 completes them (onboarding wizard, domain verification flow, impersonation with audit, feature flags, plans).
- Menus are permission-aware (Support is read-mostly). Tenant staff accounts cannot sign in on the master host. The customer hub stays at `/hub` on this host (A5b).

### 5. Tenant storefronts (`http://xyz.localhost:3000`, `http://abc.localhost:3000`)
- The landing page is the **e-commerce shopfront**: tenant logo and colours, category navigation, banners, featured categories, and a product grid that lists **all products of that tenant**, with category and price filters. Product pages offer variety, colour and size, and pickup or delivery with branch choice (A8b). Staff reach their modules at `/admin`.
- Each tenant shows only its own categories and products.

### 6. Test data (Development only, idempotent)
Seeding runs only when `Seeding:Enabled` is true and the environment is Development; it refuses to run otherwise and can be run repeatedly without duplicates. Generated images or SVG placeholders are stored locally (no hotlinked images).

**Master tenant:** the master tenant and the Super Admin and Support users.

**For each of XYZ and ABC (different data in each):**
- Theme and logo. (Banners, FAQs, pages and coupons arrive with Phase 5, which extends this seed.)
- 3 branches with opening hours, holidays, capacity, delivery zones with fees, and time slots.
- At least 6 categories (one parent with children) and at least 4 products per category (24 or more per tenant), some mapped to several categories; option groups for Variety, Colour (with hex swatches) and Size; add-ons; one branch-specific availability and price override; allergens and lead times.
- Customers and staff (see section 7), including the shared customer who belongs to both tenants.
- Orders in **every status and both fulfilment types**: paid by the fake gateway, bank transfer awaiting review, a deposit with a balance due, one in production with tickets, one waiting in collection, one out for delivery, one delivered awaiting confirmation, one completed with a review, one cancelled with a refund, a pending cancellation request, an open issue report.
- Expenses, a cash-up, ledger entries (via the Phase 4 backfill), reviews, store credit for one customer and notifications. (Ingredients, suppliers, recipes, stock and coupons arrive with Phase 5, which extends this seed.)

### 7. Test users for every role, and `TESTCREDENTIALS.md`
Create the users below in each tenant if they do not exist. Email pattern `<name>@<tenant>.test`; one shared dev password `Test@12345!` (from `Seeding:TestPassword`).

| Role | Email (replace `xyz` with `abc` for the other tenant) | Notes |
|---|---|---|
| Business Owner | `owner@xyz.test` | all branches |
| Finance Manager | `finance@xyz.test` | all branches |
| Branch Manager | `branchmanager1@xyz.test`, `branchmanager2@xyz.test` | assigned to branch 1 and branch 2 (tests branch scoping) |
| Customer Service | `cs@xyz.test` | |
| Production Manager | `prodmanager@xyz.test` | |
| Production Staff | `baker@xyz.test`, `decorator@xyz.test` | |
| Collection Officer | `collection@xyz.test` | |
| Logistics Officer | `logistics@xyz.test` | |
| Dispatch Rider | `rider1@xyz.test`, `rider2@xyz.test` | |
| Store Keeper | `storekeeper@xyz.test` | the inventory module arrives in Phase 5; create the user now |
| Marketing | `marketing@xyz.test` | CMS and promotions arrive in Phase 5; create the user now |
| Customers | `customer1@xyz.test`, `customer2@xyz.test` | customer2 has store credit |

Also: `superadmin@master.test` and `support@master.test` on the master tenant, and `shared.customer@example.test`, one customer account that belongs to **both** tenants with different orders in each.

Create or update **`TESTCREDENTIALS.md`** at the repo root with a table per host (host, role, email, password, where they land after login, notes) and the URLs for Swagger, the master tenant and both storefronts. Put a warning at the top: development only, never deploy, never reuse these passwords. Add a script (`scripts/verify-credentials`) that logs in with every credential in the file and fails if any does not work. Keep the file in sync whenever the seed changes.

### 8. Role walkthrough tests and story coverage
- For every role in both tenants, a Playwright test logs in, checks it lands on the right home, sees only the menu items the A6 permission matrix allows, and performs at least one primary action from its user stories (for example Customer Service creates an assisted order, a baker moves a ticket, the Collection Officer signs out a cake, a rider marks a delivery, Finance approves a refund, a customer cancels an eligible order).
- Cross-tenant checks: an XYZ staff token fails on `abc.localhost`; XYZ staff cannot see ABC data; the shared customer sees separate data per tenant.
- Master tenant check: the Super Admin creates a temporary tenant with its own `*.localhost` domain, the storefront for it loads, and it is deleted afterwards.
- Create **`docs/USER_STORY_COVERAGE.md`**: one row per user story (ID, tenant, test name, result: Pass, Failing, Not yet built). Do not hide failures: list them honestly with the reason. Stories that belong to Phase 5 or Phase 6 (inventory, promotions, CMS, SMS and WhatsApp, impersonation, plans, feature flags, hardening) are marked "Not yet built", not "Failing".

### 9. Run it and open it
- Provide `scripts/dev-up` (`.sh` and `.ps1`) that starts the database container, waits until it is healthy, applies migrations, seeds, then starts the API and the web app.
- Defaults: web `http://localhost:3000`, API `http://localhost:5080`, Swagger `http://localhost:5080/swagger`.
- Then **run both the backend and frontend and open in a browser**: the Swagger page, the master tenant (`http://localhost:3000`), and the two tenant storefronts (`http://xyz.localhost:3000`, `http://abc.localhost:3000`). Take screenshots into `docs/screenshots/` (Swagger, master login, Super Admin dashboard, XYZ storefront, ABC storefront). Confirm that each storefront lists its own products and that the two catalogs differ.

### 10. Documentation
Update `README.md` (local run steps), `AGENTS.md` (local environment section), `docs/PHASES.md`, and add `docs/CONFIGURATION.md`, `TESTCREDENTIALS.md` and `docs/USER_STORY_COVERAGE.md`. Keep them accurate to what was actually built.

## Deliverables (every phase)
For every phase, deliver: (1) a short plan and any assumptions, (2) folder/file tree of what you will add, (3) **complete code** for entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, (4) Next.js pages/components/hooks for that phase, (5) tests, (6) seed data, (7) a "how to run and verify" checklist. Do not skip files with "…". Keep within the architecture in Part A4.

## Notes
- This phase wires the system together locally. It comes after Phase 4 and before Phase 5, so it covers only what Phases 0 to 4 built. Phase 5 and Phase 6 extend the demo seed, `TESTCREDENTIALS.md`, `docs/USER_STORY_COVERAGE.md` and `docs/CONFIGURATION.md` as they add features (see the notes in those phase files).
- Seeding and `TESTCREDENTIALS.md` are for development only: seeding must refuse to run outside Development, and real keys must never be committed.
- If a story cannot be completed because a module is missing or broken, record it in `docs/USER_STORY_COVERAGE.md` and tell me; do not fake the result.

## Suggested slices
1. **4b.1 Database and settings:** sections 1 and 2.
2. **4b.2 Master tenant and domains:** section 3.
3. **4b.3 Master tenant UI:** section 4.
4. **4b.4 Tenant seed data and storefronts:** sections 5 and 6.
5. **4b.5 Users and credentials:** section 7.
6. **4b.6 Role walkthrough tests:** section 8.
7. **4b.7 Run, open and document:** sections 9 and 10.

## Kickoff prompt for Codex
```text
Read AGENTS.md and the spec files listed under "Read first" in this file.
Then do the "Scope" of Phase 4b, one slice at a time, in the order under "Suggested slices".
For each slice: Step 1, write a short plan, assumptions and the file tree you will add, then stop and wait for my OK.
Step 2: after I approve, implement it completely (no "..." placeholders), run the build and tests, and fix any failures.
Step 3: report what you built, what you tested, and anything in the spec you could not meet.
In slice 4b.7, actually start Docker, the API and the web app, open the Swagger page and the three hosts, and give me the URLs and screenshots.
```

## Phase checklist
- [ ] `docker compose up` starts SQL Server; the API connects and migrations apply
- [ ] `appsettings.json` and `appsettings.Development.json` show every setting with a dev value; `docs/CONFIGURATION.md` exists
- [ ] `localhost` shows the Super Admin login page and, after login, the `/platform` dashboard (tenants and domains work; Phase 6 items are marked "Coming in Phase 6")
- [ ] `xyz.localhost` and `abc.localhost` each show a storefront with their own categories and all their own products
- [ ] Test users exist for every role in both tenants; `TESTCREDENTIALS.md` is accurate and `scripts/verify-credentials` passes
- [ ] Each role can log in and complete its primary user stories for Phases 0 to 4; `docs/USER_STORY_COVERAGE.md` is honest and lists Phase 5 and 6 stories as "Not yet built"
- [ ] Cross-tenant isolation checks pass; master-only routes are refused on tenant hosts
- [ ] Swagger, master tenant and both storefronts were opened and screenshots saved in `docs/screenshots/`
- [ ] Committed on its own branch and merged to main
