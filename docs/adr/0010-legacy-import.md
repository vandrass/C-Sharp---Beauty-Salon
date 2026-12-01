# 0010. Legacy data import from a SQL dump, through the domain, idempotent

- Status: accepted
- Date: 2026-12-01

## Context
The old WinForms app keeps its data in a MariaDB database (`nails`, see `legacy/database/nails.sql`). Before go-live
(`v1.0.0`) the salon's customers, staff, services, appointment history and receipts must move to the new app, and the
owner needs proof that nothing (especially money) was lost. The old data has known defects (MODERNIZATION_PLAN §2.3):
receipt times hold the month in the minutes, receipts store only a VAT-inclusive total, there is no constraint
against double-booking, and logins use unsalted MD5.

## Decision
- **Source is a SQL dump** (phpMyAdmin export or `mysqldump`), not a live MariaDB connection.
  - A small parser reads only the `INSERT INTO … VALUES` statements; nothing in the file is executed.
  - There is no MySQL driver and no network access to the old server.
  - The same golden file (`nails.sql`) drives the tests in CI.
- **A command-line tool** (`src/BeautySalon.LegacyImport`) runs the import; the logic lives in
  `Infrastructure/LegacyImport` so tests and the app can use it.
- **Order of import:** services → staff → customers → appointments → receipts, **through the domain model**, so
  the new rules apply. It all runs in one transaction; a **dry run** builds the full report and rolls back.
- **Idempotent:** `legacy_import_map` stores legacy key → new id. Re-running imports only what is new. Records that
  already exist in the new app are **linked, not duplicated**: services by name, staff by email or name, customers
  by email or phone.
- **Mapping rules** (`LegacyRules`, unit tested):
  - **Receipts become issued, paid, legacy invoices** numbered `L-<old id>`, outside the gapless series. They keep
    the stored total. Lines are the list prices plus the old VAT, scaled to the total. Receipt time keeps the hour
    only, because the minutes held the month.
  - **A receipt line takes its staff member** from the same customer's visit for that service closest in date,
    within 7 days. The old app often recorded payment a day before or after.
  - **Appointments keep their recorded start and end times.** Past ones are *Completed*. Rows that would
    double-book a staff member or customer are **skipped and reported**, not forced in.
  - **Address columns become a customer note.** The salary column is not imported.
  - **Deleted rows are imported, then archived,** so history stays complete.
  - **Odd service durations** are rounded up to 5-minute steps.
  - **Staff get the services** they performed in the old app.
  - **Old logins are not migrated** (MD5). People are invited from their staff profile.
- **Reconciliation report** (backlog E7-3):
  - per table: rows in the old app, imported, matched, already imported, skipped;
  - revenue per month, old vs new, read back from the database;
  - every issue with its reason.
  
  It is printed as Markdown and saved as JSON in `legacy_import_runs`. The tool's exit code is 3 when the report
  needs review.

## Consequences
- Go-live is a repeatable procedure (docs/go-live.md): dry run, review, import, owner sign-off.
- Legacy invoices count in revenue reports like any issued invoice. Line prices are reconstructed and the report
  says so; the receipt totals are exact.
- Data that only the old database can explain is not guessed. For example, appointments for an employee who doesn't
  exist are listed for the owner to decide.
