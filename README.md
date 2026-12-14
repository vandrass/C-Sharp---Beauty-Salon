# Beauty Salon

Back-office web app for a beauty salon: services, staff, customers, appointments, billing and reports.
It is a rewrite of the original WinForms desktop app (kept in [`legacy/`](legacy/)), done as a learning
project that follows a full development process: backlog, sprints, pull requests, CI/CD and staged releases.

| | |
|---|---|
| Backend | .NET 10 (LTS), ASP.NET Core Minimal APIs, EF Core 10, PostgreSQL, ASP.NET Core Identity |
| Frontend | Angular 22 (standalone, signals, zoneless), Angular Material 3 |
| Tests | xUnit v3, Testcontainers, NetArchTest, Vitest |
| Delivery | GitHub Actions → GitHub Container Registry → Render (staging / production) + Neon PostgreSQL |

Plan and design: [docs/MODERNIZATION_PLAN.md](docs/MODERNIZATION_PLAN.md) · Decisions: [docs/adr](docs/adr) ·
Backlog: [docs/backlog.md](docs/backlog.md) · How we work: [CONTRIBUTING.md](CONTRIBUTING.md) ·
Deployment: [docs/deployment.md](docs/deployment.md) · Security: [docs/security.md](docs/security.md) ·
Working with Claude Code: [docs/claude-code.md](docs/claude-code.md)

## Status

- **Sprint 1, walking skeleton** ✅ sign-in with roles, responsive app shell, Services catalog, CI/CD pipeline.
- **Sprint 2, staff and customers** ✅ customers with search, staff with weekly working hours and services, change password.
- **Sprint 3, scheduling** ✅ live day calendar per staff member, free-slot booking, reschedule, check-in/complete/
  cancel/no-show, time off; double-booking prevented by PostgreSQL exclusion constraints.
- **Sprint 4, billing** ✅ invoices from completed appointments, discounts, effective-dated VAT, gapless numbers,
  payments and PDF receipts; salon settings.
- **Sprint 5, email and quality** ✅ emailed receipts, staff invitations, password reset, refunds, Hebrew PDF font,
  Playwright end-to-end tests in CI.
- **Sprint 6, reports and privacy** ✅ dashboard with real figures, revenue reports with chart and CSV/Excel/PDF
  export, customer data export/anonymize, stylist "my day", staff-only back office.
- **Sprint 7, leave the old app** ✅ legacy data importer with reconciliation report, go-live runbook, `v1.0.0`
  release notes.
- **Sprint 8, client portal** ✅ customers sign up, book online (with optional approval), cancel, get reminders
  and manage their profile and data; owner-set booking rules.
- **Sprint 9, design and languages** ✅ "soft & elegant" design system, WCAG 2.2 AA checks in CI, the whole app in
  English, Hebrew (right to left) and Russian.
- **Sprint 10, ready for go-live** ✅ emails in the customer's language, dependencies updated on LTS lines,
  Content-Security-Policy header.
- **Next:** go live (`v1.0.0`, production hosting, import of the real data). See `docs/go-live.md`.

## Run it locally

Prerequisites: [.NET 10 SDK](https://dotnet.microsoft.com/download), [Node.js 22](https://nodejs.org),
[Docker Desktop](https://www.docker.com/products/docker-desktop/) (or a local PostgreSQL 16+).

```bash
# 1. Database (+ Mailpit for email later)
docker compose up -d

# 2. API  →  http://localhost:5065   (API docs: http://localhost:5065/scalar)
dotnet run --project src/BeautySalon.Api --launch-profile http

# 3. Frontend  →  http://localhost:4200   (proxies /api to the API)
cd frontend
npm install
npm start
```

Sign in with the development owner account: `owner@salon.local` / `ChangeMe-Dev-123`.
In development the database is migrated and demo services are seeded automatically.

**Visual Studio:** open `BeautySalon.slnx`, set `BeautySalon.Api` as the startup project and press F5, then run
`npm start` in `frontend/` from the terminal (View → Terminal). **VS Code / Rider** work the same way.

## Tests

```bash
dotnet test                      # unit + architecture + integration (needs Docker for Testcontainers)
cd frontend && npm test          # Angular unit tests (Vitest)
cd frontend && npm run lint      # ESLint
```

No Docker? Point the integration tests at any PostgreSQL server; they create and drop their own database:

```bash
export TEST_DATABASE_URL="Host=localhost;Username=postgres;Password=postgres;Database=postgres"
dotnet test
```

## Repository layout

```
src/
  BeautySalon.Domain/          business rules (no framework dependencies)
  BeautySalon.Infrastructure/  EF Core, PostgreSQL, Identity, migrations, seeding
  BeautySalon.Api/             HTTP endpoints (vertical slices per feature), auth, hosting
tests/                         unit, integration and architecture tests
frontend/                      Angular app (src/app/core, layout, features/<feature>)
legacy/                        original WinForms app, kept for reference and data migration (see legacy/README.md)
.claude/skills/                Claude Code skills for this repo (run, verify, add feature, migrations, sprint, release)
docs/                          plan, ADRs, backlog, deployment guide
```

## Database migrations

```bash
dotnet tool restore
dotnet ef migrations add <Name> -p src/BeautySalon.Infrastructure -s src/BeautySalon.Api -o Persistence/Migrations
```
