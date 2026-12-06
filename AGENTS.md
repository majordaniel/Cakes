# Project: Multi-tenant cake & pastry commerce and operations platform

UI work must follow docs/design/DESIGN_RULES.md

The spec is the source of truth. Always read the files named in the phase file you are given.

## Where things are
- `docs/spec/00-context.md`  Part A: business context, stack, architecture, multi-tenancy (A5), customer identity (A5b), roles, order lifecycle (A8, A8b, A8c), assumptions
- `docs/spec/01-database.md` MSSQL design (Part B)
- `docs/spec/02-api.md`      API design (Part C)
- `docs/spec/03-frontend.md` Next.js design, visitor-to-customer flow (D2b), customer dashboard (D2c)
- `docs/spec/04-modules.md`  Module rules (Part E)
- `docs/spec/05-user-stories.md` User stories by role (Part F)
- `docs/spec/06-nonfunctional.md` Security, performance, DevEx, testing (Part G)
- `docs/spec/07-definition-of-done.md` Done criteria (Part I)
- `docs/phases/`  One file per build phase; `docs/PHASES.md` gives the order
- `docs/SPEC.md`  Same spec in a single file

## Stack
- API: ASP.NET Core (.NET 8+), Controller -> Service -> AppDbContext only. No repository layer, no MediatR/CQRS.
- Database: SQL Server, EF Core code-first migrations.
- Web: Next.js (App Router, TypeScript, Tailwind, shadcn/ui, TanStack Query, React Hook Form + Zod).
- Solution layout: `src/CakeShop.Domain`, `CakeShop.Application`, `CakeShop.Infrastructure`, `CakeShop.Api`, `tests/`.

## Non-negotiables
- Every tenant-owned entity implements `ITenantEntity` and has a global query filter (A5). `CustomerAccounts` and platform tables are the only non-tenant entities (A5b allow-list).
- Controllers are thin: no business logic and no `DbContext` in controllers. Services hold the logic and use `AppDbContext` directly.
- DTOs only; never expose entities. Money is `decimal(18,2)`. All code is async with `CancellationToken`.
- Customer endpoints take `TenantId` and `CustomerId` from the JWT, never from the request; foreign resources return 404.
- Order status changes go through the state machine in `OrderService` and write `OrderStatusHistory` and the audit log.
- Prices and names are snapshotted on order items.

## How to work
- Work only on the phase you are told to work on. Do not start the next phase.
- First write a plan and file tree and wait for approval, then implement.
- Write complete code, no "..." placeholders. Add tests for services, controllers and tenant isolation.
- Before saying a task is done, run: `dotnet build -warnaserror`, `dotnet test`, and in the web app `npm run lint` and `npm test`.
- If the spec is ambiguous, use the defaults in A9 and state the assumption. If it contradicts itself, stop and ask.

## Local environment (Phase 4b)
- Hosts: `localhost` = master tenant (Super Admin login, then `/platform`), `xyz.localhost` and `abc.localhost` = demo tenants (storefront at `/`, staff at `/admin`, customers at `/account`). Ports: web 3000, API 5080, Swagger at `http://localhost:5080/swagger`, SQL Server in Docker on 1433.
- Every setting lives visibly in `appsettings.json` / `appsettings.Development.json` with dev values only. Never commit real secrets. See `docs/CONFIGURATION.md`.
- Seeding runs only in Development and must be idempotent. Test emails end in `.test`; the shared dev password is in `TESTCREDENTIALS.md`, which is for development only and must be kept in sync with the seed.
- Phases 5 and 6 extend the demo seed and keep `TESTCREDENTIALS.md`, `docs/CONFIGURATION.md` and the coverage file in sync.
- Never fake a passing result. Record real status per user story in `docs/USER_STORY_COVERAGE.md`.
- Details: `docs/spec/00-context.md` A10 and `docs/phases/phase-4b-local-environment-and-demo-tenants.md`.
