# Phase 2 — Cart, Checkout, Payments, Customer Accounts

## Read first
- `AGENTS.md`
- `docs/spec/00-context.md`
- `docs/spec/01-database.md`
- `docs/spec/02-api.md`
- `docs/spec/03-frontend.md`
- `docs/spec/04-modules.md`
- `docs/spec/07-definition-of-done.md`

## Scope
Availability endpoint (lead time, capacity, holidays, slots), cart (guest + user, merge), checkout, order creation with snapshots, per-tenant order numbering, capacity soft-reservation, Paystack/Flutterwave plus bank transfer plus deposit/part payment, webhooks with idempotency, receipts, **the visitor-to-customer flow (D2b: auth gate at checkout, cart merge, return to checkout)**, a **minimal customer dashboard** (order list and detail with payments, so a newly placed order is visible immediately), public order tracking, notification events (email first).

## Deliverables (every phase)
For every phase, deliver: (1) a short plan and any assumptions, (2) folder/file tree of what you will add, (3) **complete code** for entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, (4) Next.js pages/components/hooks for that phase, (5) tests, (6) seed data, (7) a "how to run and verify" checklist. Do not skip files with "…". Keep within the architecture in Part A4.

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
