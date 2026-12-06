# Build order

Build one phase at a time, each on its own branch, in this order:

| Phase | Name |
|---|---|
| 0 | [Foundation, Tenancy, Auth](phases/phase-0-foundation.md) |
| 1 | [Business Setup & Catalog (+ Storefront browsing)](phases/phase-1-catalog-storefront.md) |
| 2 | [Cart, Checkout, Payments, Customer Accounts](phases/phase-2-cart-checkout-payments.md) |
| 3 | [Order Management, Production, Collection, Logistics](phases/phase-3-orders-production-logistics.md) |
| 3b | [Customer Portal (Dashboard) & Multi-Tenant Customer Hub](phases/phase-3b-customer-portal.md) |
| 4 | [Finance & Reports](phases/phase-4-finance-reports.md) |
| 4b | [Local Environment, Master Tenant & Demo Tenants](phases/phase-4b-local-environment-and-demo-tenants.md) |
| 5 | [Inventory, Promotions, Reviews, CMS, Notifications](phases/phase-5-inventory-promotions-cms.md) |
| 6 | [Platform Console, Hardening, Deployment](phases/phase-6-platform-hardening.md) |

Notes:
- Phase 3b (customer portal) comes after Phase 3 because it relies on the order state machine.
- Phase 4b wires what Phases 0 to 4 built into a runnable local system: Docker SQL Server, visible appsettings, the `localhost` master tenant with a minimal Super Admin console, the `xyz.localhost` and `abc.localhost` demo tenants, test users for every role, and walkthrough tests. Phase 5 and Phase 6 then extend the demo seed, `TESTCREDENTIALS.md` and `docs/USER_STORY_COVERAGE.md` as they add features.
