# Phase 1 — Business Setup & Catalog (+ Storefront browsing)

## Read first
- `AGENTS.md`
- `docs/spec/00-context.md`
- `docs/spec/01-database.md`
- `docs/spec/02-api.md`
- `docs/spec/03-frontend.md`
- `docs/spec/04-modules.md`
- `docs/spec/07-definition-of-done.md`

## Scope
Branches, hours, holidays, delivery zones, time slots, capacity; categories (tree), products, images, option groups/values, add-ons, **product ↔ categories many-to-many mapping**, branch availability/price override. Admin screens for all of these. Storefront: home, `/shop`, `/category/[slug]` with **category (multi) and price filters, sort, search**, and the **product details page with variety, colour and size selection, live price quote, and the pickup/delivery plus branch selector (A8b)**, including the `store/branches/options` and `store/delivery/quote` endpoints.

## Deliverables (every phase)
For every phase, deliver: (1) a short plan and any assumptions, (2) folder/file tree of what you will add, (3) **complete code** for entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, (4) Next.js pages/components/hooks for that phase, (5) tests, (6) seed data, (7) a "how to run and verify" checklist. Do not skip files with "…". Keep within the architecture in Part A4.

## Notes
This phase is large. Split it into slices (1a branches and setup, 1b categories and products with options, 1c storefront filters and product page with the pickup/delivery and branch selector) and finish each slice before the next.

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
