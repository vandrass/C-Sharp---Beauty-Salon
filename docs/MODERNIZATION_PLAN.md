# Beauty Salon — Modernization & System Design Plan

> Status: accepted, Phases 0–1 done · Date: 2026-11-28 · Decisions are recorded in [docs/adr](adr) · Scope: full rewrite/migration of the `Final project - Salon` WinForms application

---

## 1. Executive summary

The current app is a **.NET Framework 4.6.1 WinForms desktop client that talks directly to a local MariaDB** (`nails` schema). It works as a single-PC admin tool, but it has critical security problems, does not build from a clean clone, and its data model loses financial history.

**Recommendation:** rebuild it as a **web-based modular monolith on .NET 10 (LTS)**:

| Layer | Choice |
|---|---|
| Backend | ASP.NET Core 10 (Minimal APIs + vertical slices), EF Core 10 |
| UI | **Angular 22** (standalone components, signals, zoneless) + Angular Material 3. Covers the back office **and** a public online-booking page (see §4.9, [ADR 0003](adr/0003-angular.md)) |
| Database | PostgreSQL 17+ (exclusion constraints stop double-booking at the DB level) |
| Auth | ASP.NET Core Identity (roles + passkeys), replacing unsalted MD5 |
| PDF / Excel | QuestPDF / ClosedXML (replacing AGPL iTextSharp 5 + half-migrated iText 7) |
| Real-time | SignalR (live calendar for the front desk) |
| Jobs / Email | Background worker + transactional outbox; MailKit or an email provider. No credentials in code |
| Payments | Server-side gateway abstraction (PayPal Orders v2 / local provider) + webhooks. Replaces the static PayPal buttons in CefSharp |
| Dev / Ops | Docker Compose locally, GitHub Actions, GHCR, Render + Neon free tiers ([ADR 0005](adr/0005-free-hosting.md)), OpenTelemetry later |

Do **Phase 0 (security fixes) now**, whatever happens to the rest of this plan.

---

## 2. Current-state research

### 2.1 Inventory

| Area | Today |
|---|---|
| Runtime | .NET Framework 4.6.1 (support ended April 2022), C# 7.3, `packages.config`, x64 |
| UI | WinForms, 16 forms (in a folder called `Controllers`), custom `Animator`/`CustomButton`, external `yt_DesignUI.dll` |
| Data access | `DBConnection` + `DBSql` (one 1,410-line class). Static singleton, a single shared `MySqlConnection` behind a `lock`, `DataSet`s read by column position |
| DB | MariaDB 10.4 via phpMyAdmin dump `database/nails.sql`: 10 tables, connects as `root` with an empty password on `localhost` |
| PDF | iTextSharp 5.5.13 (AGPL) in `Models/Report.cs`; iText 7 stub in `PDF.cs` with a hard-coded `C:\Users\Ivan\...` path |
| Charts | LiveCharts 0.9.7 (WinForms/WPF interop) |
| Payments | CefSharp 92 (embedded Chromium) loads a static `Paypal/AllBasket.html` with hosted PayPal buttons. The basket is never sent to it |
| Email | `System.Net.Mail.SmtpClient` to Gmail, **credentials hard-coded** |
| Build | `MySql.Data` referenced from `C:\Program Files (x86)\...`, `yt_DesignUI` from `..\..\WinFormsUserInterface-master\...`, so **a fresh clone does not build** |
| Repo hygiene | No `.gitignore`. `bin/`, `obj/`, `packages/`, `.vs/` committed (about 360 MB). Generated PDFs containing customer data committed under `Reports/` |
| Tests / CI | None |

### 2.2 Functional scope (needed for feature parity)

| Legacy form | Function | New module |
|---|---|---|
| `RegistrationForm` | Login; admin ("boss") vs secretary | Identity |
| `BossDisplayForm` / `secretatyDisplayFormcs` | Role shells / navigation | App shell + role policies |
| `HomeForm`, `clock` | Today's queue dashboard | Scheduling → Front-desk dashboard (live) |
| `CustomerForm` | Customer CRUD + search, soft delete | Customers (CRM) |
| `EmployeeWorkerForm` | Employee CRUD + search, salary | Staff |
| `ServiceManagerForm` | Services: name, duration, price | Catalog |
| `Scueduling`, `TimetableInputForm` | Appointment book, 30-min slot picking, conflicts | Scheduling + Availability engine |
| `PayingForm`, `CreditCard`, `PayWeb` | Basket → check, cash/card/PayPal | Billing + Payments |
| `ReportForm` | Checks list, PDF checks, email check, service/customer/employee statistics, lists, charts | Reporting + Documents + Notifications |
| `SettingsForm` | Company info, VAT %, discount %, change password | Salon settings, Tax, Identity |

### 2.3 Findings

#### Critical (security)
1. **Hard-coded Gmail SMTP app password** in `Controllers/ReportForm.cs` (`SendMail`). It is in git history. **Revoke it in the Google account now.** Removing it from the code is not enough.
2. **SQL injection**: `SearchCustomer`, `SearchEmployee`, `SearchTimetable` and `SearchTimetableByDate` build SQL by concatenating user input.
3. **Passwords stored as unsalted MD5** (Base64). `admin` and `secretary` have the same hash, and `md5_passwd.txt` in the repo maps hashes to passwords.
4. **The DB runs as `root` with an empty password**, and every desktop client needs direct DB credentials. There is no server-side authorization at all.
5. **Customer PII is committed** in `Reports/**.pdf` and in the SQL dump.

#### Correctness bugs worth knowing (they affect data migration)
- `Pay()`/`GetCheckId()` format the date as `"yyyy-MM-dd HH:MM"`. `MM` is the *month*, so the stored "minutes" are the month number. The check is then looked up again by `customer_id + date_time` instead of `LAST_INSERT_ID()`, which is race-prone, and nothing runs in a transaction. A check can be written without its lines.
- `SetPaid()` marks timetable rows paid by `date + customer + service`. It can mark the wrong row, and it ignores the time.
- **Reports recompute history using the *current* service price and *current* VAT** (`SUM(s.price) * @VAT`), because `check_service` stores no price or tax snapshot. Past revenue changes whenever a price changes.
- The discount is applied after VAT, on the pre-VAT price (`Service.GetPriceWithSale`). Prices use `double` instead of `decimal`.
- `DeleteCustomer` **hard-deletes the customer's whole timetable history**, paid rows included, while it soft-deletes the customer.
- `SearchEmployee` ignores `deleted = 0`. `GetQueue` does `ORDER BY @startTime` (a parameter, so a no-op).
- `PayWeb` calls `Cef.Initialize` each time the form opens (it crashes on the second open), and it ignores the basket.
- `TaxesAndSales` is a static class that reads the DB in its static initializer, so the app crashes on start if the DB is down.
- All errors are swallowed (`catch { }`), so failures look like "no data".
- Paths are relative to `bin/Debug` (`../../../Reports/`) and break in any other deployment.
- Static mutable UI state is passed between forms (`Scueduling.dataString`, `RegistrationForm.company`).

#### Data model issues
- `timetable` has no surrogate key. Its PK is `(start_time, date, employee_id, customer_id, service_id)`, so an update is a delete plus an insert keyed on 5 columns. Nothing in the DB prevents overlapping appointments.
- `status` is free text (empty in the seed data). "Paid" is a flag on the appointment instead of coming from billing.
- The `city` table (about 1,270 rows) is unused: city is stored as free text. Address columns are duplicated between `customers` and `employees`.
- `taxes_sales` is a single row with no key and no effective dates, so a VAT change (for example Israel's 17% → 18% in Jan 2025) rewrites history.
- `phone varchar(10)`, `mail varchar(30)`, `name_service varchar(20)` and `pass varchar(30)` are too short for real data.

---

## 3. Target architecture options

| Option | What | Pros | Cons |
|---|---|---|---|
| **A. Lift to .NET 10 WinForms** | Upgrade the csproj to SDK-style, replace packages, put Dapper/EF behind repositories | Cheapest, same UX | Still one PC, still direct DB access, no online booking, WinForms has limited future |
| **B. Web modular monolith (recommended)** | ASP.NET Core 10 API + Angular SPA + PostgreSQL | Any device, real auth, the server owns the business rules, online booking possible, a frontend familiar to .NET developers | Real rewrite (≈ 10–14 dev-weeks to parity) |
| C. Microservices / SPA + many services | Separate services per domain | Independent scaling | Massive overkill. The load is tiny (see §4.6) |

**Choose B.** The domain is small and cohesive. A modular monolith with clear module boundaries gives clean design without distributed-systems costs, and modules can be split out later if ever needed.

Optional later step: make the SPA an installable **PWA** for a front-desk tablet. If native apps are ever needed, Ionic/Capacitor can wrap the Angular app, or a separate mobile app can use the same API.

---

## 4. System design

### 4.1 Context

```mermaid
flowchart LR
  Owner[Owner / Admin] --> Web
  Desk[Receptionist] --> Web
  Staff[Stylist] --> Web
  Client[Customer] --> Booking[Public booking page]
  Booking --> Web
  subgraph Platform
    SPA[Angular SPA<br/>static files served by the API] --> Web
    Web[ASP.NET Core 10 host<br/>REST API + SignalR]
    Worker[Background worker<br/>outbox, reminders, reports]
    DB[(PostgreSQL)]
    Blob[(Object storage<br/>PDF receipts, logos)]
  end
  Web --> DB
  Worker --> DB
  Web --> Blob
  Worker --> Blob
  Worker --> Mail[Email / SMS provider]
  Web <--> Pay[Payment gateway<br/>+ webhooks]
```

### 4.2 Modules (bounded contexts)

| Module | Responsibility | Owns tables |
|---|---|---|
| **Identity & Access** | Users, roles (`Owner`, `Manager`, `Receptionist`, `Staff`, `Customer`), passkeys/2FA, staff invitations | ASP.NET Identity tables |
| **Salon Settings** | Business profile, locations, opening hours, time zone, currency, branding, tax rates (effective-dated) | `salons`, `locations`, `business_hours`, `tax_rates` |
| **Catalog** | Service categories, services (duration, buffer, price, active), staff ↔ service skills | `service_categories`, `services`, `staff_services` |
| **Staff** | Employees, working schedules, time off, compensation info (restricted) | `staff`, `staff_schedules`, `time_off` |
| **Customers** | CRM profile, contact consent, notes, visit history, GDPR export/anonymize | `customers`, `customer_notes` |
| **Scheduling** | Appointments, availability engine, status workflow, conflict prevention | `appointments`, `appointment_items` |
| **Billing** | Receipts/invoices with price + tax snapshots, discounts, payments, refunds, numbering | `invoices`, `invoice_lines`, `payments`, `refunds`, `discounts` |
| **Notifications** | Confirmation/reminder/receipt emails & SMS via outbox | `outbox_messages`, `notification_log` |
| **Reporting** | Revenue, services, staff, customer stats. PDF/CSV/XLSX export | read-only views |
| **Audit** | Who changed what and when | `audit_log` |

Rules: modules talk to each other through public application interfaces or domain events, never through each other's tables. In code each module is a folder/namespace with `Domain`, `Features` (vertical slices: endpoint + handler + validator) and `Infrastructure`. Architecture tests (NetArchTest/ArchUnitNET) enforce the boundaries.

### 4.3 Data model (core)

```mermaid
erDiagram
  SALON ||--o{ LOCATION : has
  SALON ||--o{ TAX_RATE : "effective-dated"
  LOCATION ||--o{ BUSINESS_HOURS : has
  STAFF ||--o{ STAFF_SCHEDULE : works
  STAFF ||--o{ TIME_OFF : takes
  STAFF }o--o{ SERVICE : "can perform (staff_services)"
  SERVICE_CATEGORY ||--o{ SERVICE : groups
  CUSTOMER ||--o{ APPOINTMENT : books
  APPOINTMENT ||--|{ APPOINTMENT_ITEM : contains
  APPOINTMENT_ITEM }o--|| SERVICE : of
  APPOINTMENT_ITEM }o--|| STAFF : "performed by"
  CUSTOMER ||--o{ INVOICE : billed
  INVOICE ||--|{ INVOICE_LINE : contains
  INVOICE_LINE }o--o| APPOINTMENT_ITEM : "bills"
  INVOICE ||--o{ PAYMENT : "paid by"
  PAYMENT ||--o{ REFUND : "refunded by"
```

Key design decisions:
- **Surrogate keys** (`uuid` v7, which sorts by time) everywhere. Human-friendly sequential numbers only where the law requires them (invoice numbers, gapless per salon and year).
- **Time**: `timestamptz` stored in UTC, plus a salon `time_zone` (IANA) for display and for computing slots. Use NodaTime if recurrence or time-zone rules get complex.
- **Money**: `numeric(12,2)` + `currency char(3)`, `decimal` in C#, rounding per line. `prices_include_tax` is a salon setting.
- **Snapshots**: `invoice_lines` store `service_name`, `unit_price`, `discount`, `tax_rate`, `tax_amount` and `line_total` at time of sale. Reports read invoices, never live prices. This fixes the history bug.
- **Effective-dated tax**: `tax_rates(rate, valid_from, valid_to)`. An invoice looks up the rate valid on its issue date.
- **Statuses as enums** (stored as text with check constraints). Payment state belongs to the invoice/payment, not the appointment.
- **Soft delete + anonymization** for customers and staff (`archived_at`). History is never cascade-deleted.
- **Optimistic concurrency** using Postgres `xmin` as the row version (EF Core concurrency token).
- **Multi-location ready**: every business table carries `salon_id`, which is cheap now. It also leaves the door open to SaaS multi-tenancy later (global query filters + row-level security).

### 4.4 Scheduling and availability engine (heart of the system)

**Appointment state machine:**

```mermaid
stateDiagram-v2
  [*] --> Requested : online booking (if approval required)
  [*] --> Confirmed : front desk / auto-confirm
  Requested --> Confirmed
  Requested --> Cancelled
  Confirmed --> CheckedIn
  Confirmed --> Cancelled
  Confirmed --> NoShow
  CheckedIn --> InProgress
  InProgress --> Completed
  Completed --> [*]
  Cancelled --> [*]
  NoShow --> [*]
```

**Availability algorithm** (server-side, replacing `GetTimeForRemoveFromeTimeTable`):
1. Input: location, service(s), optional preferred staff, date range.
2. Candidate staff are the staff who can perform the service (`staff_services`).
3. For each staff member and day: working intervals = `staff_schedule` ∩ `business_hours` − `time_off` − existing appointment items (+ service buffer time) − the customer's own overlapping items.
4. Generate start times on a configurable grid (5/10/15/30 min) where `[start, start + duration + buffer)` fits inside a free interval.
5. Multi-service bookings are chained back-to-back (same or different staff).
6. Return slots. Results are cached briefly per (location, day) and invalidated by appointment events.

**Double-booking prevention** happens in the database, so it holds under concurrent requests (two receptionists, or online plus desk):

```sql
CREATE EXTENSION IF NOT EXISTS btree_gist;
ALTER TABLE appointment_items ADD CONSTRAINT no_staff_overlap
  EXCLUDE USING gist (staff_id WITH =, tstzrange(starts_at, ends_at, '[)') WITH &&)
  WHERE (status NOT IN ('Cancelled','NoShow'));
```

The application maps the constraint violation to `409 Conflict, slot no longer available`. Online booking can also place a short **slot hold** (for example 5 minutes, stored as a `Held` item with an expiry) during checkout.

### 4.5 Billing and payments

- Flow: completed appointment items → **draft invoice** (lines with snapshots) → apply discounts/promos → issue (assign number, freeze it) → **payments** (cash, card terminal, online) → status `Paid`/`PartiallyPaid` → refunds or credit notes. Issued invoices are never edited.
- Everything runs in **one DB transaction** with the outbox insert ("send receipt").
- An `IPaymentGateway` abstraction handles online payments: create checkout → redirect/hosted fields → **webhook confirms** (idempotent by provider event id) → record the payment. Card data never touches the server.
- Provider choice depends on the business's country. If the salon is in Israel, check provider availability (Stripe does not support Israeli-registered businesses; PayPal, Cardcom, Tranzila and Grow are common), and check local tax-invoice rules (for example allocation numbers for larger invoices).
- Receipt PDF: generated by QuestPDF in the worker, stored in object storage, linked from the invoice, emailed via the outbox.

### 4.6 Capacity estimate (why a monolith on one Postgres is enough)

- One salon: about 5–20 staff and 50–300 appointments a day, so well under 1 write per minute on average.
- Even as SaaS with 1,000 salons: about 300k appointments a day ≈ 3.5 writes/s average and maybe 50/s at peak, with availability reads 10–50× higher. A single managed Postgres plus 2 app instances handles this easily. Scale reads first (caching availability, read replica for reports) long before splitting services.

### 4.7 API surface (REST, versioned `/api/v1`, OpenAPI via built-in .NET 10 generator + Scalar UI)

```
POST   /auth/...                         (Identity endpoints)
GET    /services            POST/PUT/DELETE /services/{id}
GET    /staff               GET /staff/{id}/schedule   PUT /staff/{id}/schedule
GET    /customers?query=&page=          POST/PUT /customers/{id}   POST /customers/{id}/anonymize
GET    /availability?locationId=&serviceIds=&staffId=&from=&to=
POST   /appointments        PATCH /appointments/{id}  POST /appointments/{id}/{confirm|check-in|start|complete|cancel|no-show}
GET    /appointments?from=&to=&staffId=
POST   /invoices (from appointment)     POST /invoices/{id}/issue   GET /invoices/{id}/pdf
POST   /invoices/{id}/payments          POST /payments/webhooks/{provider}
GET    /reports/{revenue|services|staff|customers}?from=&to=&format=json|csv|xlsx|pdf
GET/PUT /settings, /settings/tax-rates
```

Conventions: `ProblemDetails` errors, FluentValidation, cursor or keyset pagination, `ETag`/`If-Match` for concurrency, idempotency keys on `POST /appointments` and payments. SignalR hub `/hubs/calendar` pushes `AppointmentChanged` to the front desk.

### 4.8 Cross-cutting concerns

| Concern | Approach |
|---|---|
| AuthZ | Policy-based (`CanManageStaff`, `CanSeeSalaries`, `CanRefund`…), resource checks for `salon_id`. Staff see only their own calendar unless granted more |
| Secrets | `dotnet user-secrets` locally, Key Vault / platform secrets in prod. Secret scanning in CI (gitleaks) |
| Observability | OpenTelemetry traces/metrics/logs , Serilog structured logs, health checks `/health/live` and `/health/ready` |
| Resilience | `Microsoft.Extensions.Http.Resilience` for gateway, email and SMS calls. Outbox with retries + dead-letter |
| Privacy | PII minimization, consent flags for marketing, export/anonymize endpoints, encrypted backups, retention policy. Follow applicable law (GDPR / local privacy law) |
| Audit | EF Core `SaveChanges` interceptor writes to `audit_log` (actor, entity, diff, timestamp) |
| i18n | Resource-based localization (en/he/ru UI). `@angular/localize` (or Transloco) on the frontend. RTL via CSS logical properties + `dir="rtl"` for Hebrew |
| Accessibility | WCAG 2.2 AA for the public booking page |

### 4.9 Frontend architecture

**Why Angular** ([ADR 0003](adr/0003-angular.md)): dependency injection, services and classes feel familiar to C# developers; routing, forms, HTTP and testing are built in; it is widely used in .NET companies.

| Concern | Choice |
|---|---|
| Framework | Angular 22: standalone components, signals, zoneless change detection, `OnPush` everywhere |
| Build / packages | Angular CLI (esbuild), npm |
| UI kit | Angular Material 3 with a salon theme (rose/violet), light/dark from the OS setting |
| Layout | CDK `BreakpointObserver`: side navigation on desktop, slide-over on tablet/phone; tables become cards under 768px |
| Server state | Typed API services (`HttpClient`) + signals (`toSignal`) per page. Later: generate the client from OpenAPI |
| Forms / validation | Reactive forms mirroring the domain rules. The server still validates everything |
| Auth | HttpOnly `SameSite=Strict` cookie (BFF), session restored at startup, `authGuard`, 401 interceptor ([ADR 0004](adr/0004-cookie-auth-bff.md)) |
| Calendar (Sprint 3) | FullCalendar's Angular package (resource views need a licence) or a custom CSS-grid day view per staff member |
| Charts (Sprint 5) | ng2-charts (Chart.js) or ngx-echarts |
| Real-time (Sprint 3) | `@microsoft/signalr` client updating page signals |
| Quality | angular-eslint, Prettier, Vitest; Playwright end-to-end later |

**Public booking page:** a lazy-loaded `/book` area of the same app first. If search ranking and phone load speed start to matter, add Angular SSR/prerendering for those routes only.

**Hosting:** `ng build` produces static files, copied into the API image (`wwwroot`) and served from the same origin.

---

## 5. Tooling and project layout

As built in Sprint 1 (deliberately smaller than the full target; projects are added when a sprint needs them):

```
BeautySalon.slnx
  src/
    BeautySalon.Domain/            entities and business rules (no framework dependencies)
    BeautySalon.Infrastructure/    EF Core DbContext, migrations, Identity, seeding
    BeautySalon.Api/               ASP.NET Core host: endpoints per feature (vertical slices), auth (BFF), SPA hosting
    (later) BeautySalon.Worker/    outbox processor, reminders, PDF generation
    (later) BeautySalon.LegacyMigrator/  one-off ETL from MariaDB "nails" → PostgreSQL
  frontend/                        Angular 22 app
    src/app/core/                  auth (service, guard), HTTP (interceptor, problem details)
    src/app/layout/                responsive shell
    src/app/features/<feature>/    pages, dialogs, API services per feature (mirrors backend modules)
  tests/
    BeautySalon.UnitTests/         xUnit v3 (domain rules)
    BeautySalon.IntegrationTests/  WebApplicationFactory + real PostgreSQL (Testcontainers or TEST_DATABASE_URL)
    BeautySalon.ArchitectureTests/ layer rules (NetArchTest)
  Directory.Build.props, Directory.Packages.props, .editorconfig, global.json
  Dockerfile, compose.yaml         production image; local PostgreSQL + Mailpit
  .github/workflows/ci.yml, cd.yml build/test/scan → GHCR → Render staging/production
  legacy/                          original WinForms app (reference + data migration source)
```

Quality gates: nullable reference types on, warnings as errors, `dotnet format`, analyzers, coverage reported (target ≥ 80% on domain logic: pricing, tax, availability).

Hosting (free tier, [ADR 0005](adr/0005-free-hosting.md), [deployment guide](deployment.md)): GitHub Actions builds one Docker image per commit and pushes it to GHCR; `master` deploys it to a Render staging service, a `v*` tag promotes the same image to production after manual approval. PostgreSQL runs on Neon. Paid alternatives for later: Azure Container Apps + Azure Database for PostgreSQL, or a VPS with Docker Compose.

---

## 6. Legacy data migration

One-off **`LegacyMigrator`** console app: it reads the MariaDB `nails` schema and writes through the new domain model or EF in batches, idempotently (keyed by legacy id, kept in a `legacy_id` column).

| Legacy | New | Notes |
|---|---|---|
| `comp_info` | `salons` + `locations` | Single salon |
| `users` | Identity users | **Do not migrate MD5 hashes.** Send password-reset/invite links |
| `employees` | `staff` (+ address JSON) | `salary` → restricted compensation field. `deleted=1` → `archived_at` |
| `customers` | `customers` | Normalize phone (E.164) and email. Dedupe check |
| `services` | `services` | `price` int → numeric. `executing_time` minutes → duration |
| `timetable` | `appointments` + `appointment_items` | Combine `date` + `start_time`/`end_time` in the salon TZ → UTC. Group rows for the same customer/day into one appointment. Map status (empty → `Completed` if past, else `Confirmed`) |
| `checks` + `check_service` | `invoices` + `invoice_lines` (flag `legacy_import = true`) | Line prices are unknown historically: use the service price at import time, scale lines so they sum to the stored `checks.sum`, and record VAT 17% (the seed value). Fix `date_time` (minutes held the month, see §2.3) to `HH:00` |
| `taxes_sales` | `tax_rates` (17% valid until cutover, then current) | Discount → a `discounts` rule |
| `city` | dropped, or used as an address lookup | |

Validation: row counts per table, revenue totals per month (legacy vs new), random sample review with the owner, then sign-off.

---

## 7. Roadmap

| Phase | Duration (1 dev) | Deliverables | Exit criteria |
|---|---|---|---|
| **0. Stop the bleeding** ✅ done (revoking the Gmail password is still on you) | 1–2 days | Revoke the Gmail app password. Move secrets to config. Fix the 4 SQL injections with parameters. Add `.gitignore`. Remove `bin/obj/packages/.vs`, PII PDFs and `md5_passwd.txt`. Optionally purge history with `git filter-repo`. Create a non-root DB user with a password | Secret scan clean. App still runs |
| **1. Foundation** | 1.5 weeks | Solution skeleton, CI/CD, Postgres + EF migrations, Identity + roles, Angular app shell (routing, auth, responsive layout), Services catalog ✅ done | Login works. CI green. Deploys to staging |
| **2. Master data** | 1.5 weeks | Catalog, Staff (+ schedules, time off, skills), Customers (search, archive, anonymize) | Parity with Customer/Employee/Service forms |
| **3. Scheduling** | 2.5 weeks | Availability engine, calendar UI (day/week, per staff, drag-and-drop), state machine, exclusion constraint, SignalR live updates, front-desk dashboard | Concurrency test proves no double-booking. Parity with Scueduling/Home |
| **4. Billing** | 2 weeks | Invoices with snapshots, discounts, effective-dated VAT, cash/card payments, receipt PDF, email via outbox | Totals match a hand-calculated test matrix |
| **5. Reporting** | 1 week | Revenue/service/staff/customer reports, charts, CSV/XLSX/PDF export | Matches legacy reports on migrated data (where legacy was correct) |
| **6. Migration & cutover** | 1 week | LegacyMigrator, dry runs, reconciliation, training, go-live, legacy read-only for 30 days | Owner sign-off |
| **7. Growth (post-parity)** | ongoing | Public online booking + slot holds, online payments + webhooks, SMS/email reminders (reduce no-shows), customer portal, PWA tablet mode, multi-location/SaaS | — |

Total to parity: **about 10–12 weeks for one developer**, about 6–7 with two working in parallel (for example scheduling and billing).

---

## 8. Testing strategy

- **Unit**: pricing/tax/discount math (table-driven, `decimal`), availability engine (property-based tests with FsCheck: no slot overlaps a busy interval; every slot fits inside working hours), state machine transitions.
- **Integration**: API endpoints against real Postgres (Testcontainers). Exclusion-constraint race test (N parallel bookings of the same slot → exactly 1 succeeds). Webhook idempotency.
- **Frontend**: Vitest + Angular TestBed with `HttpTestingController` for services and components; Playwright for end-to-end flows.
- **E2E**: Playwright, covering book → check-in → complete → invoice → pay → receipt email (Mailpit).
- **Migration**: golden-file reconciliation tests on a copy of `nails.sql`.

---

## 9. Risks and open questions

| # | Question / risk | Why it matters |
|---|---|---|
| 1 | One salon, or a product for many salons (SaaS)? | Decides how far multi-tenancy goes now (it is designed in either way) |
| 2 | Country / legal receipt requirements? | Invoice numbering, tax-invoice rules, payment provider choice |
| 3 | Is customer online booking in scope for v1? | Moves Phase 7 items into the critical path |
| 4 | Hosting budget and who runs it | Choice between a managed cloud and a VPS |
| 5 | Must the front desk work offline? | If yes, consider a PWA with offline storage (IndexedDB) and a sync queue. Otherwise web-only is simpler |
| 6 | Historical check line prices cannot be reconstructed exactly | Imported legacy invoices are flagged. Line amounts are scaled to the stored totals |
| 7 | Rewrite scope creep | Freeze scope at parity (Phases 1–6). Track growth features separately |

---

## 10. Immediate next steps

1. Revoke the Gmail app password (it is still in git history).
2. Push this branch, open a PR, protect `master` and set up the free hosting ([deployment guide](deployment.md)).
3. Create GitHub issues from the [backlog](backlog.md) and plan Sprint 2 (staff, customers, settings).
