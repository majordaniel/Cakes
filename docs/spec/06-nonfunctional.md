# PART G — NON-FUNCTIONAL REQUIREMENTS

> Part of the spec in `docs/spec/`. Section IDs (A5b, A8c, C1b, D2b, E6b, F13b ...) are global across all files, so cross-references like "see A5b" point to `00-context.md` and so on.

- **Security:** OWASP ASVS L2 mindset; hashed passwords (Argon2/bcrypt via Identity), JWT short-lived plus rotating refresh tokens, CSRF protection for cookie flows, strict CORS, input validation on every endpoint, file-upload validation (type, size, content sniffing, AV hook), webhook signature verification, secrets in environment/Key Vault, no PII in logs, rate limiting (login and OTP attempts per account, IP and tenant), no account-enumeration leaks on sign-in or registration, audit trail for sensitive actions.
- **Tenant safety:** see A5; isolation tests run in CI and block merges on failure. They include the **customer multi-tenant tests in A5b** (cross-tenant token reuse, cross-customer access, SSO code replay, verified-only linking, non-tenant entity allow-list).
- **Performance:** storefront product list under 300 ms server time at p95 for 10k products per tenant; ISR/caching on the storefront; pagination everywhere; indexed filters; no N+1 queries (verify with query logging in tests).
- **Reliability:** idempotent payment handling, retry with backoff for notifications, health checks, graceful degradation if a notification provider is down.
- **Observability:** structured logs with correlation ID, TenantId, UserId; metrics; error tracking.
- **Data:** soft delete, migrations via CI, seed scripts, daily backups, PII export/delete support (NDPR/GDPR-friendly).
- **DevEx:** Docker Compose (API, SQL Server, Next.js, Mailpit, Azurite), `.env.example`, README with run/seed instructions, Swagger, OpenAPI-generated TS client, linting/formatting, GitHub Actions CI (build, test, lint, migration check).
- **Quality:** unit tests for services (order state machine, pricing, availability, capacity, coupons, payments idempotency), integration tests per controller group, tenant-isolation tests, Playwright e2e for the key journeys (browse → filter → configure → checkout → pay; staff: confirm → produce → collect → deliver).

- **Local environment (Phase 4b):** Docker SQL Server, migrations applied automatically in Development, every setting visible in `appsettings.json` / `appsettings.Development.json` with dev values only (real secrets via user-secrets, environment variables or a vault), `docs/CONFIGURATION.md`, `scripts/dev-up` and `scripts/db-update`. Seeding runs only in Development and is idempotent. `TESTCREDENTIALS.md` is development only and verified by `scripts/verify-credentials`. Walkthrough tests per role are recorded in `docs/USER_STORY_COVERAGE.md`.
