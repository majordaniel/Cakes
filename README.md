# Cake & Pastry Platform: spec and build prompts

Multi-tenant e-commerce and operations platform for cake and pastry businesses (Next.js, ASP.NET Core, SQL Server).

## Contents
- `AGENTS.md`: instructions Codex reads automatically
- `docs/spec/`: the specification, split by topic
- `docs/SPEC.md`: the same spec as one file
- `docs/phases/`: one prompt file per build phase
- `docs/PHASES.md`: the build order

## Using it with Codex
1. Create a repo, copy these files in, and commit: `git init && git add . && git commit -m "Add spec"`.
2. Install and sign in: `npm i -g @openai/codex`, then run `codex`.
3. Start with Phase 0: `git checkout -b phase-0`, run `codex`, and paste the **Kickoff prompt** from `docs/phases/phase-0-foundation.md`.
4. Approve the plan, let it implement, then run the build and tests yourself.
5. Merge, then repeat for the next phase in `docs/PHASES.md`.

Section IDs (A5b, A8c, C1b, D2b, E6b, F13b ...) are global across the spec files.

## Run it locally (after Phase 4b)
1. Copy `.env.example` to `.env`.
2. Run `scripts/dev-up` (`.sh` or `.ps1`). It starts SQL Server in Docker, applies migrations, seeds the demo data, and starts the API and the web app.
3. Open:
   - Swagger: `http://localhost:5080/swagger`
   - Master tenant (Super Admin login): `http://localhost:3000`
   - Demo storefronts: `http://xyz.localhost:3000` and `http://abc.localhost:3000`
4. Log in with the accounts in `TESTCREDENTIALS.md` (development only).
5. See `docs/CONFIGURATION.md` for every setting and `docs/USER_STORY_COVERAGE.md` for what is verified.

If `xyz.localhost` does not resolve in your browser, add `127.0.0.1 xyz.localhost abc.localhost` to your hosts file.
