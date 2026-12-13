# IMPLEMENTATION_PROMPTS.md

Prompts to paste into Codex, in build order: Phase 0, 1, 2, 3, 3b, 4, 4b, 5, 6.

> **Provenance note.** Phase 6 is exactly as I gave it in chat. The chat text of my earlier Phase 1 to 5 replies was lost when the session was compacted and the container replaced, so I could not copy it back verbatim. Phases 0 to 5 are rebuilt from the phase files in `docs/phases/` and the spec: the kickoff prompts match the phase files, and each slice prompt is complete and paste-ready. They do the same job but the wording is not identical to what I sent earlier.

## How to use
1. One phase = one branch (`phase-N-name`) = one Codex task per step below. Start a fresh Codex task for each step so context stays clean.
2. Every phase below lists its steps in order: Gate, Kickoff, each Slice (with its own Audit and fix prompt), then Exit gate. Every step is a complete prompt you can paste as is. Never start a phase until the previous exit gate passes.
3. The shared templates (T1 to T5) are kept below for reference; the phase sections already have them filled in.

| Phase | File | Branch |
|---|---|---|
| 0 | `docs/phases/phase-0-foundation.md` | `phase-0-foundation` |
| 1 | `docs/phases/phase-1-catalog-storefront.md` | `phase-1-catalog-storefront` |
| 2 | `docs/phases/phase-2-cart-checkout-payments.md` | `phase-2-cart-checkout-payments` |
| 3 | `docs/phases/phase-3-orders-production-logistics.md` | `phase-3-orders-production-logistics` |
| 3b | `docs/phases/phase-3b-customer-portal.md` | `phase-3b-customer-portal` |
| 4 | `docs/phases/phase-4-finance-reports.md` | `phase-4-finance-reports` |
| 4b | `docs/phases/phase-4b-local-environment-and-demo-tenants.md` | `phase-4b-local-environment` |
| 5 | `docs/phases/phase-5-inventory-promotions-cms.md` | `phase-5-inventory-promotions-cms` |
| 6 | `docs/phases/phase-6-platform-hardening.md` | `phase-6-platform-hardening` |

---

# Shared templates (used in every phase)

## T1. Pre-phase gate (audit and fix the previous phases)
```text
Read AGENTS.md, docs/PHASES.md, the spec files and the phase files for every phase before [CURRENT PHASE].
Before any new work, audit the previous phases against their phase files, their checklists and docs/spec/07-definition-of-done.md:
1. Build with warnings as errors, apply migrations from scratch, run all tests including the tenant-isolation tests (A5 and the six A5b tests).
2. For each requirement in the earlier phases' Scope, mark Pass, Fail or Missing with evidence (file, endpoint, test or screen).
3. Write docs/audit/pre-[CURRENT PHASE]-audit.md.
Then fix every gap and error, re-run everything, and update the audit file. Do not start [CURRENT PHASE] until everything passes. Report and stop.
```

## T2. Kickoff (copied from each phase file)
```text
Read AGENTS.md and the spec files listed under "Read first" in [PHASE FILE].
Then do the "Scope" of this phase and nothing else.
Step 1: write a short plan, assumptions, and the file tree you will add. Stop and wait for my OK.
Step 2: after I approve, implement it completely (no "..." placeholders), run the build and tests, and fix any failures.
Step 3: report what you built, what you tested, and any spec items you could not meet.
```

## T3. Slice prompt
```text
Implement slice [SLICE NAME] of [PHASE FILE] only.
Follow AGENTS.md and the Architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

## T4. Audit and fix (end of every slice)
```text
Audit the slice you just built against [PHASE FILE], the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## T5. Phase exit gate
```text
Final gate for [PHASE FILE]:
1. Build with warnings as errors, apply migrations from scratch, run all tests including tenant-isolation tests.
2. Check every item in the Phase checklist of [PHASE FILE] and docs/spec/07-definition-of-done.md.
3. Log in as each seeded role for this phase and complete its stories; update docs/USER_STORY_COVERAGE.md honestly.
4. Write docs/audit/phase-[N]-exit.md with results and remaining gaps.
Fix what fails and repeat. Do not merge until I confirm.
```

---

# PHASE 0: Foundation, Tenancy, Auth

Branch: `phase-0-foundation` · File: `docs/phases/phase-0-foundation.md`

## Step 1: Gate

None for the first phase. Confirm the repo contains AGENTS.md and docs/spec/*, then go to the next step.

## Step 2: Kickoff (plan first, then wait for your OK)

```text
Read AGENTS.md and the spec files listed under "Read first" in docs/phases/phase-0-foundation.md.
Then do the "Scope" of this phase and nothing else.
Step 1: write a short plan, assumptions, and the file tree you will add. Stop and wait for my OK.
Step 2: after I approve, implement it completely (no "..." placeholders), run the build and tests, and fix any failures.
Step 3: report what you built, what you tested, and any spec items you could not meet.
```

## Step 3: Slice 0.1

```text
Implement slice 0.1 of docs/phases/phase-0-foundation.md only.
Scope of this slice: Solution structure, Docker Compose, Serilog, Swagger, global exception handling, Result<T> and PagedResult<T>, base entity with audit fields and soft delete.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 3b: Audit and fix slice 0.1

```text
Audit the slice you just built (0.1) against docs/phases/phase-0-foundation.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 4: Slice 0.2

```text
Implement slice 0.2 of docs/phases/phase-0-foundation.md only.
Scope of this slice: Tenancy: ITenantProvider, host-based resolution (host normalised, port ignored), TenantDomains, global query filters, SaveChanges stamping of TenantId, platform tenant creation endpoint.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 4b: Audit and fix slice 0.2

```text
Audit the slice you just built (0.2) against docs/phases/phase-0-foundation.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 5: Slice 0.3

```text
Implement slice 0.3 of docs/phases/phase-0-foundation.md only.
Scope of this slice: Identity and JWT with rotating refresh tokens, permission system and [HasPermission], permission and default role seeding, audit log.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 5b: Audit and fix slice 0.3

```text
Audit the slice you just built (0.3) against docs/phases/phase-0-foundation.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 6: Slice 0.4

```text
Implement slice 0.4 of docs/phases/phase-0-foundation.md only.
Scope of this slice: Global CustomerAccounts plus tenant-owned Customers and customer auth with per-tenant sessions (A5b).
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 6b: Audit and fix slice 0.4

```text
Audit the slice you just built (0.4) against docs/phases/phase-0-foundation.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 7: Slice 0.5

```text
Implement slice 0.5 of docs/phases/phase-0-foundation.md only.
Scope of this slice: Tenant isolation test suite (A5 and the six A5b tests).
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 7b: Audit and fix slice 0.5

```text
Audit the slice you just built (0.5) against docs/phases/phase-0-foundation.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 8: Slice 0.6

```text
Implement slice 0.6 of docs/phases/phase-0-foundation.md only.
Scope of this slice: Frontend: Next.js project, middleware tenant resolution, API client, auth flows, admin shell with permission-aware navigation, theming from /store/config.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 8b: Audit and fix slice 0.6

```text
Audit the slice you just built (0.6) against docs/phases/phase-0-foundation.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 9: Exit gate

```text
Final gate for docs/phases/phase-0-foundation.md:
1. Build with warnings as errors, apply migrations from scratch, run all tests including tenant-isolation tests.
2. Check every item in the Phase checklist of docs/phases/phase-0-foundation.md and docs/spec/07-definition-of-done.md.
3. Log in as each seeded role for this phase and complete its stories; update docs/USER_STORY_COVERAGE.md honestly.
4. Write docs/audit/phase-0-exit.md with results and remaining gaps.
Fix what fails and repeat. Do not merge until I confirm.
```

---

# PHASE 1: Business Setup and Catalog (+ storefront browsing)

Branch: `phase-1-catalog-storefront` · File: `docs/phases/phase-1-catalog-storefront.md`

## Step 1: Gate

```text
Read AGENTS.md, docs/PHASES.md, the spec files in docs/spec/ and the phase files for every phase before Phase 1.
Before any new work, audit the previous phases against their phase files, their checklists and docs/spec/07-definition-of-done.md:
1. Build with warnings as errors, apply migrations from scratch, run all tests including the tenant-isolation tests (A5 and the six A5b tests).
2. For each requirement in the earlier phases' Scope, mark Pass, Fail or Missing with evidence (file, endpoint, test or screen).
3. Write docs/audit/pre-phase-1-audit.md.
Then fix every gap and error, re-run everything, and update the audit file. Do not start Phase 1 until everything passes. Report and stop.
```

## Step 2: Kickoff (plan first, then wait for your OK)

```text
Read AGENTS.md and the spec files listed under "Read first" in docs/phases/phase-1-catalog-storefront.md.
Then do the "Scope" of this phase and nothing else.
Step 1: write a short plan, assumptions, and the file tree you will add. Stop and wait for my OK.
Step 2: after I approve, implement it completely (no "..." placeholders), run the build and tests, and fix any failures.
Step 3: report what you built, what you tested, and any spec items you could not meet.
```

## Step 3: Slice 1a

```text
Implement slice 1a of docs/phases/phase-1-catalog-storefront.md only.
Scope of this slice: Branches and setup: branches, opening hours, holidays, delivery zones and fees, time slots, capacity, plus their admin screens.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 3b: Audit and fix slice 1a

```text
Audit the slice you just built (1a) against docs/phases/phase-1-catalog-storefront.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 4: Slice 1b

```text
Implement slice 1b of docs/phases/phase-1-catalog-storefront.md only.
Scope of this slice: Categories and products with options: category tree, products, images, option groups and values (variety, colour, size), add-ons, product-to-categories many-to-many mapping, branch availability and price override, plus admin screens.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 4b: Audit and fix slice 1b

```text
Audit the slice you just built (1b) against docs/phases/phase-1-catalog-storefront.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 5: Slice 1c

```text
Implement slice 1c of docs/phases/phase-1-catalog-storefront.md only.
Scope of this slice: Storefront: home, /shop, /category/[slug] with multi-category and price filters, sort and search, and the product details page with variety, colour and size selection, live price quote and the pickup or delivery plus branch selector (A8b), including store/branches/options and store/delivery/quote.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 5b: Audit and fix slice 1c

```text
Audit the slice you just built (1c) against docs/phases/phase-1-catalog-storefront.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 6: Exit gate

```text
Final gate for docs/phases/phase-1-catalog-storefront.md:
1. Build with warnings as errors, apply migrations from scratch, run all tests including tenant-isolation tests.
2. Check every item in the Phase checklist of docs/phases/phase-1-catalog-storefront.md and docs/spec/07-definition-of-done.md.
3. Log in as each seeded role for this phase and complete its stories; update docs/USER_STORY_COVERAGE.md honestly.
4. Write docs/audit/phase-1-exit.md with results and remaining gaps.
Fix what fails and repeat. Do not merge until I confirm.
```

---

# PHASE 2: Cart, Checkout, Payments, Customer Accounts

Branch: `phase-2-cart-checkout-payments` · File: `docs/phases/phase-2-cart-checkout-payments.md`

## Step 1: Gate

```text
Read AGENTS.md, docs/PHASES.md, the spec files in docs/spec/ and the phase files for every phase before Phase 2.
Before any new work, audit the previous phases against their phase files, their checklists and docs/spec/07-definition-of-done.md:
1. Build with warnings as errors, apply migrations from scratch, run all tests including the tenant-isolation tests (A5 and the six A5b tests).
2. For each requirement in the earlier phases' Scope, mark Pass, Fail or Missing with evidence (file, endpoint, test or screen).
3. Write docs/audit/pre-phase-2-audit.md.
Then fix every gap and error, re-run everything, and update the audit file. Do not start Phase 2 until everything passes. Report and stop.
```

## Step 2: Kickoff (plan first, then wait for your OK)

```text
Read AGENTS.md and the spec files listed under "Read first" in docs/phases/phase-2-cart-checkout-payments.md.
Then do the "Scope" of this phase and nothing else.
Step 1: write a short plan, assumptions, and the file tree you will add. Stop and wait for my OK.
Step 2: after I approve, implement it completely (no "..." placeholders), run the build and tests, and fix any failures.
Step 3: report what you built, what you tested, and any spec items you could not meet.
```

## Step 3: Slice 2a

```text
Implement slice 2a of docs/phases/phase-2-cart-checkout-payments.md only.
Scope of this slice: Availability endpoint (lead time, capacity, holidays, slots) and cart (guest and signed-in, merge on login).
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 3b: Audit and fix slice 2a

```text
Audit the slice you just built (2a) against docs/phases/phase-2-cart-checkout-payments.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 4: Slice 2b

```text
Implement slice 2b of docs/phases/phase-2-cart-checkout-payments.md only.
Scope of this slice: Checkout and order creation with snapshots, per-tenant order numbering, capacity soft-reservation.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 4b: Audit and fix slice 2b

```text
Audit the slice you just built (2b) against docs/phases/phase-2-cart-checkout-payments.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 5: Slice 2c

```text
Implement slice 2c of docs/phases/phase-2-cart-checkout-payments.md only.
Scope of this slice: Payments: Paystack and Flutterwave through IPaymentGateway, bank transfer, deposit and part payment, webhooks with idempotency, receipts.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 5b: Audit and fix slice 2c

```text
Audit the slice you just built (2c) against docs/phases/phase-2-cart-checkout-payments.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 6: Slice 2d

```text
Implement slice 2d of docs/phases/phase-2-cart-checkout-payments.md only.
Scope of this slice: Visitor-to-customer flow (D2b: auth gate at checkout, cart merge, return to checkout), minimal customer dashboard (order list and detail with payments), public order tracking, email notification events.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 6b: Audit and fix slice 2d

```text
Audit the slice you just built (2d) against docs/phases/phase-2-cart-checkout-payments.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 7: Exit gate

```text
Final gate for docs/phases/phase-2-cart-checkout-payments.md:
1. Build with warnings as errors, apply migrations from scratch, run all tests including tenant-isolation tests.
2. Check every item in the Phase checklist of docs/phases/phase-2-cart-checkout-payments.md and docs/spec/07-definition-of-done.md.
3. Log in as each seeded role for this phase and complete its stories; update docs/USER_STORY_COVERAGE.md honestly.
4. Write docs/audit/phase-2-exit.md with results and remaining gaps.
Fix what fails and repeat. Do not merge until I confirm.
```

---

# PHASE 3: Order Management, Production, Collection, Logistics

Branch: `phase-3-orders-production-logistics` · File: `docs/phases/phase-3-orders-production-logistics.md`

## Step 1: Gate

```text
Read AGENTS.md, docs/PHASES.md, the spec files in docs/spec/ and the phase files for every phase before Phase 3.
Before any new work, audit the previous phases against their phase files, their checklists and docs/spec/07-definition-of-done.md:
1. Build with warnings as errors, apply migrations from scratch, run all tests including the tenant-isolation tests (A5 and the six A5b tests).
2. For each requirement in the earlier phases' Scope, mark Pass, Fail or Missing with evidence (file, endpoint, test or screen).
3. Write docs/audit/pre-phase-3-audit.md.
Then fix every gap and error, re-run everything, and update the audit file. Do not start Phase 3 until everything passes. Report and stop.
```

## Step 2: Kickoff (plan first, then wait for your OK)

```text
Read AGENTS.md and the spec files listed under "Read first" in docs/phases/phase-3-orders-production-logistics.md.
Then do the "Scope" of this phase and nothing else.
Step 1: write a short plan, assumptions, and the file tree you will add. Stop and wait for my OK.
Step 2: after I approve, implement it completely (no "..." placeholders), run the build and tests, and fix any failures.
Step 3: report what you built, what you tested, and any spec items you could not meet.
```

## Step 3: Slice 3a

```text
Implement slice 3a of docs/phases/phase-3-orders-production-logistics.md only.
Scope of this slice: Orders and state machine: order list, detail, timeline, assisted order entry, transitions, payment confirmation inbox.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 3b: Audit and fix slice 3a

```text
Audit the slice you just built (3a) against docs/phases/phase-3-orders-production-logistics.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 4: Slice 3b

```text
Implement slice 3b of docs/phases/phase-3-orders-production-logistics.md only.
Scope of this slice: Production: tickets and board, Daily Bake Sheet.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 4b: Audit and fix slice 3b

```text
Audit the slice you just built (3b) against docs/phases/phase-3-orders-production-logistics.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 5: Slice 3c

```text
Implement slice 3c of docs/phases/phase-3-orders-production-logistics.md only.
Scope of this slice: Collection: queue, checklist, print slip, sign-out.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 5b: Audit and fix slice 3c

```text
Audit the slice you just built (3c) against docs/phases/phase-3-orders-production-logistics.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 6: Slice 3d

```text
Implement slice 3d of docs/phases/phase-3-orders-production-logistics.md only.
Scope of this slice: Logistics: logistics board, riders, delivery proof, status notifications, and the role dashboards for Customer Service, Production, Collection, Logistics and Rider.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 6b: Audit and fix slice 3d

```text
Audit the slice you just built (3d) against docs/phases/phase-3-orders-production-logistics.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 7: Exit gate

```text
Final gate for docs/phases/phase-3-orders-production-logistics.md:
1. Build with warnings as errors, apply migrations from scratch, run all tests including tenant-isolation tests.
2. Check every item in the Phase checklist of docs/phases/phase-3-orders-production-logistics.md and docs/spec/07-definition-of-done.md.
3. Log in as each seeded role for this phase and complete its stories; update docs/USER_STORY_COVERAGE.md honestly.
4. Write docs/audit/phase-3-exit.md with results and remaining gaps.
Fix what fails and repeat. Do not merge until I confirm.
```

---

# PHASE 3b: Customer Portal and Multi-Tenant Customer Hub

Branch: `phase-3b-customer-portal` · File: `docs/phases/phase-3b-customer-portal.md`

## Step 1: Gate

*Pay special attention to the order state machine.*

```text
Read AGENTS.md, docs/PHASES.md, the spec files in docs/spec/ and the phase files for every phase before Phase 3b.
Before any new work, audit the previous phases against their phase files, their checklists and docs/spec/07-definition-of-done.md:
1. Build with warnings as errors, apply migrations from scratch, run all tests including the tenant-isolation tests (A5 and the six A5b tests).
2. For each requirement in the earlier phases' Scope, mark Pass, Fail or Missing with evidence (file, endpoint, test or screen).
3. Write docs/audit/pre-phase-3b-audit.md.
Then fix every gap and error, re-run everything, and update the audit file. Do not start Phase 3b until everything passes. Report and stop.
```

## Step 2: Kickoff (plan first, then wait for your OK)

```text
Read AGENTS.md and the spec files listed under "Read first" in docs/phases/phase-3b-customer-portal.md.
Then do the "Scope" of this phase and nothing else.
Step 1: write a short plan, assumptions, and the file tree you will add. Stop and wait for my OK.
Step 2: after I approve, implement it completely (no "..." placeholders), run the build and tests, and fix any failures.
Step 3: report what you built, what you tested, and any spec items you could not meet.
```

## Step 3: Slice 3b.1

```text
Implement slice 3b.1 of docs/phases/phase-3b-customer-portal.md only.
Scope of this slice: Dashboard overview, orders list and detail with the server-computed availableActions, live timeline and tracking.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 3b: Audit and fix slice 3b.1

```text
Audit the slice you just built (3b.1) against docs/phases/phase-3b-customer-portal.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 4: Slice 3b.2

```text
Implement slice 3b.2 of docs/phases/phase-3b-customer-portal.md only.
Scope of this slice: Cancellation quote, instant cancel, cancellation requests with the staff approval queue, change requests, reorder.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 4b: Audit and fix slice 3b.2

```text
Audit the slice you just built (3b.2) against docs/phases/phase-3b-customer-portal.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 5: Slice 3b.3

```text
Implement slice 3b.3 of docs/phases/phase-3b-customer-portal.md only.
Scope of this slice: Confirm receipt, report a problem, the auto-close job.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 5b: Audit and fix slice 3b.3

```text
Audit the slice you just built (3b.3) against docs/phases/phase-3b-customer-portal.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 6: Slice 3b.4

```text
Implement slice 3b.4 of docs/phases/phase-3b-customer-portal.md only.
Scope of this slice: Pay balance, retry payment, proof upload, unified transactions history with receipts, store credit (feature-flagged), using the basic refund record from E11.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 6b: Audit and fix slice 3b.4

```text
Audit the slice you just built (3b.4) against docs/phases/phase-3b-customer-portal.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 7: Slice 3b.5

```text
Implement slice 3b.5 of docs/phases/phase-3b-customer-portal.md only.
Scope of this slice: Addresses, special dates, preferences, reviews and support tickets; profile, security and privacy (export, leave business).
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 7b: Audit and fix slice 3b.5

```text
Audit the slice you just built (3b.5) against docs/phases/phase-3b-customer-portal.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 8: Slice 3b.6

```text
Implement slice 3b.6 of docs/phases/phase-3b-customer-portal.md only.
Scope of this slice: "My Cake Shops" hub with single-use 60-second SSO handoff.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 8b: Audit and fix slice 3b.6

```text
Audit the slice you just built (3b.6) against docs/phases/phase-3b-customer-portal.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 9: Slice 3b.7

```text
Implement slice 3b.7 of docs/phases/phase-3b-customer-portal.md only.
Scope of this slice: Tests: the A5b isolation tests and four Playwright journeys: (1) visitor builds a cart, registers at checkout, pays, sees the order on the dashboard, cancels it and sees the refund in transactions; (2) one customer joins two demo tenants through the hub and sees separate data; (3) deliver an order, confirm receipt and watch it close; (4) leave an order open and watch it auto-close.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 9b: Audit and fix slice 3b.7

```text
Audit the slice you just built (3b.7) against docs/phases/phase-3b-customer-portal.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 10: Exit gate

```text
Final gate for docs/phases/phase-3b-customer-portal.md:
1. Build with warnings as errors, apply migrations from scratch, run all tests including tenant-isolation tests.
2. Check every item in the Phase checklist of docs/phases/phase-3b-customer-portal.md and docs/spec/07-definition-of-done.md.
3. Log in as each seeded role for this phase and complete its stories; update docs/USER_STORY_COVERAGE.md honestly.
4. Write docs/audit/phase-3b-exit.md with results and remaining gaps.
Fix what fails and repeat. Do not merge until I confirm.
```

---

# PHASE 4: Finance and Reports

Branch: `phase-4-finance-reports` · File: `docs/phases/phase-4-finance-reports.md`

## Step 1: Gate

```text
Read AGENTS.md, docs/PHASES.md, the spec files in docs/spec/ and the phase files for every phase before Phase 4.
Before any new work, audit the previous phases against their phase files, their checklists and docs/spec/07-definition-of-done.md:
1. Build with warnings as errors, apply migrations from scratch, run all tests including the tenant-isolation tests (A5 and the six A5b tests).
2. For each requirement in the earlier phases' Scope, mark Pass, Fail or Missing with evidence (file, endpoint, test or screen).
3. Write docs/audit/pre-phase-4-audit.md.
Then fix every gap and error, re-run everything, and update the audit file. Do not start Phase 4 until everything passes. Report and stop.
```

## Step 2: Kickoff (plan first, then wait for your OK)

```text
Read AGENTS.md and the spec files listed under "Read first" in docs/phases/phase-4-finance-reports.md.
Then do the "Scope" of this phase and nothing else.
Step 1: write a short plan, assumptions, and the file tree you will add. Stop and wait for my OK.
Step 2: after I approve, implement it completely (no "..." placeholders), run the build and tests, and fix any failures.
Step 3: report what you built, what you tested, and any spec items you could not meet.
```

## Step 3: Slice 4.1

```text
Implement slice 4.1 of docs/phases/phase-4-finance-reports.md only.
Scope of this slice: Refund flow with approval UI (replacing the basic refund record from E11 where needed).
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 3b: Audit and fix slice 4.1

```text
Audit the slice you just built (4.1) against docs/phases/phase-4-finance-reports.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 4: Slice 4.2

```text
Implement slice 4.2 of docs/phases/phase-4-finance-reports.md only.
Scope of this slice: Expenses and cash-ups.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 4b: Audit and fix slice 4.2

```text
Audit the slice you just built (4.2) against docs/phases/phase-4-finance-reports.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 5: Slice 4.3

```text
Implement slice 4.3 of docs/phases/phase-4-finance-reports.md only.
Scope of this slice: Ledger entries generated from payments, refunds and expenses; reconciliation; tax summary; period lock.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 5b: Audit and fix slice 4.3

```text
Audit the slice you just built (4.3) against docs/phases/phase-4-finance-reports.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 6: Slice 4.4

```text
Implement slice 4.4 of docs/phases/phase-4-finance-reports.md only.
Scope of this slice: Report endpoints and screens (Part E18) with exports and branch filters.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 6b: Audit and fix slice 4.4

```text
Audit the slice you just built (4.4) against docs/phases/phase-4-finance-reports.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 7: Exit gate

```text
Final gate for docs/phases/phase-4-finance-reports.md:
1. Build with warnings as errors, apply migrations from scratch, run all tests including tenant-isolation tests.
2. Check every item in the Phase checklist of docs/phases/phase-4-finance-reports.md and docs/spec/07-definition-of-done.md.
3. Log in as each seeded role for this phase and complete its stories; update docs/USER_STORY_COVERAGE.md honestly.
4. Write docs/audit/phase-4-exit.md with results and remaining gaps.
Fix what fails and repeat. Do not merge until I confirm.
```

---

# PHASE 4b: Local Environment, Master Tenant and Demo Tenants

Branch: `phase-4b-local-environment` · File: `docs/phases/phase-4b-local-environment-and-demo-tenants.md`

## Step 1: Gate

*This is the most important gate: confirm Phases 0 to 4 are implemented, fix gaps, and have everything running locally for every role.*

```text
Read AGENTS.md, docs/PHASES.md, the spec files in docs/spec/ and the phase files for every phase before Phase 4b.
Before any new work, audit the previous phases against their phase files, their checklists and docs/spec/07-definition-of-done.md:
1. Build with warnings as errors, apply migrations from scratch, run all tests including the tenant-isolation tests (A5 and the six A5b tests).
2. For each requirement in the earlier phases' Scope, mark Pass, Fail or Missing with evidence (file, endpoint, test or screen).
3. Write docs/audit/pre-phase-4b-audit.md.
Then fix every gap and error, re-run everything, and update the audit file. Do not start Phase 4b until everything passes. Report and stop.
```

## Step 2: Kickoff (plan first, then wait for your OK)

```text
Read AGENTS.md and the spec files listed under "Read first" in docs/phases/phase-4b-local-environment-and-demo-tenants.md.
Then do the "Scope" of Phase 4b, one slice at a time, in the order under "Suggested slices".
For each slice: Step 1, write a short plan, assumptions and the file tree you will add, then stop and wait for my OK.
Step 2: after I approve, implement it completely (no "..." placeholders), run the build and tests, and fix any failures.
Step 3: report what you built, what you tested, and anything in the spec you could not meet.
In slice 4b.7, actually start Docker, the API and the web app, open the Swagger page and the three hosts, and give me the URLs and screenshots.
```

## Step 3: Slice 4b.1

```text
Implement slice 4b.1 of docs/phases/phase-4b-local-environment-and-demo-tenants.md only.
Scope of this slice: Database and settings: Docker SQL Server, visible appsettings.json and appsettings.Development.json with all parameters, docs/CONFIGURATION.md, scripts/dev-up, scripts/db-update.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 3b: Audit and fix slice 4b.1

```text
Audit the slice you just built (4b.1) against docs/phases/phase-4b-local-environment-and-demo-tenants.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 4: Slice 4b.2

```text
Implement slice 4b.2 of docs/phases/phase-4b-local-environment-and-demo-tenants.md only.
Scope of this slice: Master tenant and domains: localhost as the master tenant (IsMaster), demo tenants xyz.localhost and abc.localhost as subdomains.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 4b: Audit and fix slice 4b.2

```text
Audit the slice you just built (4b.2) against docs/phases/phase-4b-local-environment-and-demo-tenants.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 5: Slice 4b.3

```text
Implement slice 4b.3 of docs/phases/phase-4b-local-environment-and-demo-tenants.md only.
Scope of this slice: Master tenant UI: Super Admin login landing page and /platform dashboard with a minimal console (tenants, domains) and navigation; later items marked "Coming in Phase 6".
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 5b: Audit and fix slice 4b.3

```text
Audit the slice you just built (4b.3) against docs/phases/phase-4b-local-environment-and-demo-tenants.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 6: Slice 4b.4

```text
Implement slice 4b.4 of docs/phases/phase-4b-local-environment-and-demo-tenants.md only.
Scope of this slice: Tenant seed data and storefronts: categories, products per category, branches, options, so each tenant storefront lists its own products.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 6b: Audit and fix slice 4b.4

```text
Audit the slice you just built (4b.4) against docs/phases/phase-4b-local-environment-and-demo-tenants.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 7: Slice 4b.5

```text
Implement slice 4b.5 of docs/phases/phase-4b-local-environment-and-demo-tenants.md only.
Scope of this slice: Users and credentials: test users for every role in each tenant (<role>@<tenant>.test, dev password Test@12345!), superadmin@master.test, shared.customer@example.test, TESTCREDENTIALS.md, scripts/verify-credentials.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 7b: Audit and fix slice 4b.5

```text
Audit the slice you just built (4b.5) against docs/phases/phase-4b-local-environment-and-demo-tenants.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 8: Slice 4b.6

```text
Implement slice 4b.6 of docs/phases/phase-4b-local-environment-and-demo-tenants.md only.
Scope of this slice: Role walkthrough tests and docs/USER_STORY_COVERAGE.md (Phase 5 and 6 stories listed as "Not yet built").
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 8b: Audit and fix slice 4b.6

```text
Audit the slice you just built (4b.6) against docs/phases/phase-4b-local-environment-and-demo-tenants.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 9: Slice 4b.7

```text
Implement slice 4b.7 of docs/phases/phase-4b-local-environment-and-demo-tenants.md only.
Scope of this slice: Run, open and document: start Docker, the API (Swagger) and the web app, open the master host and both storefronts, save screenshots in docs/screenshots/.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 9b: Audit and fix slice 4b.7

```text
Audit the slice you just built (4b.7) against docs/phases/phase-4b-local-environment-and-demo-tenants.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 10: Whole-system audit, fix and run (4b)

```text
Check all phases (0 to 4) against their phase files and docs/USER_STORY_COVERAGE.md and confirm every requirement is implemented before we call Phase 4b done.
If there is any gap, fix all gaps and errors.
Then make sure the frontend and backend run properly locally across all user roles: start everything with scripts/dev-up, run scripts/verify-credentials, log in as every role on localhost, xyz.localhost and abc.localhost, and complete each role's primary stories.
Write the results to docs/audit/phase-4b-exit.md, including screenshots, and list anything still failing. Do not merge until I confirm.
```

## Step 11: Exit gate

```text
Final gate for docs/phases/phase-4b-local-environment-and-demo-tenants.md:
1. Build with warnings as errors, apply migrations from scratch, run all tests including tenant-isolation tests.
2. Check every item in the Phase checklist of docs/phases/phase-4b-local-environment-and-demo-tenants.md and docs/spec/07-definition-of-done.md.
3. Log in as each seeded role for this phase and complete its stories; update docs/USER_STORY_COVERAGE.md honestly.
4. Write docs/audit/phase-4b-exit.md with results and remaining gaps.
Fix what fails and repeat. Do not merge until I confirm.
```

---

# PHASE 5: Inventory, Promotions, Reviews, CMS, Notifications

Branch: `phase-5-inventory-promotions-cms` · File: `docs/phases/phase-5-inventory-promotions-cms.md`

## Step 1: Gate

*Run scripts/dev-up and scripts/verify-credentials as part of it.*

```text
Read AGENTS.md, docs/PHASES.md, the spec files in docs/spec/ and the phase files for every phase before Phase 5.
Before any new work, audit the previous phases against their phase files, their checklists and docs/spec/07-definition-of-done.md:
1. Build with warnings as errors, apply migrations from scratch, run all tests including the tenant-isolation tests (A5 and the six A5b tests).
2. For each requirement in the earlier phases' Scope, mark Pass, Fail or Missing with evidence (file, endpoint, test or screen).
3. Write docs/audit/pre-phase-5-audit.md.
Then fix every gap and error, re-run everything, and update the audit file. Do not start Phase 5 until everything passes. Report and stop.
```

## Step 2: Kickoff (plan first, then wait for your OK)

```text
Read AGENTS.md and the spec files listed under "Read first" in docs/phases/phase-5-inventory-promotions-cms.md.
Then do the "Scope" of this phase and nothing else.
Step 1: write a short plan, assumptions, and the file tree you will add. Stop and wait for my OK.
Step 2: after I approve, implement it completely (no "..." placeholders), run the build and tests, and fix any failures.
Step 3: report what you built, what you tested, and any spec items you could not meet.
```

## Step 3: Slice 5.1

```text
Implement slice 5.1 of docs/phases/phase-5-inventory-promotions-cms.md only.
Scope of this slice: Inventory: ingredients, stock, suppliers, purchase orders, stock transfers, wastage, recipes.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 3b: Audit and fix slice 5.1

```text
Audit the slice you just built (5.1) against docs/phases/phase-5-inventory-promotions-cms.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 4: Slice 5.2

```text
Implement slice 5.2 of docs/phases/phase-5-inventory-promotions-cms.md only.
Scope of this slice: Promotions: coupons and their checkout integration.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 4b: Audit and fix slice 5.2

```text
Audit the slice you just built (5.2) against docs/phases/phase-5-inventory-promotions-cms.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 5: Slice 5.3

```text
Implement slice 5.3 of docs/phases/phase-5-inventory-promotions-cms.md only.
Scope of this slice: Reviews and complaints (customer side from Phase 3b plus the staff moderation queue).
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 5b: Audit and fix slice 5.3

```text
Audit the slice you just built (5.3) against docs/phases/phase-5-inventory-promotions-cms.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 6: Slice 5.4

```text
Implement slice 5.4 of docs/phases/phase-5-inventory-promotions-cms.md only.
Scope of this slice: CMS: pages, banners, FAQs, blog.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 6b: Audit and fix slice 5.4

```text
Audit the slice you just built (5.4) against docs/phases/phase-5-inventory-promotions-cms.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 7: Slice 5.5

```text
Implement slice 5.5 of docs/phases/phase-5-inventory-promotions-cms.md only.
Scope of this slice: Notifications: SMS and WhatsApp providers, templates editor.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 7b: Audit and fix slice 5.5

```text
Audit the slice you just built (5.5) against docs/phases/phase-5-inventory-promotions-cms.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 8: Slice 5.6

```text
Implement slice 5.6 of docs/phases/phase-5-inventory-promotions-cms.md only.
Scope of this slice: Scheduled jobs: birthday reminders, review requests, low-stock alerts, unpaid-order expiry.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 8b: Audit and fix slice 5.6

```text
Audit the slice you just built (5.6) against docs/phases/phase-5-inventory-promotions-cms.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 9: Slice 5.7

```text
Implement slice 5.7 of docs/phases/phase-5-inventory-promotions-cms.md only.
Scope of this slice: Demo data and credentials: extend the demo seed for both tenants (ingredients, suppliers, recipes, stock, coupons, banners, FAQs, pages, reviews), make the Store Keeper and Marketing test users able to complete their stories, add new settings to appsettings.json and docs/CONFIGURATION.md, update TESTCREDENTIALS.md and docs/USER_STORY_COVERAGE.md, and re-run the Phase 4b walkthrough tests.
Follow AGENTS.md and the architecture rules (Controller to Service to DbContext, TenantId on every tenant entity, global query filters, ownership from the JWT only).
Include: entities, EF configurations, migrations, DTOs, validators, services, controllers, DI registration, Next.js pages, components and hooks, tests (including tenant-isolation tests for new entities), seed data and a how-to-run-and-verify checklist. No "..." placeholders.
Run the build and tests and fix failures. Update docs/USER_STORY_COVERAGE.md for the stories this slice covers.
Report what you built, what you tested and anything you could not meet. Stop.
```

### Step 9b: Audit and fix slice 5.7

```text
Audit the slice you just built (5.7) against docs/phases/phase-5-inventory-promotions-cms.md, the related user stories in docs/spec/05-user-stories.md and docs/spec/07-definition-of-done.md.
List each requirement as Pass, Fail or Missing with evidence. Fix every Fail and Missing item, re-run the build and all tests, and repeat until everything passes. Do not move on with known gaps. Report the final table.
```

## Step 10: Exit gate

```text
Final gate for docs/phases/phase-5-inventory-promotions-cms.md:
1. Build with warnings as errors, apply migrations from scratch, run all tests including tenant-isolation tests.
2. Check every item in the Phase checklist of docs/phases/phase-5-inventory-promotions-cms.md and docs/spec/07-definition-of-done.md.
3. Log in as each seeded role for this phase and complete its stories; update docs/USER_STORY_COVERAGE.md honestly.
4. Write docs/audit/phase-5-exit.md with results and remaining gaps.
Fix what fails and repeat. Do not merge until I confirm.
```

---

# PHASE 6: Platform Console, Hardening, Deployment

*(These are the prompts exactly as given in chat.)*

Run these in order, one Codex task each, on a branch `phase-6-platform-hardening`. Phase 4b already built a minimal console, so Phase 6 completes it and replaces the "Coming in Phase 6" menu items. Hardening must not break `localhost` and `*.localhost`.

## Step 0: Gate before starting

```text
Read AGENTS.md, docs/PHASES.md, docs/spec/00-context.md, docs/spec/04-modules.md, docs/spec/06-nonfunctional.md, docs/spec/07-definition-of-done.md, docs/phases/phase-6-platform-hardening.md, docs/phases/phase-4b-local-environment-and-demo-tenants.md and docs/USER_STORY_COVERAGE.md.

Before any Phase 6 work, audit Phases 0 to 5 against their phase files and checklists:
1. Run scripts/dev-up, build with warnings as errors, apply migrations from scratch, run all tests including the tenant-isolation tests (A5 and the six A5b tests).
2. Log in as every seeded role on localhost, xyz.localhost and abc.localhost (use scripts/verify-credentials) and complete each role's main stories.
3. Write docs/audit/phase-6-pre-audit.md: each requirement as Pass, Fail or Missing with evidence.
Then fix every gap and error you found, re-run everything, and update the audit file. Do not start Phase 6 until all earlier phases pass. Report the result and stop.
```

## Step 1: Plan

```text
Read the files listed in docs/phases/phase-6-platform-hardening.md ("Read first") plus the Notes section.
Do not write code yet. Produce a plan with these slices and the file tree for each, then wait for my OK:
6.1 Tenant onboarding wizard and domain verification
6.2 Impersonation with audit, audit log viewer, platform users
6.3 Feature flags and plans, enforced in the API and UI
6.4 Security hardening (rate limiting, CORS, cookies, headers, uploads, secrets) and a security checklist
6.5 Performance pass (indexes, caching, ISR) and a storefront load test
6.6 Observability, system health, backups
6.7 CI/CD and production deployment guidance
6.8 Final regression and exit gate
List assumptions and decisions you need from me (for example Azure App Service or Kubernetes, which DNS or SSL approach, plan names and limits).
```

## Step 2: Slice 6.1, onboarding wizard and domain verification

```text
Implement slice 6.1 only, on the master tenant console (localhost, /platform, Super Admin only).
- Tenant onboarding wizard: business details, owner admin user, branding (logo, colours), first branch, default settings (currency, time zone, cut-off, auto-close), domain, plan, review and create. Saves progress as Pending setup, idempotent, with validation per step.
- Domain management: add a custom domain, show the DNS record to create, a verify action that checks DNS, statuses Unverified, Verified, SSL pending, SSL active. Never expose the verification of one tenant's domain to another. Host normalisation and port-ignore rules stay as in A5.
- Replace the "Coming in Phase 6" entries that belong to this slice.
- Tests: wizard happy path and resume, duplicate-domain rejection, a tenant host cannot reach /platform/**, new tenant is isolated from xyz and abc.
- Local dev: creating a tenant with a *.localhost subdomain must work without DNS.
- Update the seed, TESTCREDENTIALS.md, docs/CONFIGURATION.md and docs/USER_STORY_COVERAGE.md.
Run build and tests, run the app, create a test tenant through the wizard and open its storefront. Report and stop.
```

## Step 3: Slice 6.2, impersonation, audit logs, platform users

```text
Implement slice 6.2 only.
- Impersonation: Super Admin (and only roles you justify) can "view as" a tenant admin with a mandatory reason, a time limit, a visible banner on every screen ("You are impersonating ..., End session"), no access to change passwords or payment secrets, and every action tagged with both the real and the impersonated user.
- Audit log: append-only records for sensitive actions (impersonation, tenant suspend, domain change, role change, refund, period lock, feature-flag change). Viewer on the console with filters by tenant, actor, action and date, export to CSV. No PII beyond what is needed.
- Platform users: invite, suspend and role-assign Super Admin and Platform Support, with the permission differences defined in 04-modules.md.
- Tests: impersonation reason required, expiry, audit written for every action, tenant admins cannot see platform audit logs, audit rows cannot be edited or deleted.
- Update seed, credentials, coverage and config docs. Run and report.
```

## Step 4: Slice 6.3, feature flags and plans

```text
Implement slice 6.3 only.
- Plans (optional per the spec, keep simple): name, limits (branches, staff users, products), feature set, status. Assign a plan per tenant.
- Feature flags: platform-defined flags (store credit, guest checkout, reviews, promotions, SMS, WhatsApp, and others in the spec) with a default, a per-plan value and a per-tenant override. One service resolves effective flags; cache it per tenant with invalidation on change.
- Enforce in the API (reject with a clear error) and in the UI (hide or show with an upgrade message). Never rely on the UI alone.
- Limits are enforced when creating branches, staff users and products, with friendly messages.
- Tests: flag off blocks the endpoint, override beats plan, plan limit blocks creation, flag change in tenant A never affects tenant B, cache invalidates.
- Console screens: plans list and editor, flags matrix, per-tenant overrides. Update seed, credentials, coverage and config docs. Run and report.
```

## Step 5: Slice 6.4, security hardening

```text
Implement slice 6.4 only, following the Security and Tenant safety lines in docs/spec/06-nonfunctional.md.
- Rate limiting: login, OTP request and verify, password reset, checkout, and public tracking, per account, IP and tenant, returning 429 with Retry-After. Make limits configurable in appsettings and relaxed in Development.
- CORS: strict allow-list built from the tenant domains table (not wildcard), with localhost and *.localhost allowed only in Development.
- Cookies and sessions: host-only, HttpOnly, Secure outside Development, SameSite, CSRF protection for cookie flows, refresh token rotation and reuse detection.
- Security headers (CSP, HSTS, X-Content-Type-Options, frame protection, referrer policy) on the API and Next.js.
- Upload validation (type, size, content sniffing) and the antivirus hook; webhook signature verification and replay protection for the payment gateway.
- Secrets: nothing real in appsettings; confirm user-secrets, environment variables or vault only; no PII in logs.
- No account enumeration on sign-in, registration and password reset.
- Write docs/SECURITY_CHECKLIST.md (OWASP ASVS L2 style): each item with Pass, Fail, or N/A and the evidence. Fix every Fail.
- Tests: rate-limit tests, CORS tests, cross-tenant token reuse, CSRF, header checks.
- Confirm the local setup (localhost, xyz.localhost, abc.localhost) still works for all roles by running scripts/verify-credentials. Report and stop.
```

## Step 6: Slice 6.5, performance and load test

```text
Implement slice 6.5 only, against the targets in docs/spec/06-nonfunctional.md (storefront product list under 300 ms server time at p95 for 10k products per tenant).
- Seed a performance dataset (10k products per tenant for a test tenant only, behind a flag, not in the normal demo seed).
- Review query plans for the storefront list, filters, search, orders list and reports. Add composite indexes starting with TenantId where it helps, via migrations. Remove N+1 queries (add a test that counts queries per request).
- Caching: output or memory cache for catalogue and settings with tenant-scoped keys and invalidation on change; Next.js ISR or revalidation for storefront pages with on-demand revalidate after catalogue edits. Prove cache keys cannot leak between tenants (test).
- Add a k6 (or equivalent) load-test script under /load-tests for browse, filter, product page and add to cart, with thresholds, plus a README on how to run it.
- Record before and after timings in docs/PERFORMANCE.md. Report and stop.
```

## Step 7: Slice 6.6, observability, system health, backups

```text
Implement slice 6.6 only.
- Structured logging with correlation ID, TenantId and UserId on every request; no PII. Error tracking hook (provider configurable).
- Health endpoints: liveness and readiness (database, storage, payment gateway reachability, queue/Hangfire, notification provider). Platform console "System health" page showing these, plus per-tenant job failures and recent errors.
- Notification resilience: retry with backoff and graceful degradation when a provider is down; a failed-job view for the Super Admin.
- Backups: scripts and documentation for daily SQL Server backups, retention, and a tested restore into a scratch database; write docs/RUNBOOK.md (backup, restore, rotate secrets, rotate keys, tenant data export and delete for NDPR/GDPR).
- Tests for health endpoints and the retry logic. Report and stop.
```

## Step 8: Slice 6.7, CI/CD and deployment

```text
Implement slice 6.7 only, using the deployment target I confirmed in the plan.
- GitHub Actions: build with warnings as errors, unit and integration tests, tenant-isolation tests as a required check, lint, TypeScript typecheck, migration check (apply from scratch and check there are no pending model changes), Docker image build, and dependency and secret scanning.
- Production Dockerfiles (API and Next.js, non-root, small images), docker-compose.prod example, and deployment guidance for [Azure App Service / Kubernetes] including: wildcard and custom domain routing to a single Next.js and API deployment, SSL, environment variables and secrets, running migrations safely on deploy, health probes, zero-downtime strategy, rollback.
- Write docs/DEPLOYMENT.md and update docs/CONFIGURATION.md and .env.example.
- Do not commit any real secrets. Report and stop.
```

## Step 9: Slice 6.8, final regression and exit gate

```text
Final gate for Phase 6 (and the whole system). Do all of this, fix what fails, and re-run until clean:
1. Build with warnings as errors, apply migrations from scratch, run all unit, integration, tenant-isolation and Playwright e2e tests.
2. Run scripts/dev-up, then scripts/verify-credentials, and log in as every role on localhost, xyz.localhost and abc.localhost. Complete each role's primary stories and update docs/USER_STORY_COVERAGE.md (no story left as "Not yet built" unless the spec says it is out of scope).
3. Re-check docs/SECURITY_CHECKLIST.md, docs/PERFORMANCE.md and the Definition of Done in docs/spec/07-definition-of-done.md.
4. Confirm every "Coming in Phase 6" label is gone from the console.
5. Update README.md, AGENTS.md, docs/PHASES.md, TESTCREDENTIALS.md, docs/CONFIGURATION.md.
6. Write docs/audit/phase-6-exit.md with the results and any remaining known gaps.
Open the three hosts in the browser, take screenshots, and report. Do not merge until I confirm.
```

### Tips for Phase 6
- If Codex runs long, say "continue the same slice" and don't start a new one until it reports.
- Slice 6.4 is the one most likely to break local logins (cookies, CORS, rate limits), which is why it ends with `verify-credentials`.
- Decide Azure versus Kubernetes before Step 1. It changes only Step 8.

---

# Appendix: UI refresh prompts (optional, after the designs exist)

Design prompts for Google Stitch are in `customer-screens-design-prompts.md`. To apply the Stitch output to the app, use this per-screen prompt with the files in `docs/design/<screen>/`:

```text
Update the [Storefront listing] to match the new design.
Reference: docs/design/storefront/listing/ (screen.png first, then design.md, then screen.html for layout hints).
Follow docs/design/DESIGN_RULES.md.
Keep all existing data, filters, URL state and tests working.
First list the differences between the current page and the design, then implement.
Run lint, typecheck and tests. Take desktop and mobile Playwright screenshots of the result and compare them with screen.png. List anything that still differs and why.
```
