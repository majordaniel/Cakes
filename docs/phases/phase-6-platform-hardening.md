# Phase 6 — Platform Console, Hardening, Deployment

## Read first
- `AGENTS.md`
- `docs/spec/00-context.md`
- `docs/spec/04-modules.md`
- `docs/spec/06-nonfunctional.md`
- `docs/spec/07-definition-of-done.md`

## Scope
Tenant onboarding wizard, domain verification, impersonation with audit, feature flags, plans (optional), rate limiting, security review checklist, performance pass (indexes, caching), backups, CI/CD, production Docker/Kubernetes or Azure App Service guidance, load-test script for the storefront.

## Deliverables (every phase)
For every phase, deliver: (1) a short plan and any assumptions, (2) folder/file tree of what you will add, (3) **complete code** for entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, (4) Next.js pages/components/hooks for that phase, (5) tests, (6) seed data, (7) a "how to run and verify" checklist. Do not skip files with "…". Keep within the architecture in Part A4.

## Notes
Phase 4b already built a minimal master console (Super Admin login, dashboard, tenant list/create/suspend, domains) and the local environment with the `xyz.localhost` and `abc.localhost` demo tenants. When you build this phase:
- Complete the master console: onboarding wizard, domain verification, impersonation with audit, feature flags, plans, audit logs and system health, and replace the "Coming in Phase 6" menu items.
- Keep the demo seed, `TESTCREDENTIALS.md`, `docs/USER_STORY_COVERAGE.md` and `docs/CONFIGURATION.md` up to date, and re-run the walkthrough tests.
- Hardening (rate limits, CORS, cookies, caching) must not break the `localhost` and `*.localhost` development setup.

## Kickoff prompt for Codex
```text
Read AGENTS.md and the spec files listed under "Read first" in this file.
Then do the "Scope" of this phase and nothing else.
Step 1: write a short plan, assumptions, and the file tree you will add. Stop and wait for my OK.
Step 2: after I approve, implement it completely (no "..." placeholders), run the build and tests, and fix any failures.
Step 3: report what you built, what you tested, and any spec items you could not meet.
```

## Phase checklist
- [ ] Build passes with warnings treated as errors; migrations apply from scratch
- [ ] Tests pass, including tenant-isolation tests
- [ ] Definition of Done in `docs/spec/07-definition-of-done.md` is met
- [ ] Seeded demo logins work for the roles in this phase
- [ ] Committed on its own branch and merged to main
