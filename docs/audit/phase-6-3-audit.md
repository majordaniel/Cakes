# Phase 6.3 audit

Implemented plans and tenant feature entitlements.

- Platform plans define branch, staff-user, and product limits and can be assigned per tenant.
- Feature flags resolve in one cached service using default, plan, then tenant override precedence.
- Tenant cache entries are invalidated after plan assignment, plan-flag changes, and tenant overrides.
- API enforcement covers guest checkout, reviews, promotions, and branch/product creation limits. Disabled features return `FEATURE_NOT_AVAILABLE`; exceeded limits return a resource-specific `PLAN_*_LIMIT` error with an upgrade message.
- Platform console routes: `/platform/plans` and `/platform/feature-flags`.
- Seeded flags include store credit, guest checkout, reviews, promotions, SMS, WhatsApp, inventory, and customer portal; Basic and Pro plans are seeded idempotently.
- Migration: `PlansAndFeatureFlags`.

Known scope note: the current application has no tenant staff-invite controller/service; the existing staff accounts are seeded and platform-user invitations are platform-scoped. The shared limit service supports `staff-users` and is ready for the tenant staff creation path when that module is introduced.
