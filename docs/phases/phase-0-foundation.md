# Phase 0 — Foundation, Tenancy, Auth

## Read first
- `AGENTS.md`
- `docs/spec/00-context.md`
- `docs/spec/01-database.md`
- `docs/spec/02-api.md`
- `docs/spec/06-nonfunctional.md`
- `docs/spec/07-definition-of-done.md`

## Scope
Create the solution structure (A4), Docker Compose, Serilog, Swagger, global exception handling, `Result<T>`, `PagedResult<T>`, base entity/audit/soft-delete, `ITenantProvider`, host-based tenant resolution, `TenantDomains`, global query filters, `SaveChanges` stamping, Identity + JWT + refresh tokens, permission system and `[HasPermission]`, **global `CustomerAccounts` plus tenant-owned `Customers` memberships and customer auth with per-tenant sessions (A5b)**, seeding of permissions and default roles, audit log, platform tenant creation endpoint, and the **tenant isolation test suite**. Frontend: Next.js project, middleware tenant resolution, API client, auth flows, admin shell with permission-aware navigation, theming from `/store/config`.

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
