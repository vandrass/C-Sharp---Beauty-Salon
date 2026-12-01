# Sprint 7: Leave the old app

**Goal:** import the old salon's data into the new app, prove it matches, and be ready for `v1.0.0`.

## Done
| Story | Notes |
|---|---|
| E7-1 Import customers, staff, services, appointments | Through the domain model, in one transaction. A dry run rolls back. Re-runs are safe, and records that already exist are linked rather than duplicated (ADR 0010) |
| E7-2 Old receipts as "legacy" | Issued, paid invoices `L-<old id>` with their original total. Lines are rebuilt from list prices + 17% VAT, with the staff member taken from the nearest visit. A "Legacy" badge and a PDF note |
| E7-3 Reconciliation report | Rows per table and revenue per month, old vs new, with every issue and its reason. CLI Markdown + Settings → Data import |

On the real `nails.sql`:
- **Imported:** all 13 customers, 5 employees, 17 services and 14 receipts, and 29 of 32 appointments.
- **Revenue:** ₪5,136.30 in the old app and in the new one.
- **Skipped:** 3 appointments, because they belong to an employee who doesn't exist in the old database.

Also: the [go-live runbook](../go-live.md) and the [v1.0.0 release notes](../releases/v1.0.0.md).

## Not done / waiting for the owner
- **Tag `v1.0.0`.** It triggers the production deployment. That needs Render + Neon set up
  ([deployment.md](../deployment.md)) and the owner's go-ahead.
- **Run the import against the real old database.** Follow the runbook. The owner decides on the 3 appointments
  of "employee 6".

## Review / demo
1. `dotnet run --project src/BeautySalon.LegacyImport -- legacy/database/nails.sql --dry-run`: read the report.
2. Run it without `--dry-run`, then a second time: the second run imports nothing new.
3. **Settings → Data import** shows the same report; Billing → search `L-` lists the legacy receipts; Reports for
   August 2021 show ₪5,136.30.

## Retrospective
- **Went well:** importing through the domain model caught the old data's problems (impossible durations,
  double-bookings) as clear issues instead of corrupt rows.
- **Went well:** testing on the real file paid off. The golden-file test found that the old app recorded payments a
  day before the visit, so matching receipt lines to visits by exact date was wrong. Lines now take the nearest visit.
- **Went well:** two PRs per sprint (importer, then UI) kept each review under 2,000 lines, as agreed last sprint.
- **To improve:** the dev database was imported before that fix, so its L-38 shows no staff names. Action: the
  runbook says to rehearse on a fresh staging copy before the real import.
