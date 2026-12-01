# Beauty Salon: project guide for Claude Code

Web rewrite of a WinForms salon app. Learning project that follows a full team process (sprints, PRs, CI/CD).
Read `README.md` for the overview and `docs/MODERNIZATION_PLAN.md` + `docs/adr/` for design decisions.

## Layout
- `src/BeautySalon.Domain`: entities and business rules. **No** EF Core / ASP.NET / Npgsql references (architecture tests enforce it).
- `src/BeautySalon.Infrastructure`: EF Core `AppDbContext`, configurations, migrations, Identity, `DbInitializer` (seed/demo data).
- `src/BeautySalon.Api`: minimal-API endpoints as vertical slices in `Features/<Module>/` (`*Contracts.cs` + `*Endpoints.cs`), auth policies in `Auth/Policies.cs`, SignalR hub.
- `src/BeautySalon.LegacyImport`: one-off CLI that imports the old app's SQL dump (logic in `Infrastructure/LegacyImport`, ADR 0010, `docs/go-live.md`).
- `frontend/`: Angular 22. `src/app/core` (auth, http), `layout/` (shell), `features/<module>/` (models, `*-api.ts`, pages, dialogs), `shared/`.
- `tests/`: `UnitTests` (domain), `IntegrationTests` (real PostgreSQL via `ApiFactory`), `ArchitectureTests`.
- `legacy/`: old app, reference only. Don't modify it except for security fixes.

## Commands
```bash
dotnet build                                   # warnings are errors
dotnet format --verify-no-changes              # CI fails on formatting
dotnet test                                    # needs Docker (Testcontainers) or TEST_DATABASE_URL
cd frontend && npm test && npm run lint && npm run format:check && npx ng build
```
No Docker? `export TEST_DATABASE_URL="Host=localhost;Username=salon;Password=salon_dev_password;Database=postgres"` (see the `run-app` skill to start a local PostgreSQL).

## Rules that matter
- Business rules live in the domain (throw `DomainException(code, message)`; the API maps it to 400 with `code`). Endpoints orchestrate; components display.
- Every mutating endpoint has a permission policy; updates take a `version` (optimistic concurrency via `xmin`).
- Store instants as UTC; the API speaks salon-local date/time via `SalonTimeZone` (ADR 0006). Npgsql rejects non-UTC `DateTimeOffset`.
- Money is `decimal` / `numeric(12,2)`. Snapshot prices/names on records that must not change later (appointments, invoices).
- Archive instead of delete for customers, staff, services.
- Angular: standalone components, signals, `OnPush`, reactive forms mirroring server rules, global list styles in `styles.scss`.
- UI changes must be checked at desktop **and** phone width (see the `verify` skill).
- Never commit secrets (`docs/security.md`). Conventional Commits. Default branch is `master`.

## Skills in this repo (`.claude/skills/`)
`run-app` · `verify` · `add-feature` · `db-migration` · `sprint` · `release`. See `docs/claude-code.md` for how to use them.
