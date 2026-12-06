# PART I — DEFINITION OF DONE (every phase)

> Part of the spec in `docs/spec/`. Section IDs (A5b, A8c, C1b, D2b, E6b, F13b ...) are global across all files, so cross-references like "see A5b" point to `00-context.md` and so on.

- Builds clean with zero warnings treated as errors; migrations apply from scratch.
- All new endpoints are permission-protected, tenant-filtered, documented in Swagger and covered by tests.
- Tenant-isolation tests pass; no `IgnoreQueryFilters` without justification.
- No business logic in controllers; no `DbContext` outside services/infrastructure.
- UI works at mobile and desktop widths; empty, loading and error states present.
- Seed data lets a reviewer log in as each role and complete that role's user stories, including **one customer account that belongs to two demo tenants**, with orders in every status so each customer action can be tried.

- For Phase 4b: the master host (`localhost`) shows the Super Admin login and dashboard, `xyz.localhost` and `abc.localhost` show their own storefronts, every role in each tenant can log in using `TESTCREDENTIALS.md`, `docs/USER_STORY_COVERAGE.md` is honest, and the Swagger page, master tenant and both storefronts were opened and screenshotted.
