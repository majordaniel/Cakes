# Phase 5 — Inventory, Promotions, Reviews, CMS, Notifications

## Read first
- `AGENTS.md`
- `docs/spec/00-context.md`
- `docs/spec/01-database.md`
- `docs/spec/02-api.md`
- `docs/spec/04-modules.md`
- `docs/spec/05-user-stories.md`
- `docs/spec/07-definition-of-done.md`

## Scope
Ingredients/stock/PO/transfer/wastage/recipes, coupons, reviews and complaints, CMS, SMS/WhatsApp providers, templates editor, scheduled jobs (birthday reminders, review requests, low-stock alerts, unpaid-order expiry).

## Deliverables (every phase)
For every phase, deliver: (1) a short plan and any assumptions, (2) folder/file tree of what you will add, (3) **complete code** for entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, (4) Next.js pages/components/hooks for that phase, (5) tests, (6) seed data, (7) a "how to run and verify" checklist. Do not skip files with "…". Keep within the architecture in Part A4.

## Notes
Phase 4b already set up the local environment (Docker SQL Server, `appsettings`, the `localhost` master tenant, the `xyz.localhost` and `abc.localhost` demo tenants, test users for every role, `TESTCREDENTIALS.md`, `docs/USER_STORY_COVERAGE.md`). When you build this phase:
- Extend the demo seed for both tenants with ingredients, suppliers, recipes, stock, coupons, banners, FAQs, pages and reviews.
- Make the Store Keeper and Marketing test users able to complete their stories.
- Add any new settings to `appsettings.json` and `docs/CONFIGURATION.md`.
- Update `TESTCREDENTIALS.md` and `docs/USER_STORY_COVERAGE.md`, and re-run the Phase 4b walkthrough tests.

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
