# Go-live: moving from the old app (runbook)

Goal: the salon stops using the WinForms app and works only in the new one, with its history imported and
reconciled. Design: [ADR 0010](adr/0010-legacy-import.md).

## Before the day
1. **Production is running** ([deployment.md](deployment.md)) and the owner can sign in.
2. **Salon settings** are filled in: name, address, business ID, currency, VAT rates. The dry-run report lists what
   the old app had.
3. **Services and staff:** you may create them by hand first. The import links them by name/email instead of
   duplicating them.

## Rehearsal (any time, as often as needed)
1. Export the old database: phpMyAdmin → `nails` → Export → *Quick, SQL*, or
   `mysqldump --skip-extended-insert=false nails > nails.sql`.
   The file contains personal data: keep it off GitHub and delete it after go-live.
2. Run a dry run against **staging** (nothing is saved):
   ```bash
   export DATABASE_URL='postgres://…staging…'        # from Neon; never commit it
   dotnet run --project src/BeautySalon.LegacyImport -- nails.sql --dry-run --report dry-run.md
   ```
3. Review `dry-run.md` with the owner:
   - **Revenue by month:** the difference must be 0.00.
   - **Skipped rows:** decide each one. Fix it in the old app and export again, or accept it.
   - **Matched existing:** check that the links are right.

## On the day
1. Stop using the old app. Make it read-only, or tell everyone to stop, then export the final dump.
2. Run the import **without** `--dry-run` against production, with `--report import.md`.
3. Open the new app:
   - Settings → **Data import** shows the same report;
   - spot-check 5 customers, their visits and receipts (`L-…`);
   - check last month's total in Reports.
4. **Owner sign-off:** a short note (date, report attached) in the sprint notes or an issue.
5. Invite staff from their profiles. Old logins are not migrated.
6. Keep the old database read-only for 30 days, then archive the dump securely and delete working copies.

Re-running the import is safe: rows already imported are skipped. A later dump only adds what is new.
