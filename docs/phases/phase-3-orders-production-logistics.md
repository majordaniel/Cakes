# Phase 3 — Order Management, Production, Collection, Logistics

## Read first
- `AGENTS.md`
- `docs/spec/00-context.md`
- `docs/spec/01-database.md`
- `docs/spec/02-api.md`
- `docs/spec/03-frontend.md`
- `docs/spec/04-modules.md`
- `docs/spec/05-user-stories.md`
- `docs/spec/07-definition-of-done.md`

## Scope
Order list/detail/timeline, assisted order entry, state machine and transitions, payment confirmation inbox, production tickets and board, **Daily Bake Sheet**, collection queue/checklist/**print slip**/sign-out, logistics board, riders, delivery proof, status notifications. Role-specific dashboards for Customer Service, Production, Collection, Logistics, Rider.

## Deliverables (every phase)
For every phase, deliver: (1) a short plan and any assumptions, (2) folder/file tree of what you will add, (3) **complete code** for entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, (4) Next.js pages/components/hooks for that phase, (5) tests, (6) seed data, (7) a "how to run and verify" checklist. Do not skip files with "…". Keep within the architecture in Part A4.

## Notes
This phase is large. Split it into slices (3a orders and state machine, 3b production, 3c collection, 3d logistics) and finish each slice before the next.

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
