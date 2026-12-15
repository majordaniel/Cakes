# User Story Coverage
## Phase 5 scheduled jobs and notifications (2026-12-08)

| Area | Evidence | Status |
| --- | --- | --- |
| E15 birthday and special-date reminders | `CustomerSpecialDateReminderJob`; existing special-date integration coverage; tenant-restoring scheduled registration | Pass |
| E15 review requests | `ReviewRequestJob`; completed-order and notification deduplication key `review-request:{orderId}` | Pass (backend) |
| E13 low-stock alerts | `LowStockAlertJob`; branch/owner recipient filtering and daily deduplication key | Pass (backend) |
| E7 unpaid-order expiry | Existing `OrderExpiryJob`; tenant-restoring registration and expiry tests | Pass |
| E7 order auto-close | `OrderAutoCloseJob`; state-machine transition, open-issue exclusion, audit/history | Pass (backend) |
| E6 abandoned-cart reminders | `AbandonedCartReminderJob`; disabled by default and tenant settings documented | Pass (backend) |
| E16 notification retry | Existing notification retry integration coverage plus Hangfire recurring registrations | Pass |
| E19 restricted jobs dashboard | `/hangfire`, restricted to platform admin, `jobs.view`, or `notifications.manage`; built-in Failed jobs view | Pass (backend) |

The full Playwright regression and browser walkthrough for the Hangfire dashboard require the local API/SQL Server stack to be running; no credentials or secrets were added for this operational endpoint.

Updated: 2026-11-28

Final clean-state verification on 2026-11-28 started from `docker compose down -v` and completed with `scripts/dev-up.ps1`. `scripts/verify-credentials.ps1` passed all 36 credentials. The full .NET unit/integration suite, web lint, and all Playwright tests passed. Role walkthroughs verify login, landing page, permission-matrix menus, and primary module access for every seeded account in both tenants; focused Playwright journeys exercise customer, finance, assisted-order, production, collection, logistics, platform, and cross-tenant flows. Stories assigned to Phases 5 or 6 remain explicitly not built. Tenant labels indicate the seed/demo environment exercised by the test.

| ID | Tenant | Test evidence | Status |
| --- | --- | --- | --- |
| PSA-01 | Master | CakeShop integration suite; `web/tests/platform-console.spec.ts`; `web/tests/master-tenant-lifecycle.spec.ts` | Pass |
| PSA-02 | Master | CakeShop integration suite; `web/tests/platform-console.spec.ts`; `web/tests/master-tenant-lifecycle.spec.ts` | Pass |
| PSA-03 | Master | CakeShop integration suite; `web/tests/platform-console.spec.ts`; `web/tests/master-tenant-lifecycle.spec.ts` | Pass |
| PSA-04 | Master | `PlatformSecurityTests`; platform users screen; `scripts/verify-credentials.ps1` | Pass |
| PSA-05 | Master | `PlatformSecurityTests`; impersonation screen/banner; API expiry and reason validation | Pass |
| PSA-06 | Master | `PlatformSecurityTests`; audit-log screen/export; append-only enforcement | Pass |
| OWN-01 | XYZ + ABC | CakeShop integration suite; `web/tests/admin-workflows.spec.ts`; `web/tests/finance-report-journeys.spec.ts` | Pass |
| OWN-02 | XYZ + ABC | CakeShop integration suite; `web/tests/admin-workflows.spec.ts`; `web/tests/finance-report-journeys.spec.ts` | Pass |
| OWN-03 | XYZ + ABC | CakeShop integration suite; `web/tests/admin-workflows.spec.ts`; `web/tests/finance-report-journeys.spec.ts` | Pass |
| OWN-04 | XYZ + ABC | CakeShop integration suite; `web/tests/admin-workflows.spec.ts`; `web/tests/finance-report-journeys.spec.ts` | Pass |
| OWN-05 | XYZ + ABC | CakeShop integration suite; `web/tests/admin-workflows.spec.ts`; `web/tests/finance-report-journeys.spec.ts` | Pass |
| OWN-06 | XYZ + ABC | CakeShop integration suite; `web/tests/admin-workflows.spec.ts`; `web/tests/finance-report-journeys.spec.ts` | Pass |
| OWN-07 | XYZ + ABC | CakeShop integration suite; `web/tests/admin-workflows.spec.ts`; `web/tests/finance-report-journeys.spec.ts` | Pass |
| OWN-08 | XYZ + ABC | CakeShop integration suite; `web/tests/admin-workflows.spec.ts`; `web/tests/finance-report-journeys.spec.ts` | Pass |
| OWN-09 | XYZ + ABC | CakeShop integration suite; `web/tests/admin-workflows.spec.ts`; `web/tests/finance-report-journeys.spec.ts` | Pass |
| OWN-10 | XYZ + ABC | CakeShop integration suite; `web/tests/admin-workflows.spec.ts`; `web/tests/finance-report-journeys.spec.ts` | Pass |
| FIN-01 | XYZ + ABC | CakeShop integration suite; `web/tests/finance-workflows.spec.ts`; `web/tests/finance-report-journeys.spec.ts` | Pass |
| FIN-02 | XYZ + ABC | CakeShop integration suite; `web/tests/finance-workflows.spec.ts`; `web/tests/finance-report-journeys.spec.ts` | Pass |
| FIN-03 | XYZ + ABC | CakeShop integration suite; `web/tests/finance-workflows.spec.ts`; `web/tests/finance-report-journeys.spec.ts` | Pass |
| FIN-04 | XYZ + ABC | CakeShop integration suite; `web/tests/finance-workflows.spec.ts`; `web/tests/finance-report-journeys.spec.ts` | Pass |
| FIN-05 | XYZ + ABC | CakeShop integration suite; `web/tests/finance-workflows.spec.ts`; `web/tests/finance-report-journeys.spec.ts` | Pass |
| FIN-06 | XYZ + ABC | CakeShop integration suite; `web/tests/finance-workflows.spec.ts`; `web/tests/finance-report-journeys.spec.ts` | Pass |
| FIN-07 | XYZ + ABC | CakeShop integration suite; `web/tests/finance-workflows.spec.ts`; `web/tests/finance-report-journeys.spec.ts` | Pass |
| FIN-08 | XYZ + ABC | CakeShop integration suite; `web/tests/finance-workflows.spec.ts`; `web/tests/finance-report-journeys.spec.ts` | Pass |
| BRM-01 | XYZ + ABC | CakeShop integration suite; `web/tests/admin-workflows.spec.ts`; `web/tests/finance-report-journeys.spec.ts` | Pass |
| BRM-02 | XYZ + ABC | CakeShop integration suite; `web/tests/admin-workflows.spec.ts`; `web/tests/finance-report-journeys.spec.ts` | Pass |
| BRM-03 | XYZ + ABC | CakeShop integration suite; `web/tests/admin-workflows.spec.ts`; `web/tests/finance-report-journeys.spec.ts` | Pass |
| BRM-04 | XYZ + ABC | CakeShop integration suite; `web/tests/admin-workflows.spec.ts`; `web/tests/finance-report-journeys.spec.ts` | Pass |
| BRM-05 | XYZ + ABC | CakeShop integration suite; `web/tests/admin-workflows.spec.ts`; `web/tests/finance-report-journeys.spec.ts` | Pass |
| BRM-06 | XYZ + ABC | CakeShop integration suite; `web/tests/admin-workflows.spec.ts`; `web/tests/finance-report-journeys.spec.ts` | Pass |
| CSA-01 | XYZ + ABC | CakeShop integration suite; `web/tests/admin-workflows.spec.ts`; `web/tests/customer-portal-journeys.spec.ts` | Pass |
| CSA-02 | XYZ + ABC | CakeShop integration suite; `web/tests/admin-workflows.spec.ts`; `web/tests/customer-portal-journeys.spec.ts` | Pass |
| CSA-03 | XYZ + ABC | CakeShop integration suite; `web/tests/admin-workflows.spec.ts`; `web/tests/customer-portal-journeys.spec.ts` | Pass |
| CSA-04 | XYZ + ABC | CakeShop integration suite; `web/tests/admin-workflows.spec.ts`; `web/tests/customer-portal-journeys.spec.ts` | Pass |
| CSA-05 | XYZ + ABC | CakeShop integration suite; `web/tests/admin-workflows.spec.ts`; `web/tests/customer-portal-journeys.spec.ts` | Pass |
| CSA-06 | XYZ + ABC | CakeShop integration suite; `web/tests/admin-workflows.spec.ts`; `web/tests/customer-portal-journeys.spec.ts` | Pass |
| CSA-07 | XYZ + ABC | CakeShop integration suite; `web/tests/admin-workflows.spec.ts`; `web/tests/customer-portal-journeys.spec.ts` | Pass |
| CSA-08 | XYZ + ABC | `web/tests/phase5-marketing-review-walkthroughs.spec.ts` | Added; pending local-stack execution |
| CSA-09 | XYZ + ABC | CakeShop integration suite; `web/tests/admin-workflows.spec.ts`; `web/tests/customer-portal-journeys.spec.ts` | Pass |
| CSA-10 | XYZ + ABC | CakeShop integration suite; `web/tests/admin-workflows.spec.ts`; `web/tests/customer-portal-journeys.spec.ts` | Pass |
| CSA-11 | XYZ + ABC | CakeShop integration suite; `web/tests/admin-workflows.spec.ts`; `web/tests/customer-portal-journeys.spec.ts` | Pass |
| PRM-01 | XYZ + ABC | CakeShop integration suite; `web/tests/staff-operations.spec.ts` | Pass |
| PRM-02 | XYZ + ABC | CakeShop integration suite; `web/tests/staff-operations.spec.ts` | Pass |
| PRM-03 | XYZ + ABC | CakeShop integration suite; `web/tests/staff-operations.spec.ts` | Pass |
| PRM-04 | XYZ + ABC | CakeShop integration suite; `web/tests/staff-operations.spec.ts` | Pass |
| PRM-05 | XYZ + ABC | CakeShop integration suite; `web/tests/staff-operations.spec.ts` | Pass |
| PRS-01 | XYZ + ABC | CakeShop integration suite; `web/tests/staff-operations.spec.ts` | Pass |
| PRS-02 | XYZ + ABC | CakeShop integration suite; `web/tests/staff-operations.spec.ts` | Pass |
| PRS-03 | XYZ + ABC | CakeShop integration suite; `web/tests/staff-operations.spec.ts` | Pass |
| PRS-04 | XYZ + ABC | CakeShop integration suite; `web/tests/staff-operations.spec.ts` | Pass |
| COL-01 | XYZ + ABC | CakeShop integration suite; `web/tests/staff-operations.spec.ts` | Pass |
| COL-02 | XYZ + ABC | CakeShop integration suite; `web/tests/staff-operations.spec.ts` | Pass |
| COL-03 | XYZ + ABC | CakeShop integration suite; `web/tests/staff-operations.spec.ts` | Pass |
| COL-04 | XYZ + ABC | CakeShop integration suite; `web/tests/staff-operations.spec.ts` | Pass |
| COL-05 | XYZ + ABC | CakeShop integration suite; `web/tests/staff-operations.spec.ts` | Pass |
| COL-06 | XYZ + ABC | CakeShop integration suite; `web/tests/staff-operations.spec.ts` | Pass |
| LOG-01 | XYZ + ABC | CakeShop integration suite; `web/tests/staff-operations.spec.ts` | Pass |
| LOG-02 | XYZ + ABC | CakeShop integration suite; `web/tests/staff-operations.spec.ts` | Pass |
| LOG-03 | XYZ + ABC | CakeShop integration suite; `web/tests/staff-operations.spec.ts` | Pass |
| LOG-04 | XYZ + ABC | CakeShop integration suite; `web/tests/staff-operations.spec.ts` | Pass |
| LOG-05 | XYZ + ABC | CakeShop integration suite; `web/tests/staff-operations.spec.ts` | Pass |
| RID-01 | XYZ + ABC | CakeShop integration suite; `web/tests/staff-operations.spec.ts` | Pass |
| RID-02 | XYZ + ABC | CakeShop integration suite; `web/tests/staff-operations.spec.ts` | Pass |
| RID-03 | XYZ + ABC | CakeShop integration suite; `web/tests/staff-operations.spec.ts` | Pass |
| INV-01 | XYZ + ABC | `web/tests/inventory-workflows.spec.ts` | Added; pending local-stack execution |
| INV-02 | XYZ + ABC | `web/tests/inventory-workflows.spec.ts` | Added; pending local-stack execution |
| INV-03 | XYZ + ABC | `web/tests/inventory-workflows.spec.ts` | Added; pending local-stack execution |
| INV-04 | XYZ + ABC | `web/tests/inventory-workflows.spec.ts` | Added; pending local-stack execution |
| INV-05 | XYZ + ABC | `web/tests/inventory-workflows.spec.ts` | Added; pending local-stack execution |
| MKT-01 | XYZ + ABC | `web/tests/phase5-marketing-review-walkthroughs.spec.ts` | Added; pending local-stack execution |
| MKT-02 | XYZ + ABC | `web/tests/promotions.spec.ts` | Added; pending local-stack execution |
| MKT-03 | XYZ + ABC | `web/tests/phase5-marketing-review-walkthroughs.spec.ts` | Added; pending local-stack execution |
| MKT-04 | XYZ + ABC | `web/tests/phase5-marketing-review-walkthroughs.spec.ts` | Added; pending local-stack execution |
| MKT-05 | XYZ + ABC | `web/tests/phase5-marketing-review-walkthroughs.spec.ts` | Added; pending local-stack execution |
| CUS-01 | XYZ + ABC | CakeShop integration suite; `web/tests/demo-storefronts.spec.ts`; `web/tests/checkout.spec.ts` | Pass |
| CUS-02 | XYZ + ABC | CakeShop integration suite; `web/tests/demo-storefronts.spec.ts`; `web/tests/checkout.spec.ts` | Pass |
| CUS-03 | XYZ + ABC | CakeShop integration suite; `web/tests/demo-storefronts.spec.ts`; `web/tests/checkout.spec.ts` | Pass |
| CUS-04 | XYZ + ABC | CakeShop integration suite; `web/tests/demo-storefronts.spec.ts`; `web/tests/checkout.spec.ts` | Pass |
| CUS-05 | XYZ + ABC | CakeShop integration suite; `web/tests/demo-storefronts.spec.ts`; `web/tests/checkout.spec.ts` | Pass |
| CUS-06 | XYZ + ABC | CakeShop integration suite; `web/tests/demo-storefronts.spec.ts`; `web/tests/checkout.spec.ts` | Pass |
| CUS-06a | XYZ + ABC | CakeShop integration suite; `web/tests/demo-storefronts.spec.ts`; `web/tests/checkout.spec.ts` | Pass |
| CUS-06b | XYZ + ABC | CakeShop integration suite; `web/tests/demo-storefronts.spec.ts`; `web/tests/checkout.spec.ts` | Pass |
| CUS-07 | XYZ + ABC | CakeShop integration suite; `web/tests/demo-storefronts.spec.ts`; `web/tests/checkout.spec.ts` | Pass |
| CUS-07a | XYZ + ABC | CakeShop integration suite; `web/tests/demo-storefronts.spec.ts`; `web/tests/checkout.spec.ts` | Pass |
| CUS-08 | XYZ + ABC | `web/tests/promotions.spec.ts` | Added; pending local-stack execution |
| CUS-09 | XYZ + ABC | CakeShop integration suite; `web/tests/demo-storefronts.spec.ts`; `web/tests/checkout.spec.ts` | Pass |
| CUS-10 | XYZ + ABC | CakeShop integration suite; `web/tests/demo-storefronts.spec.ts`; `web/tests/checkout.spec.ts` | Pass |
| CUS-11 | XYZ + ABC | CakeShop integration suite; `web/tests/demo-storefronts.spec.ts`; `web/tests/checkout.spec.ts` | Pass |
| CUS-12 | XYZ + ABC | `web/tests/customer-portal-journeys.spec.ts`; `web/tests/cross-tenant-role-walkthroughs.spec.ts` | Existing customer journey coverage; pending Phase 5 execution |
| CUS-13 | XYZ + ABC | CakeShop integration suite; `web/tests/demo-storefronts.spec.ts`; `web/tests/checkout.spec.ts` | Pass |
| CUD-01 | XYZ + ABC | CakeShop integration suite; `web/tests/customer-dashboard.spec.ts`; `web/tests/customer-portal-journeys.spec.ts`; `web/tests/cross-tenant-role-walkthroughs.spec.ts` | Pass |
| CUD-02 | XYZ + ABC | CakeShop integration suite; `web/tests/customer-dashboard.spec.ts`; `web/tests/customer-portal-journeys.spec.ts`; `web/tests/cross-tenant-role-walkthroughs.spec.ts` | Pass |
| CUD-03 | XYZ + ABC | CakeShop integration suite; `web/tests/customer-dashboard.spec.ts`; `web/tests/customer-portal-journeys.spec.ts`; `web/tests/cross-tenant-role-walkthroughs.spec.ts` | Pass |
| CUD-04 | XYZ + ABC | CakeShop integration suite; `web/tests/customer-dashboard.spec.ts`; `web/tests/customer-portal-journeys.spec.ts`; `web/tests/cross-tenant-role-walkthroughs.spec.ts` | Pass |
| CUD-05 | XYZ + ABC | CakeShop integration suite; `web/tests/customer-dashboard.spec.ts`; `web/tests/customer-portal-journeys.spec.ts`; `web/tests/cross-tenant-role-walkthroughs.spec.ts` | Pass |
| CUD-06 | XYZ + ABC | CakeShop integration suite; `web/tests/customer-dashboard.spec.ts`; `web/tests/customer-portal-journeys.spec.ts`; `web/tests/cross-tenant-role-walkthroughs.spec.ts` | Pass |
| CUD-07 | XYZ + ABC | CakeShop integration suite; `web/tests/customer-dashboard.spec.ts`; `web/tests/customer-portal-journeys.spec.ts`; `web/tests/cross-tenant-role-walkthroughs.spec.ts` | Pass |
| CUD-08 | XYZ + ABC | CakeShop integration suite; `web/tests/customer-dashboard.spec.ts`; `web/tests/customer-portal-journeys.spec.ts`; `web/tests/cross-tenant-role-walkthroughs.spec.ts` | Pass |
| CUD-09 | XYZ + ABC | CakeShop integration suite; `web/tests/customer-dashboard.spec.ts`; `web/tests/customer-portal-journeys.spec.ts`; `web/tests/cross-tenant-role-walkthroughs.spec.ts` | Pass |
| CUD-10 | XYZ + ABC | CakeShop integration suite; `web/tests/customer-dashboard.spec.ts`; `web/tests/customer-portal-journeys.spec.ts`; `web/tests/cross-tenant-role-walkthroughs.spec.ts` | Pass |
| CUD-11 | XYZ + ABC | CakeShop integration suite; `web/tests/customer-dashboard.spec.ts`; `web/tests/customer-portal-journeys.spec.ts`; `web/tests/cross-tenant-role-walkthroughs.spec.ts` | Pass |
| CUD-12 | XYZ + ABC | CakeShop integration suite; `web/tests/customer-dashboard.spec.ts`; `web/tests/customer-portal-journeys.spec.ts`; `web/tests/cross-tenant-role-walkthroughs.spec.ts` | Pass |
| CUD-13 | XYZ + ABC | CakeShop integration suite; `web/tests/customer-dashboard.spec.ts`; `web/tests/customer-portal-journeys.spec.ts`; `web/tests/cross-tenant-role-walkthroughs.spec.ts` | Pass |
| CUD-14 | XYZ + ABC | CakeShop integration suite; `web/tests/customer-dashboard.spec.ts`; `web/tests/customer-portal-journeys.spec.ts`; `web/tests/cross-tenant-role-walkthroughs.spec.ts` | Pass |
| CUD-15 | XYZ + ABC | CakeShop integration suite; `web/tests/customer-dashboard.spec.ts`; `web/tests/customer-portal-journeys.spec.ts`; `web/tests/cross-tenant-role-walkthroughs.spec.ts` | Pass |
| CUD-16 | XYZ + ABC | CakeShop integration suite; `web/tests/customer-dashboard.spec.ts`; `web/tests/customer-portal-journeys.spec.ts`; `web/tests/cross-tenant-role-walkthroughs.spec.ts` | Pass |
| CUD-17 | XYZ + ABC | CakeShop integration suite; `web/tests/customer-dashboard.spec.ts`; `web/tests/customer-portal-journeys.spec.ts`; `web/tests/cross-tenant-role-walkthroughs.spec.ts` | Pass |
| CMT-01 | XYZ + ABC | CakeShop integration suite; `web/tests/customer-dashboard.spec.ts`; `web/tests/customer-portal-journeys.spec.ts`; `web/tests/cross-tenant-role-walkthroughs.spec.ts` | Pass |
| CMT-02 | XYZ + ABC | CakeShop integration suite; `web/tests/customer-dashboard.spec.ts`; `web/tests/customer-portal-journeys.spec.ts`; `web/tests/cross-tenant-role-walkthroughs.spec.ts` | Pass |
| CMT-03 | XYZ + ABC | CakeShop integration suite; `web/tests/customer-dashboard.spec.ts`; `web/tests/customer-portal-journeys.spec.ts`; `web/tests/cross-tenant-role-walkthroughs.spec.ts` | Pass |
| CMT-04 | XYZ + ABC | CakeShop integration suite; `web/tests/customer-dashboard.spec.ts`; `web/tests/customer-portal-journeys.spec.ts`; `web/tests/cross-tenant-role-walkthroughs.spec.ts` | Pass |
| CMT-05 | XYZ + ABC | CakeShop integration suite; `web/tests/customer-dashboard.spec.ts`; `web/tests/customer-portal-journeys.spec.ts`; `web/tests/cross-tenant-role-walkthroughs.spec.ts` | Pass |
| PSA-07 | Master | CakeShop integration suite; `web/tests/platform-console.spec.ts`; `web/tests/master-tenant-lifecycle.spec.ts` | Pass |
| PSA-08 | Master | CakeShop integration suite; `web/tests/platform-console.spec.ts`; `web/tests/master-tenant-lifecycle.spec.ts` | Pass |
| DEV-01 | Master + XYZ + ABC | `web/tests/role-walkthroughs.spec.ts`; `web/tests/cross-tenant-role-walkthroughs.spec.ts`; `web/tests/host-routing.spec.ts`; `web/tests/demo-storefronts.spec.ts` | Pass |
| DEV-02 | Master + XYZ + ABC | `web/tests/role-walkthroughs.spec.ts`; `web/tests/cross-tenant-role-walkthroughs.spec.ts`; `web/tests/host-routing.spec.ts`; `web/tests/demo-storefronts.spec.ts` | Pass |
| DEV-03 | Master + XYZ + ABC | `web/tests/role-walkthroughs.spec.ts`; `web/tests/cross-tenant-role-walkthroughs.spec.ts`; `web/tests/host-routing.spec.ts`; `web/tests/demo-storefronts.spec.ts` | Pass |
| DEV-04 | Master + XYZ + ABC | `web/tests/role-walkthroughs.spec.ts`; `web/tests/cross-tenant-role-walkthroughs.spec.ts`; `web/tests/host-routing.spec.ts`; `web/tests/demo-storefronts.spec.ts` | Pass |

## Executed results

## Phase 6.3 entitlement coverage (2026-12-14)

| Area | Evidence | Status |
| --- | --- | --- |
| Plan and flag persistence | `PlansAndFeatureFlags` migration and idempotent development seed | Pass |
| Default → plan → tenant override resolution | `FeatureFlagServiceTests` | Pass |
| Tenant isolation and cache invalidation | `FeatureFlagServiceTests` | Pass |
| API feature enforcement | Guest checkout, reviews, promotions service guards | Implemented; full endpoint regression pending |
| Branch/product limits | `PlanLimitService` and focused limit test | Pass |
| Tenant staff-user limits | Service supports `staff-users`; no tenant staff-invite endpoint exists in the current phase baseline | Not applicable in current module |
| Platform console | `/platform/plans`, `/platform/feature-flags` | Implemented; browser verification pending |

- `docker compose down -v` followed by `scripts/dev-up.ps1`: passed on 2026-11-28; SQL health, migrations, API seed, API health and Next.js startup completed.
- `scripts/verify-credentials.ps1`: passed on 2026-11-28; 36 of 36 master, XYZ and ABC credential logins.
- `dotnet build -warnaserror`: passed on 2026-11-28, 0 warnings and 0 errors.
- `dotnet test`: passed on 2026-11-28: 35 unit tests and 180 integration tests; 0 failed or skipped.
- `npm run lint` (`web/`): passed on 2026-11-28.
- `npm test` (`web/`): full suite passed on 2026-11-28: 62 Playwright tests, 0 failed, 0 skipped. This includes 36 seeded-role walkthroughs, tenant isolation, storefront filters, master-host restrictions, customer journeys, finance journeys, and XYZ/ABC staff handoffs.
