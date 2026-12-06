# Phase 3b — Customer Portal (Dashboard) & Multi-Tenant Customer Hub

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
Build everything in A5b, A8c, C1b, D2b, D2c and E6b on top of the order state machine from Phase 3: dashboard overview; orders list and detail with the server-computed `availableActions`; live timeline and tracking; cancellation quote, instant cancel and cancellation requests (with the staff-side approval queue); confirm receipt, report a problem and the auto-close job; change requests; reorder; pay balance, retry payment and proof upload; unified transactions history with receipts; store credit (feature-flagged); addresses, special dates, preferences, reviews and support tickets; profile, security and privacy (export, leave business); the **"My Cake Shops" hub with SSO handoff**. Use the basic refund record from E11 for cancellations (the finance approval UI and ledger arrive in Phase 4). Tests: the A5b isolation tests; Playwright journeys for (1) visitor builds a cart, registers at checkout, pays, and sees the order on the dashboard, then cancels it and sees the refund in transactions; (2) one customer joins two demo tenants through the hub and sees separate data in each; (3) deliver an order, confirm receipt and watch it close; (4) leave the order open and watch it auto-close.

## Deliverables (every phase)
For every phase, deliver: (1) a short plan and any assumptions, (2) folder/file tree of what you will add, (3) **complete code** for entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, (4) Next.js pages/components/hooks for that phase, (5) tests, (6) seed data, (7) a "how to run and verify" checklist. Do not skip files with "…". Keep within the architecture in Part A4.

## Notes
Depends on Phase 3 (order state machine) and uses the basic refund record from E11. The finance approval UI and ledger arrive in Phase 4.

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
