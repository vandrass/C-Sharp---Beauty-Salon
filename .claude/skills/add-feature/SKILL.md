---
name: add-feature
description: Implement a backlog story end to end in this codebase (domain rule, persistence, API endpoint, Angular page, tests, docs) following the project's vertical-slice conventions. Use when asked to build a feature, user story or new module.
---

# Add a feature (vertical slice)

Work outside-in from the story's acceptance criteria (`docs/backlog.md` or the GitHub issue), but implement
inside-out. Use an existing module as the template: **Customers** for simple CRUD, **Staff** for nested editors,
**Scheduling** for cross-aggregate rules.

## 1. Domain (`src/BeautySalon.Domain/<Module>/`)
- `sealed class X : Entity` with private setters, a static `Create(..., TimeProvider clock)`, intention-revealing methods
  (`Archive`, `Reschedule`...). Validate with `Guard.*` and throw `DomainException("x.rule_name", "Readable message.")`.
- Rules spanning aggregates go in a static domain service (see `Scheduling/BookingRules.cs`).
- Unit tests in `tests/BeautySalon.UnitTests/<Module>/` with `FixedClock`; cover every error code.

## 2. Persistence (`src/BeautySalon.Infrastructure/Persistence/`)
- `Configurations/XConfiguration.cs`: table name, `IsRowVersion()` on `Version`, max lengths from the entity's
  constants, `HasPrecision(12, 2)` for money, indexes, check constraints, FKs with `DeleteBehavior.Restrict`.
- Add the `DbSet` to `AppDbContext`, then follow the `db-migration` skill.
- Demo data (optional) in `DbInitializer`, only when `Seed:DemoData` is on.

## 3. API (`src/BeautySalon.Api/Features/<Module>/`)
- `XContracts.cs`: response records with `static From(entity)`, request records with data annotations (shape only).
- `XEndpoints.cs`: `MapXEndpoints()` with a route group, `.RequireAuthorization()`, a permission policy for writes
  (add it in `Auth/Policies.cs`), `TypedResults`, `CancellationToken` last. Updates take `version` →
  `db.ExpectVersion(entity, version)`. Register in `Program.cs`.
- Integration tests in `tests/BeautySalon.IntegrationTests/` using `ApiFactory` (`Owner`, `Receptionist` clients,
  `CreateUserAsync`/`LoginAsync` for other roles): happy path, each role, validation 400, conflict 409, not found 404.
  Test classes share one database and run in parallel: assert on the rows your test created, never on totals.

## 4. Frontend (`frontend/src/app/features/<module>/`)
- `x.models.ts` (interfaces + rule constants mirroring the domain), `x-api.ts` (`@Injectable({providedIn:'root'})`).
- Page component: signals + `toSignal`, loading/error/empty states, table on wide screens and cards on phones
  (`BreakpointObserver`), shared list styles from `styles.scss`.
- Dialog for create/edit: reactive form with validators mirroring the server, `errorMessage(e)` for API errors.
- Route in `app.routes.ts` (lazy `loadComponent`), nav item in `layout/shell.ts`, permissions via `AuthService`.
- Text: every user-visible string goes in `core/i18n/messages/en.ts` **and** `he.ts`/`ru.ts` (the build fails if a
  language is missing a key). Use `{{ 'module.key' | t }}` in templates and `translate('module.key')` in code;
  plurals are `Intl.PluralRules` objects. Use logical CSS properties (`margin-inline-start`), never left/right (ADR 0013).
- Specs: pure logic in a plain `.ts` module with its own spec, plus component specs with `HttpTestingController`.

## 5. Finish
Run the `verify` skill (gates + browser at both widths). Update `docs/backlog.md` (✅), the sprint notes, and add an ADR
in `docs/adr/` if you made a design decision. Commit with Conventional Commits (`feat(api): ...`, `feat(web): ...`).
